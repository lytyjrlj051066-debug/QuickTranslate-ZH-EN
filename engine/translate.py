"""Local OPUS translation process. Reads and writes single-line JSON on private pipes."""
import sys, os, re, json, sqlite3, time
from pathlib import Path
os.chdir(Path(__file__).resolve().parent)
os.environ["OMP_NUM_THREADS"]="4"
os.environ["OPENBLAS_NUM_THREADS"]="1"
import ctranslate2 as ct
import sentencepiece as spm

if sys.stdin: sys.stdin.reconfigure(encoding='utf-8')
if sys.stdout: sys.stdout.reconfigure(encoding='utf-8')
models={}
lex=None
han=r"\u3400-\u9fff\uf900-\ufaff"
chinese=re.compile("["+han+"]")
def get_model(pair):
    if pair not in models:
        tokenizer=spm.SentencePieceProcessor(model_file=pair+"/sentencepiece.model")
        model=ct.Translator(pair+"/model",device="cpu",compute_type="int8",inter_threads=1,intra_threads=4)
        models[pair]=(model,tokenizer)
    return models[pair]

def word_lookup(s):
    global lex
    word=re.sub(r'\s+', ' ', s.strip()).replace('’', "'")
    if not re.fullmatch(r"[a-zA-Z][a-zA-Z'. -]{0,55}",word) or len(word.split())>4: return None
    try:
        if lex is None: lex=sqlite3.connect('file:words.db?mode=ro&immutable=1',uri=True)
        row=lex.execute("select meaning from words where word=?",(word.lower(),)).fetchone()
        if row and row[0]: return row[0]
    except (OSError,sqlite3.Error): return None

def pretty(t, pair):
    t=t.replace("\u2581"," ").replace("<unk>","").strip()
    t=re.sub(r" +([,;.!?，。？！、；：])",r"\1",t)
    if pair=="en_zh":
        t=re.sub(r"(?<=["+han+"，。？！：；、]) +(?=["+han+"“（])","",t)
        t=re.sub(r"(?<=["+han+r"])\s*([,;:?!])",lambda m:{",":"，",";":"；",":":"：","?":"？","!":"！"}[m[1]],t)
        t=re.sub(r"(?<=["+han+r"])\.(?=\s|$|["+han+"])",'。',t)
        t=re.sub(r"(?<=["+han+r"])\s*(?:\(|（)\s*&?[A-Z]\s*(?:\)|）)$","",t)
    else:
        t=re.sub(r"(?<=[a-zA-Z])\s+(['’](?:s|m|ll|t|re|ve|d))\b",r"\1",t)
    return t.strip()

# Split long inputs at natural boundaries, never truncate to the model's input limit.
def parts(s,tok):
    # A single translation window can silently compress lists or repeated sentences.
    # Keep each complete sentence, even one repeated many times in a long message.
    breaks=re.split(r'(?<=[。！？])(?=[^\s。！？…”’」』])|(?<=[。！？])\s+|(?<=[!?])\s+(?=[A-Z0-9])|(?<=\.)\s+(?=[A-Z0-9])',s)
    if len(breaks)>1:
        return [p for chunk in breaks if chunk.strip() for p in parts(chunk.strip(),tok)]
    if len(s)<360 and len(tok.encode(s))<=126:
        return [s]
    candidates=[m.end() for m in re.finditer(r"(?<=[。？！])|(?<=[.!?])\s+",s)]
    pivot=min(candidates,key=lambda p:abs(p-len(s)/2),default=0)
    if not 0<pivot<len(s):
        candidates=[m.end() for m in re.finditer(r"[\s;，,；：、]",s) if 0<m.end()<len(s)]
        pivot=min(candidates,key=lambda p:abs(p-len(s)/2),default=len(s)//2)
        if pivot<0.15*len(s) or pivot>0.85*len(s): pivot=len(s)//2
    return parts(s[:pivot].strip(),tok)+parts(s[pivot:].strip(),tok)

special=re.compile(r"(?:https?://|www\.)[A-Za-z0-9_~:/?#\[\]@!$&'()*+,;=%.\-]*[A-Za-z0-9_~/#=&%\-]|[\w.+\-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}|(?:[A-Za-z]:\\[a-zA-Z0-9_.\\\-]+)|\x60[^\x60\n]{1,200}\x60|[\U0001F000-\U0001FAFF\u2600-\u27bf\uFE0F\u200D]+|(?<!\d)\d{1,2}:\d{2}(?::\d{2})?(?!\d)")
def translate_piece(s,pair,m,tok):
    if not (chinese.search(s) if pair=="zh_en" else re.search("[a-zA-Z]",s)):return s
    encoded=tok.encode(s,out_type=str)
    cap=min(430,max(54,4*len(encoded)+18))
    x=m.translate_batch([encoded],beam_size=4,replace_unknowns=True,
                        max_input_length=0,max_decoding_length=cap,repetition_penalty=1.02,
                        no_repeat_ngram_size=5,return_scores=True)[0]
    t=pretty("".join(x.hypotheses[0]),pair)
    if not t or len(x.hypotheses[0])>=cap or len(t)>max(120,len(s)*10):
        raise ValueError("翻译结果不完整，请将原文分成较短的段落。")
    return t

def sentence(s,pair,m,tok):
    if not s:return s
    # Keep punctuation, identifiers and symbols around independent protected spans.
    tokens=list(special.finditer(s))
    if tokens:
        out=[]; at=0
        protected=[]
        for mt in tokens:
            out.append(s[at:mt.start()]);at=mt.end()
            key="QZX"+str(len(protected)+1)+"XZQ"
            out.append(" "+key+" ");protected.append((key,mt[0]))
        out.append(s[at:])
        masked=re.sub(r"[ \t]+"," ","".join(out)).strip()
        if not (chinese.search(special.sub("",s)) if pair=="zh_en" else re.search("[a-zA-Z]",special.sub("",s))):return s
        if len(tok.encode(masked))<155 and "QZX" not in s.upper():
            t=translate_piece(masked,pair,m,tok)
            if all(t.count(key)==1 for key,_ in protected):
                for key,val in protected:t=t.replace(key,val)
                if "QZX" not in t:return t
        # Retry without the masking tokens. Never pass a damaged link to the caller.
        t=translate_piece(s,pair,m,tok)
        for key,val in protected:
            if re.fullmatch(r"\d+:\d+(?::\d+)?",val) and val not in t:
                t=t.replace(val.replace(':','.'),val)
        if all(t.count(v)==s.count(v) for k,v in protected):return t
        chunks=[];at=0
        for mt in tokens:
            if mt.start()>at:chunks.append(translate_piece(s[at:mt.start()].strip(),pair,m,tok))
            chunks.append(mt[0]);at=mt.end()
        if at<len(s):chunks.append(translate_piece(s[at:].strip(),pair,m,tok))
        return pretty(" ".join(chunks),pair)
    return translate_piece(s,pair,m,tok)

def translate(text,pair,lookup=True):
    if pair not in ("zh_en","en_zh") or len(text)>10000 or not text.strip():raise ValueError("请输入不超过 10000 个字符的文字。")
    if lookup and pair=="en_zh":
        meaning=word_lookup(text)
        if meaning:return {"ok":True,"text":meaning,"engine":"离线词典"}
    m,tok=get_model(pair)
    lines=re.split(r"(\r\n|\r|\n)",text)
    cache={}
    def render(c):
        if c not in cache:cache[c]=sentence(c,pair,m,tok)
        return cache[c]
    for i in range(0,len(lines),2):
        line=lines[i]
        if not line.strip():continue
        left=line[:len(line)-len(line.lstrip())]
        right=line[len(line.rstrip()):]
        items=parts(line.strip(),tok)
        sep=" " if pair=="zh_en" else ""
        lines[i]=left+sep.join(render(c) for c in items if c)+right
    return {"ok":True,"text":"".join(lines),"engine":"本机离线"}

for line in sys.stdin:
    try:
        obj=json.loads(line)
        answer=translate(obj["text"],obj["pair"],obj.get("lookup",True))
    except ValueError as ex:
        answer={"ok":False,"error":"翻译无法完成，请缩短文字后再试。"}
    except Exception as ex:
        answer={"ok":False,"error":"离线翻译暂时不可用，请检查语言包。","kind":type(ex).__name__}
    print(json.dumps(answer,ensure_ascii=True),flush=True)

