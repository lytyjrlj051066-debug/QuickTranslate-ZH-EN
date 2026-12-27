using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Reflection;

[assembly: AssemblyTitle("中英快译")]
[assembly: AssemblyProduct("中英快译")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]
[assembly: AssemblyInformationalVersion("1.1.0")]

namespace QuickZh {
// All matching is local. A mismatch only blocks automatic replacement, never a manual preview.
internal static class Review {
    const string opaquePattern = @"(?:https?://|www\.)[A-Za-z0-9_~:/?#\[\]@!$&'()*+,;=%.\-]*[A-Za-z0-9_~/#=&%\-]|[a-zA-Z0-9_.+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}|[A-Za-z]:\\[a-zA-Z0-9_.\\\-]+|(?:\$\{|\{\{?)[a-zA-Z0-9_:. \-]+\}\}?|%[0-9$.]*[a-zA-Z]|[\uD800-\uDBFF][\uDC00-\uDFFF]";
    const string numberPattern = @"(?<![0-9.])[+\-−]?\s*[0-9]+(?:[.,:][0-9]+)*(?:[eE][+\-]?[0-9]+)?";
    const string sensitivePattern = @"零下|负(?:数|温|值|\s*\d)|摄氏|华氏|\d\s*度|人民币|美元|欧元|金额|价[格钱]|[¥￥$€£℃℉°±‰%％]|[×≈≤≥<>]|尺寸|公差|毫米|厘米|微米|千米|公斤|千克|英寸|(?:[0-9一二三四五六七八九十])\s*(?:元|块|角|米|克|吨|万|亿|日|月|年|时|点|分|秒)|[0-9]\s*(?:[-—–~～至到/+:]|[xX]\s*[0-9])|[+\-−]\s*[0-9]|[0-9]+[.,][0-9]+|(?:\d|\b)\s*(?:mm|cm|km|m|inches|kg|g|usd|rmb|cny|eur|ft|dollars?)\b|(?<![A-Za-z])(?:below|minus|negative|degrees?|percent)\b";
    static Regex R(string s){return new Regex(s,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(160));}
    static readonly Regex Opaque=R(opaquePattern),Numbers=R(numberPattern),Sensitive=R(sensitivePattern);
    static readonly Regex Invalid=R(@"[\x00-\x08\x0b\x0c\x0e-\x1f\u202a-\u202e\u2066-\u2069\ufffc\u2581]|QZX|<unk>");
    // Paths with spaces and internationalized URLs can contain characters beyond
    // the ASCII tokens below. Never auto-write a partial or ambiguous match.
    static readonly Regex ComplexLiteral=R(@"\\|(?:https?://|www\.)[^\s]*[^\x00-\x7F\s]|[^\x00-\x7F\s]+@|@[^\s]*[^\x00-\x7F\s]");
    static readonly Regex Ambiguous=R(@"(?<!\d)\.\s*\d|\p{Cf}|[{}\\/]|[一二三四五六七八九十百千万亿两]+(?:件|个|支|台|份|次|只|本|人|张|盒|箱|套|米|克|元|万|亿)");
    internal static bool CanDisplay(string text){
        return !String.IsNullOrWhiteSpace(text) && !Regex.IsMatch(text,@"[\x00-\x08\x0B\x0C\x0E-\x1F\u007F-\u009F\u200B\u200E\u200F\u202A-\u202E\u2060\u2066-\u2069\uFEFF]");
    }
    static string[] Parts(Regex r,string s){return r.Matches(s).Cast<Match>().Select(m=>m.Value).ToArray();}
    static string CountUnit(string suffix){
        var m=Regex.Match(suffix,@"^\s*(件|个|台|份|次|只|本|人|张|盒|箱|套|[a-zA-Z]+)",RegexOptions.CultureInvariant);
        string u=m.Groups[1].Value.ToLowerInvariant();
        switch(u){
          case "件":case "piece":case "pieces":case "pcs":case "item":case "items":return "piece";
          case "台":case "unit":case "units":return "unit";
          case "次":case "time":case "times":return "time";
          case "人":case "people":case "person":return "person";
          case "份":case "copy":case "copies":return "copy";
          case "个":return "";
          case "盒":case "箱":case "box":case "boxes":return "box";
          default:return u;
        }
    }
    static string[] NumericTokens(string s){
        var a=new List<string>();
        foreach(Match m in Numbers.Matches(s)){
            a.Add(m.Value.Trim()+"|"+CountUnit(s.Substring(m.Index+m.Length,Math.Min(50,s.Length-m.Index-m.Length))));
        }
        return a.ToArray();
    }
    internal static string Reason(string source,string target){
        if(String.IsNullOrWhiteSpace(source)||String.IsNullOrWhiteSpace(target)||source.Length>10000 ||
           target.Length>Math.Max(180,source.Length*10)||target.Length<source.Length/5)return "请核对译文长度";
        if(!Regex.IsMatch(target,"[a-zA-Z]")||Draft.HasHan(target)||!CanDisplay(source)||!CanDisplay(target)||Invalid.IsMatch(source)||Invalid.IsMatch(target))return "请核对文字和格式";
        try{
            string[] a=Draft.Normalize(source).Split('\n'),b=Draft.Normalize(target).Split('\n');
            if(a.Length!=b.Length)return "换行数有变化";
            for(int i=0;i<a.Length;i++){
                if(String.IsNullOrWhiteSpace(a[i])!=String.IsNullOrWhiteSpace(b[i]))return "空行位置有变化";
                if(ComplexLiteral.IsMatch(a[i])||ComplexLiteral.IsMatch(b[i]))return "请核对路径或含特殊字符的链接";
                if(!Parts(Opaque,a[i]).SequenceEqual(Parts(Opaque,b[i])))return "请核对链接、路径或占位符";
                var x=Opaque.Replace(a[i]," ").Normalize(NormalizationForm.FormKC);
                var y=Opaque.Replace(b[i]," ").Normalize(NormalizationForm.FormKC);
                if(Ambiguous.IsMatch(x)||Ambiguous.IsMatch(y))return "请核对小数、数量或特殊符号";
                if(Sensitive.IsMatch(x)||Sensitive.IsMatch(y))return "请核对温度、金额、尺寸或范围";
                if(!NumericTokens(x).SequenceEqual(NumericTokens(y)))return "数字、次数、顺序或单位有变化";
            }
            return null;
        }catch(RegexMatchTimeoutException){return "原文较复杂，请手动核对";}
         catch(ArgumentException){return "请核对文字编码";}
    }
}
internal enum Scope { Unknown, EmptySelection, Selection, Whole, Manual, Screenshot }
internal enum WriteStatus { Skipped, Verified, Uncertain }
internal sealed class RequestReview {
    public readonly string Text,Channel,Destination,Direction;
    public readonly Scope Source;
    public RequestReview(string value,string pair,Options options,Scope scope){
        Text=value;Direction=pair;Channel=options.Channel;Source=scope;
        switch(Channel){
          case "libre":Destination=Options.CheckedEndpoint(options.Server).AbsoluteUri;break;
          case "azure":Destination="api.cognitive.microsofttranslator.com";break;
          case "deepl":Destination=Options.Reveal(options.DeepKey).EndsWith(":fx")?"api-free.deepl.com":"api.deepl.com";break;
          case "ollama":Destination="127.0.0.1:11434 · "+options.LocalModel;break;
          default:Destination="仅在本机离线翻译";break;
        }
    }
    public string RangeLabel {get{
        switch(Source){
            case Scope.Screenshot:return "截图识别文字";
            case Scope.Selection:return "已选文字";
            case Scope.Whole:return "整个输入框";
            default:return "手动输入";
        }
    }}
}
}
