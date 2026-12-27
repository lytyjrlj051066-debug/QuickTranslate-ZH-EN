using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Text;
namespace QuickZh {
internal static class Regression {
    static int count;
    static string sandbox,engineDir;
    static void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);count++;}
    static void Throws<T>(Action fn,string name) where T:Exception {
        try{fn();}catch(T){Check(true,name);return;}Check(false,name);
    }
    static void StartupCases(){
        const string own=@"D:\演示 副本\中英快译.exe";
        Check(Startup.Classify(own,own)==Startup.State.ThisCopy,"own copy");
        Check(Startup.Classify(own.ToLowerInvariant(),own)==Startup.State.ThisCopy,"case-insensitive program path");
        Check(Startup.Classify(@"E:\旧版本\中英快译.exe",own)==Startup.State.OtherCopy,"other copy");
        Check(Startup.Classify("",own)==Startup.State.Unknown,"unreadable target");
        foreach(Startup.State s in Enum.GetValues(typeof(Startup.State))){
            foreach(bool on in new[]{true,false}){
                bool? wanted=Startup.Requested(s,on);
                bool ok=on?s==Startup.State.Absent:s==Startup.State.ThisCopy;
                Check(wanted.HasValue==ok&&(!ok||wanted.Value==on),"request "+s+" "+on);
                Check(Startup.CanChange(s,on)==ok,"stale guard "+s+" "+on);
            }
            using(var form=new PrefView(new Options(),(opts,change)=>null,s)){
                var box=form.Controls.OfType<CheckBox>().Single(c=>c.Name=="Login");
                Check(box.Checked==(s==Startup.State.ThisCopy),"correct startup display "+s);
                Check(box.Enabled==(s==Startup.State.Absent||s==Startup.State.ThisCopy),"correct ownership "+s);
                Check(!form.Visible,"hidden ownership test");
            }
        }
        Console.WriteLine("PASS four startup states, explicit changes only, stale and unrelated shortcuts protected (no link changed)");
    }
    static void SafeCases(){
        Action<string,string> reject=(a,b)=>Check(!Draft.Safe(a,b),"must preview: "+a+" / "+b);
        reject(@"文件 D:\My Files\a.txt",@"File D:\My Files\b.txt");
        reject("文件 /home/user/demo.txt","File /home/user/new.txt");
        reject("文件 ./images/demo.png","File ./images/new.png");
        reject("地址 https://example.org/测试","URL https://example.org/");
        reject("改成 .5","Change to .8");
        reject("参数 - .5","Value .5");
        reject("买十二盒","Buy two boxes");
        reject("请处理 {name!r}","Process {key!r}");
        reject("分配 \u200B2","Assign 2");
        Check(Draft.Safe("邮件 demo@example.org","Email demo@example.org"),"same email");
        Check(Draft.Safe("网址 https://example.org/part_2?q=5","URL https://example.org/part_2?q=5"),"literal url same");
        Check(!Review.CanDisplay("visible\u200Bhidden")&&!Review.CanDisplay("a\u202eb")&&Review.CanDisplay("a\nb\tc"),"visible payload");
        reject("请买12件","Buy 120 pieces");
        reject("请买12件","Buy 13 pieces");
        reject("请买12件","Buy 12 boxes");
        reject("请买12盒","Buy 120 boxes");
        reject("请买12盒","Buy 12 pieces");
        reject("请买12件再买12件","Buy 12 pieces");
        reject("温度是零下12摄氏度","It is below 12 C");
        reject("距离为-12.5毫米","Distance is 12.5 mm");
        reject("负12","Buy 12");
        reject("输入1至10","Enter 1 to 10");
        reject("公差 ±0.01","Tolerance 0.01");
        reject("金额 10 元","CNY 10");
        reject("有 2 件，另外 8 件","8 pieces and 2 pieces");
        reject("时间 10:30","Time 10:31");
        reject("测试 https://example.org/demo","Test https://example.org/demos");
        reject("测试 a@example.org","Test a@example.org.au");
        reject("文件 D:\\demo\\a.txt","File D:\\demo\\b.txt");
        reject("测试 {name}","Test {names}");
        reject("测试\n换行","Test");
        reject("测试","Test 3");
        reject("测试","Test <unk>");
        reject("测试","测");
        reject("测试",null);
        reject("测试",new String('a',10001));
        Check(Draft.Safe("请买12件","Buy 12 pieces."),"exact positive");
        Check(Draft.Safe("你好\r\n网址 https://example.org/demo","Hello\nURL https://example.org/demo"),"preserved url + newline");
        Check(Draft.Safe("测试 {name}","Test {name}"),"same placeholder");
        Check(Draft.Safe("你好","Hello"),"simple text");
        var d=new Draft{Full="前面\n你好\n后面",Text="你好",Start=3,End=5,Id="one",Known=true,Selected=true,Mode="uia"};
        Check(d.Range==Scope.Selection,"selected");
        var after=new Draft{Full="前面\r\nHello\r\n后面",Id="one",Mode="uia"};
        Check(d.VerifiedAfter(after,"Hello"),"exact replacement");
        after.Full="Hello";Check(!d.VerifiedAfter(after,"Hello"),"lost context");
        after.Full="前面\nHello\n后面";after.Id="two";Check(!d.VerifiedAfter(after,"Hello"),"other editor");
        Check(!d.VerifiedAfter(null,"Hello"),"cannot confirm after");
        var opt=new Options();
        Check(!ClipboardLease.MayApply(d,"Hello",opt,false),"default preview");
        opt.Preview=false;
        Check(!ClipboardLease.MayApply(d,"Hello",opt,false),"no compatibility");
        opt.AllowCompat=true;
        Check(ClipboardLease.MayApply(d,"Hello",opt,false),"confirmed UIA selection");
        Check(!ClipboardLease.MayApply(d,"Hello",opt,true),"cancel");
        d.Selected=false;
        Check(!ClipboardLease.MayApply(d,"Hello",opt,false),"whole off");
        opt.AllowWhole=true;
        Check(!ClipboardLease.MayApply(d,"Hello",opt,false),"UIA whole preview only");
        d.Mode="native";
        Check(ClipboardLease.MayApply(d,"Hello",opt,false),"native after opt-in");
        d.Known=false;
        Check(!ClipboardLease.MayApply(d,"Hello",opt,false),"unknown");
        Check(ClipboardLease.CanRestore(10,11,11),"own clipboard operation");
        Check(!ClipboardLease.CanRestore(10,11,12)&&!ClipboardLease.CanRestore(10,10,10),"keep user clipboard");
        Check(Draft.Safe("进度正常","Progress is normal"),"ordinary progress");
        Check(Draft.Safe("请买 12 盒","Buy 12 boxes."),"unit count");
        Check(!Draft.Safe("温度 12 度","Temperature 12"),"temperature unit");
        Check(!Hotkeys.Supported(new Options{Capture="Ctrl+Alt+Q",English="Alt+Ctrl+Q"}),"equivalent bindings");
    }
    static void Lifecycle(){
        string key=@"Local\QuickZh.Test."+Guid.NewGuid().ToString("N");
        int runs=0;
        Action<bool> block=v=>{runs++;};
        Check(Program.RunSingle(key,new[]{"--quit"},block)==0 && runs==0,"no owner exit");
        int result=Program.RunSingle(key,new[]{"--tray"},open=>{
            Check(!open,"tray mode");
            using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,key+"-show"))
            using(var quit=new EventWaitHandle(false,EventResetMode.AutoReset,key+"-quit")){
                Check(Program.RunSingle(key,new string[0],block)==0 && show.WaitOne(200) && !quit.WaitOne(0),"show one settings");
                Check(Program.RunSingle(key,new[]{"--tray"},block)==0 && !show.WaitOne(0)&&!quit.WaitOne(0),"tray stays quiet");
                Check(Program.RunSingle(key,new[]{"--quit"},block)==0 && quit.WaitOne(200)&&!show.WaitOne(0),"forward exit");
            }
        });
        Check(result==0&&runs==0,"owner only");
        Check(Program.RunSingle(key,new string[0],open=>{if(open)runs++;})==0&&runs==1,"reopen after quit");
        using(var bitmap=new Bitmap(24,24)){
            Throws<ReadScreen.Unavailable>(()=>ReadScreen.Recognize(bitmap,()=>null).GetAwaiter().GetResult(),"missing OCR");
            Throws<ReadScreen.Unavailable>(()=>ReadScreen.Recognize(bitmap,()=>{throw new InvalidOperationException();}).GetAwaiter().GetResult(),"unavailable OCR");
        }
        using(var engine=new Engine()){
            var view=new ResultView(engine,new Options(),"en_zh",new Rectangle(0,0,50,50));
            view.Display("",null,new ReadScreen.Unavailable().Message);
            Check(view.Controls.OfType<Label>().Any(x=>x.Text.Contains("英语 OCR")&&x.Text.Contains("手动")),"manual fallback");
            Snap(view,"missing-ocr");
        }
        Console.WriteLine("Instance signals and missing OCR PASS (isolated owner and hidden fallback window)");
    }
    static void Config(){
        string file=Path.Combine(sandbox,"偏好 设置.json");
        var o=Options.ReadAt(file);
        Check(o.Effective=="offline"&&o.Preview&&!o.AllowService&&!o.AllowWhole&&!o.AllowCompat&&o.Capture==ArrowSequence.Capture&&o.English==ArrowSequence.English,"no user data");
        Check(!File.Exists(file),"no auto-write");
        const string sample="synthetic-test-only";
        string encoded=Options.Protect(sample);
        var raw=Options.Json.Serialize(new {Capture="Ctrl+Alt+Q",English="Ctrl+Alt+Y",Preview=false,AllowCompat=true,Channel="deepl",DeepKey=encoded,Server="https://service.invalid/path"});
        File.WriteAllText(file,raw);
        var p=Options.ReadAt(file);
        Check(p.Capture=="Ctrl+Alt+Q"&&p.English=="Ctrl+Alt+Y"&&p.Channel=="deepl"&&p.Server=="https://service.invalid/path","retain preferences");
        Check(p.Preview&&!p.AllowCompat&&!p.AllowService&&p.Effective=="offline"&&Options.Reveal(p.DeepKey)==sample,"old safe defaults");
        Check(File.ReadAllText(file)==raw&&p.KeepBackup,"not migrated without explicit save");
        p.AllowService=true;p.SaveAt(file);
        Check(!File.ReadAllText(file).Contains(sample),"no plaintext");
        Check(Directory.GetFiles(sandbox,"*.bak").Any(x=>File.ReadAllText(x)==raw),"backup original");
        var re=Options.ReadAt(file);
        Check(re.Effective=="deepl" && re.Preview && !re.KeepBackup && re.DeepKey==encoded,"reload saved");
        re.DeepKey="broken";re.Preview=false;re.SaveAt(file);
        re=Options.ReadAt(file);
        Check(!re.AllowService&&re.Preview&&re.KeepBackup&&re.DeepKey=="broken","unreadable secret");
        foreach(string damaged in new[]{"{","null","[]","{}","{\"AllowWhole\":true,\"Preview\":false}"}){
            File.WriteAllText(file,damaged);re=Options.ReadAt(file);
            Check(re.Preview&&!re.AllowWhole&&re.Effective=="offline"&&File.ReadAllText(file)==damaged,"corrupt file preserved");
        }
        Throws<IOException>(()=>o.SaveAt(Path.Combine(sandbox,"不存在","prefs.json")),"write failure");
        var shared=Path.Combine(sandbox,"shared.json");
        var first=Options.ReadAt(shared);
        first.SaveAt(shared);
        var second=Options.ReadAt(shared);
        first.PinResults=true;first.SaveAt(shared);
        Throws<IOException>(()=>second.SaveAt(shared),"stale preference edit");
        Check(Options.ReadAt(shared).PinResults,"preserve a newer preference image");
        using(File.Open(shared,FileMode.Open,FileAccess.Read,FileShare.None)){
            var locked=Options.ReadAt(shared);
            Check(locked.Preview && !locked.AllowService,"cannot read, safe defaults");
            Throws<IOException>(()=>locked.SaveAt(shared),"locked preference");
        }
        Check(Options.ReadAt(shared).PinResults && !File.ReadAllText(shared).Contains("readImage"),"preserve and hide tracking");
        var broken=Path.Combine(sandbox,"blocked.json");File.WriteAllText(broken,"unchanged");
        File.SetAttributes(broken,FileAttributes.ReadOnly);
        bool fail=false;try{o.SaveAt(broken);}catch(IOException){fail=true;}catch(UnauthorizedAccessException){fail=true;}
        finally{File.SetAttributes(broken,FileAttributes.Normal);}
        Check(fail&&File.ReadAllText(broken)=="unchanged","read-only config retained");
        foreach(string a in new[]{"http://example.org","file:///test","https://service.invalid/?a=2","https://name@service.invalid/"})
            Throws<Exception>(()=>Options.CheckedEndpoint(a),"bad endpoint");
        Check(Options.CheckedEndpoint("http://127.0.0.1:5000/translate").IsLoopback,"local route");
    }
    sealed class Transport : HttpMessageHandler {
        internal int Calls;
        internal string Body,Host,Reply="{\"translatedText\":\"Hello\"}";
        internal bool Fail;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken token){
            token.ThrowIfCancellationRequested();Calls++;
            Body=await req.Content.ReadAsStringAsync();Host=req.RequestUri.Host;
            if(Fail)throw new HttpRequestException("synthetic");
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(Reply,Encoding.UTF8,"application/json")};
        }
    }
    static async Task Canceled(Task<Answer> t){
        try{await t;}catch(OperationCanceledException){Check(true,"canceled");return;}
        Check(false,"expected cancellation");
    }
    static async Task NetworkAndOffline(){
        var t=CancellationToken.None;
        var mock=new Transport();
        var cfg=new Options{Channel="libre",AllowService=true,Server="https://service.invalid/translate"};
        var d=new Draft{Full="before\n你好\nafter",Text="你好",Start=7,End=9,Known=true,Selected=true};
        using(var e=new Engine(null,()=>mock,engineDir)){
            await Canceled(e.Translate(d.Text,"zh_en",cfg,t,Scope.Selection));
            e.Confirm=req=>false;
            foreach(var sc in new[]{Scope.Selection,Scope.Whole,Scope.Manual,Scope.Screenshot,Scope.Unknown,Scope.EmptySelection})
                await Canceled(e.Translate(d.Text,"zh_en",cfg,t,sc));
            e.Confirm=req=>true;
            await Canceled(e.Translate(d.Text,"zh_en",cfg,t,Scope.Selection,()=>Task.FromResult(false)));
            await Canceled(e.Translate(d.Text,"zh_en",cfg,new CancellationToken(true),Scope.Selection));
            e.Confirm=req=>{cfg.Server="https://new.invalid/changed";return true;};
            await Canceled(e.Translate(d.Text,"zh_en",cfg,t,Scope.Selection));
            using(var kill=new CancellationTokenSource()){
                e.Confirm=req=>{kill.Cancel();return true;};
                await Canceled(e.Translate(d.Text,"zh_en",cfg,kill.Token,Scope.Selection));
            }
            Check(e.Requests==0 && mock.Calls==0 && e.Starts==0,"no network on any refusal");
            cfg.AllowWhole=true;
            await Canceled(e.Translate("shown\\0hidden".Replace("\\0","\0"),"zh_en",cfg,t,Scope.Selection));
            await Canceled(e.Translate("请看\u200B隐藏","zh_en",cfg,t,Scope.Manual));
            Check(e.Requests==0 && mock.Calls==0,"zero requests for ambiguous text");
            Console.WriteLine("PASS refusals, focus changes, changed endpoint, cancellation, hidden text: 0 requests");
            int calls=0;
            foreach(var sc in new[]{Scope.Selection,Scope.Manual,Scope.Screenshot,Scope.Whole}){
                mock=new Transport();
                e.Confirm=req=>{calls++;return req.Source==sc&&req.Text=="你好"&&req.Destination==cfg.Server;};
                var result=await e.Translate(d.Text,"zh_en",cfg,t,sc);
                Check(result.text=="Hello" && mock.Calls==1 && !result.fallback&&mock.Host=="new.invalid","only chosen service");
                Check(mock.Body.Contains("你好")&&!mock.Body.Contains("before")&&!mock.Body.Contains("after"),"only the selected middle");
            }
            Check(calls==4,"each service action approved individually");
            Console.WriteLine("PASS selection/manual/OCR/whole: 1 mock request per approval, only the selected middle of a 3-part draft");
            e.Confirm=req=>true;
            string secret=Options.Protect("test-only");
            foreach(var route in new[]{"azure","deepl","ollama"}){
                var check=new Options{Channel=route,MsKey=secret,DeepKey=secret,AllowService=true};
                mock=new Transport{Reply=route=="azure"?"[{\"translations\":[{\"text\":\"Hello\"}]}]":route=="deepl"?"{\"translations\":[{\"text\":\"Hello\"}]}":"{\"response\":\"Hello\"}"};
                var result=await e.Translate("你好","zh_en",check,t,Scope.Manual);
                Check(mock.Calls==1 && !result.fallback&&result.text=="Hello",route);
            }
            mock=new Transport{Fail=true};
            var recovery=await e.Translate("computer","en_zh",cfg,t);
            Check(recovery.fallback&&recovery.attempted&&recovery.Label.Contains("请求已尝试")&&mock.Calls==1,"visible fallback");
            cfg.AllowService=false;
            e.Confirm=req=>false;
            await Canceled(e.Translate("你好","zh_en",cfg,t,Scope.Whole));
            int requests=e.Requests;
            string[] inputs={"computer","The printer is ready.","请检查 12 个螺栓。","尺寸是 12.5 毫米，温度是 -5 摄氏度。","明天 10:30 见。\n带上 12 个样件。","请先看 https://example.org/demo 然后再告诉我。","总计 120 个，其中 12 个已发货。","室外温度是零下 12 摄氏度。","配合公差为 -0.02 至 +0.01 毫米。","买 12 盒，每盒 12 个。"};
            for(int i=0;i<inputs.Length;i++){
                var r=await e.Translate(inputs[i],i<2?"en_zh":"zh_en",cfg,t);
                Check(r.ok&&r.text.Length>0&&!r.fallback,"offline example "+i);
                if(i==0)Check(r.text.Contains("计算机")&&r.engine.Contains("词典"),"dictionary");
                if(i==1)Check(r.text.Contains("打印机"),"english");
                if(i==2)Check(r.text.Contains("12"),"chinese");
                if(i==4)Check(r.text.Contains("10:30")&&r.text.Contains("\n"),"time and lines");
                if(i==5)Check(r.text.Contains("https://example.org/demo"),"link");
                if(i==7)Check(!Draft.Safe(inputs[i],r.text)&&r.text.Contains("-12"),"negative temperature and forced preview");
                if(i==8)Check(!Draft.Safe(inputs[i],r.text),"force tolerance review");
                Console.WriteLine("sample "+i+" "+r.text.Replace("\n"," / "));
            }
            Check(e.Requests==requests&&e.Starts==1,"no extra service + model reuse");
            Console.WriteLine("PASS local dictionary and two languages: 10 inputs, 1 engine process, 0 additional requests");
        }
        using(var missing=new Engine(null,()=>new Transport(),sandbox)){
            bool failed=false;
            try{await missing.Translate("test","en_zh",new Options(),t);}catch{failed=true;}
            Check(failed&&missing.Requests==0,"missing offline resources");
        }
    }
    static void Snap(Form form,string name){
        using(form){
            var h=form.Handle;
            foreach(Control c in form.Controls){var hc=c.Handle;foreach(Control sub in c.Controls){var hs=sub.Handle;}}
            form.PerformLayout();
            using(var b=new Bitmap(form.Width,form.Height)){
                form.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
                int pixels=0;
                for(int y=48;y<b.Height-15;y+=3)for(int x=30;x<b.Width-25;x+=3)
                    if(b.GetPixel(x,y).GetBrightness()<.78f)pixels++;
                Check(pixels>80,"nonblank "+name);
                b.Save(Path.Combine(sandbox,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            Check(!form.Visible,"offscreen only");
        }
    }
    [STAThread] public static int Main(string[] args){
        try{
            Console.OutputEncoding=new UTF8Encoding(false);
            if(args.Length<2)throw new Exception("Provide engine folder and temporary output folder.");
            engineDir=Path.GetFullPath(args[0]);sandbox=Path.Combine(Path.GetFullPath(args[1]),"test "+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(sandbox);Console.WriteLine(Path.GetFileName(sandbox));
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            int prior=Legacy.Run();Console.WriteLine("Legacy PASS "+prior);
            SafeCases();Config();Lifecycle();StartupCases();Console.WriteLine("Safety & config PASS "+count);
            Task.Run(()=>NetworkAndOffline()).GetAwaiter().GetResult();
            var cfg=new Options{Channel="libre",Server="https://service.invalid/translate",AllowService=true};
            Snap(new ReviewWindow(new RequestReview("只发送这段测试文字","zh_en",cfg,Scope.Selection)),"send");
            Snap(new PrefView(new Options(),(opt,login)=>null),"options");
            Snap(new PrefView(cfg,(opt,login)=>null,Startup.State.Absent),"online");
            Snap(new PrefView(new Options(),(opt,login)=>null,Startup.State.OtherCopy),"other-copy");
            using(var engine=new Engine()){
                var view=new ResultView(engine,cfg,"zh_en",new Rectangle(0,0,50,50));
                view.Display("室外温度是零下 12 摄氏度。",new Answer{text="The outdoor temperature is -12°C."},"请核对温度、金额、尺寸或范围，请人工复核。");
                Snap(view,"result");
            }
            Console.WriteLine("PASS legacy="+prior+" new="+count+" total="+(prior+count));return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
}
