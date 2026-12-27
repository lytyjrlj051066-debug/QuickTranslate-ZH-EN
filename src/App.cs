using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuickZh {
internal static class Startup {
    internal enum State { Absent, ThisCopy, OtherCopy, Unknown }
    internal static string Link {get{
        var folder=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        if(String.IsNullOrWhiteSpace(folder))throw new IOException("无法找到当前用户的启动目录。");
        return Path.Combine(folder,"中英快译.lnk");
    }}
    internal static State Classify(string target,string program){
        if(String.IsNullOrWhiteSpace(target)||String.IsNullOrWhiteSpace(program))return State.Unknown;
        return String.Equals(target,program,StringComparison.OrdinalIgnoreCase)?State.ThisCopy:State.OtherCopy;
    }
    internal static State Inspect(){
        object shell=null,shortcut=null;
        try{
            var file=Link;
            try{
                var flags=File.GetAttributes(file);
                if((flags&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)return State.Unknown;
            }catch(FileNotFoundException){return State.Absent;}
            Type st=Type.GetTypeFromProgID("WScript.Shell");
            shell=Activator.CreateInstance(st);
            // Opening an existing link only. Inspection never calls Save or Run.
            shortcut=st.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{file});
            var target=(string)shortcut.GetType().InvokeMember("TargetPath",BindingFlags.GetProperty,null,shortcut,null);
            return Classify(target,Application.ExecutablePath);
        }catch{return State.Unknown;}
        finally{
            if(shortcut!=null)Marshal.ReleaseComObject(shortcut);
            if(shell!=null)Marshal.ReleaseComObject(shell);
        }
    }
    internal static bool? Requested(State initial,bool selected){
        if(initial!=State.Absent&&initial!=State.ThisCopy)return null;
        return selected==(initial==State.ThisCopy)?(bool?)null:selected;
    }
    internal static bool CanChange(State current,bool on){
        return current==(on?State.Absent:State.ThisCopy);
    }
    internal static void Set(bool on){
        if(!CanChange(Inspect(),on))throw new IOException("启动项已变化，未覆盖原快捷方式。");
        Type shellType=Type.GetTypeFromProgID("WScript.Shell");
        object shell=Activator.CreateInstance(shellType);object shortcut=null;
        try{
            shortcut=shellType.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{Link});
            Type type=shortcut.GetType();
            string path=(string)type.InvokeMember("TargetPath",BindingFlags.GetProperty,null,shortcut,null);
            if(File.Exists(Link) && !String.Equals(path,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))throw new Exception("启动文件夹已有其他同名快捷方式。");
            if(!on){File.Delete(Link);return;}
            if(File.Exists(Link))return;
            Action<string,object> set=(k,v)=>type.InvokeMember(k,BindingFlags.SetProperty,null,shortcut,new[]{v});
            set("TargetPath",Application.ExecutablePath);set("Arguments","--tray");set("WorkingDirectory",Options.Root);
            set("Description","中英快译 · 截图查词与输入框翻译");set("IconLocation",Application.ExecutablePath+",0");
            type.InvokeMember("Save",BindingFlags.InvokeMethod,null,shortcut,null);
            if(Inspect()!=State.ThisCopy)throw new IOException();
        }finally{if(shortcut!=null)Marshal.ReleaseComObject(shortcut);Marshal.ReleaseComObject(shell);}
    }
}
internal sealed class Hotkeys : NativeWindow,IDisposable {
    internal event Action<int> Trigger;
    public bool Q,Y;
    readonly Control dispatcher=new Control();
    ArrowListener arrows;
    IntPtr settings;
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool SetWindowText(IntPtr h,string text);
    public IntPtr SettingsWindow {
        set{settings=value;if(arrows!=null)arrows.SettingsWindow=value;}
    }
    public bool ArrowMode {get{return arrows!=null;}}
    public bool Listening {get{return ArrowMode && arrows.Active;}}
    public Hotkeys(){
        var cp=new CreateParams{Caption="QuickZh.Hotkeys",Parent=(IntPtr)(-3)};
        CreateHandle(cp);
        var created=dispatcher.Handle;
    }
    public static bool Parse(string label,out uint mask,out uint key){
        mask=0x4000;key=0;if(String.IsNullOrEmpty(label))return false;
        string[] parts=label.Split('+');
        foreach(var item in parts){
            if(item=="Ctrl")mask|=2;else if(item=="Alt")mask|=1;else if(item=="Shift")mask|=4;
            else if(item.Length==1 && item[0]>='A' && item[0]<='Z' && key==0)key=item[0];else return false;
        }
        return key!=0 && new uint[]{3,5,6,7}.Contains(mask&7);
    }
    bool Register(int id,string label){uint m,k;return Parse(label,out m,out k) && Native.RegisterHotKey(Handle,id,m,k);}
    internal static bool Supported(Options p){
        uint m,k,m2,k2;
        return (p.Capture==ArrowSequence.Capture && p.English==ArrowSequence.English) ||
            (Parse(p.Capture,out m,out k) && Parse(p.English,out m2,out k2) && (k!=k2 || m!=m2));
    }
    public string Bind(Options p){
        Clear();
        if(p.Capture==ArrowSequence.Capture || p.English==ArrowSequence.English){
            if(p.Capture!=ArrowSequence.Capture || p.English!=ArrowSequence.English)
                return "请成对设置方向键，或先还原快捷键再改为字母组合。";
            ArrowListener next=null;
            next=new ArrowListener((id,window,field)=>{
                dispatcher.BeginInvoke((Action)delegate{
                    if(arrows!=next || !next.Active || window!=Native.GetForegroundWindow() ||
                        window==settings || field!=ArrowListener.Focused(window))return;
                    if(Trigger!=null)Trigger(id);
                });
            });
            next.SettingsWindow=settings;
            arrows=next;
            if(!next.Start()){Clear();return "方向键组合未启用。可尝试恢复快捷键或改用字母组合。";}
            Q=Y=true;
            SetWindowText(Handle,"QuickZh.Hotkeys.Arrows");
            return null;
        }
        Q=Register(1,p.Capture);Y=Register(2,p.English);
        if(!Q || !Y)return String.Join("、",new[]{Q?"":p.Capture,Y?"":p.English}.Where(v=>v.Length>0))+" 已占用或无效，请更换组合键。";
        return null;
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x0312 && !ArrowMode && Trigger!=null){
            int id=m.WParam.ToInt32();if((id==1 && Q)||(id==2 && Y))Trigger(id);return;
        }
        base.WndProc(ref m);
    }
    public void Clear(){
        if(arrows!=null){
            var old=arrows;arrows=null;old.Dispose();
            SetWindowText(Handle,"QuickZh.Hotkeys");
        }else{
            if(Q)Native.UnregisterHotKey(Handle,1);
            if(Y)Native.UnregisterHotKey(Handle,2);
        }
        Q=Y=false;
    }
    public void Dispose(){Clear();dispatcher.Dispose();DestroyHandle();}
}

internal sealed class Tray : ApplicationContext {
    readonly Hotkeys shortcuts;
    readonly NotifyIcon icon;
    readonly ContextMenuStrip menu;
    readonly Engine engine=new Engine(ReviewWindow.Confirm);
    readonly System.Windows.Forms.Timer clock;
    readonly EventWaitHandle showPrefs,quit;
    readonly ToolStripMenuItem commandSnip,english,channel,pause;
    Options prefs;
    PrefView prefWindow;ResultView view;Snip capture;
    CancellationTokenSource active;
    bool shuttingDown,paused;
    string issue;
    int ticks;
    internal Tray(bool open){
        prefs=Options.Load();
        menu=new ContextMenuStrip{ShowImageMargin=false,Font=new Font("Microsoft YaHei UI",9.7f)};
        icon=new NotifyIcon{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),Text="中英快译",ContextMenuStrip=menu};
        commandSnip=Add("截图翻译",()=>Trigger(1));
        english=Add("中文转英文",()=>ShowEditor("zh_en"));english.ToolTipText="点击打开手动翻译。直接替换请在输入框中按快捷键。";
        Add("打开翻译窗口",()=>ShowEditor("en_zh"));
        menu.Items.Add(new ToolStripSeparator());
        channel=Add("仅本机离线",Settings);
        Add("设置与快捷键",Settings);
        pause=Add("暂停快捷键",TogglePause);
        menu.Items.Add(new ToolStripSeparator());
        Add("退出中英快译",()=>ExitThread());
        icon.DoubleClick+=(s,e)=>Settings();
        shortcuts=new Hotkeys();shortcuts.Trigger+=Trigger;issue=shortcuts.Bind(prefs);
        UpdateTray();icon.Visible=true;
        showPrefs=new EventWaitHandle(open,EventResetMode.AutoReset,Program.Instance+"-show");
        quit=new EventWaitHandle(false,EventResetMode.AutoReset,Program.Instance+"-quit");
        clock=new System.Windows.Forms.Timer{Interval=400};clock.Tick+=Tick;clock.Start();
    }
    void Tick(object s,EventArgs e){
        if(quit.WaitOne(0)){ExitThread();return;}
        if(showPrefs.WaitOne(0))Settings();
        if(++ticks==5 && !paused){if(issue!=null)Tell(issue);else if(prefs.Notice!=null)Tell(prefs.Notice);}
        if(!paused && shortcuts.ArrowMode && !shortcuts.Listening){
            shortcuts.Clear();issue="方向键监听已停止，将自动重试。";UpdateTray();
        }
        if(ticks%75==0){
            engine.Trim();
            if(!paused&&issue!=null&&active==null){issue=shortcuts.Bind(prefs);UpdateTray();}
        }
    }
    ToolStripMenuItem Add(string label,Action fn){
        var row=new ToolStripMenuItem(label);row.Click+=(s,e)=>fn();menu.Items.Add(row);return row;
    }
    void TogglePause(){
        paused=!paused;
        if(paused){
            shortcuts.Clear();issue=null;
            if(active!=null)active.Cancel();
            if(capture!=null&&!capture.IsDisposed)capture.Close();
        }
        else issue=shortcuts.Bind(prefs);
        UpdateTray();if(issue!=null)Tell(issue);
    }
    void UpdateTray(){
        pause.Text=paused?"恢复快捷键":"暂停快捷键";
        commandSnip.Text="截图查英文      "+prefs.Capture+(paused?"（暂停）":shortcuts.Q?"":"（未启用）");
        english.Text="输入转英文      "+prefs.English+(paused?"（暂停）":shortcuts.Y?"":"（未启用）");
        string route=Options.Labels[prefs.Effective];channel.Text="翻译渠道      "+route;
        icon.Text="中英快译  ·  "+route+"\n"+(paused?"快捷键已暂停":issue!=null?"请检查快捷键设置":"截图 "+prefs.Capture+"    中译英 "+prefs.English);
    }
    void Tell(string message){if(!shuttingDown)icon.ShowBalloonTip(2800,"中英快译",message,ToolTipIcon.Info);}
    void Settings(){
        if(prefWindow!=null&&!prefWindow.IsDisposed){prefWindow.Activate();return;}
        prefWindow=new PrefView(prefs,Change);
        prefWindow.HandleCreated+=(s,e)=>shortcuts.SettingsWindow=prefWindow.Handle;
        prefWindow.HandleDestroyed+=(s,e)=>shortcuts.SettingsWindow=IntPtr.Zero;
        prefWindow.Show();prefWindow.Activate();
    }
    string Change(Options p,bool? login){
        if(active!=null)return "正在翻译，请稍后保存。";
        if(p.Capture==p.English)return "请为两项功能选择不同的组合键。";
        bool linkChanged=false;
        bool rebind=!paused && (p.Capture!=prefs.Capture || p.English!=prefs.English || issue!=null);
        if(!Hotkeys.Supported(p))return "请选择方向键组合，或为两项功能设置字母组合键。";
        string problem=rebind?shortcuts.Bind(p):null;
        if(problem!=null){issue=shortcuts.Bind(prefs);UpdateTray();return problem;}
        if(prefs.Preview&&!p.Preview && MessageBox.Show(prefWindow,"仅在选区、焦点和数字等校验通过时自动替换。机器翻译仍可能有误。确定启用吗？","启用自动替换",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
            if(rebind)issue=shortcuts.Bind(prefs);UpdateTray();return "已保留仅预览设置。";
        }
        try{
            if(login.HasValue){Startup.Set(login.Value);linkChanged=true;}
            p.Save();
        }catch{
            bool rollbackFailed=false;
            try{if(linkChanged)Startup.Set(!login.Value);}catch{rollbackFailed=true;}
            if(rebind)issue=shortcuts.Bind(prefs);UpdateTray();
            return rollbackFailed?"设置未保存，启动项未能恢复。请核对 Windows 启动文件夹。":"未能保存。请核对原配置、启动项、文件权限及备份。";
        }
        prefs=p;issue=null;UpdateTray();if(view!=null && !view.IsDisposed)view.Close();return null;
    }
    ResultView NewView(string pair,Rectangle area,string original,Answer answer,string note){
        if(view!=null&&!view.IsDisposed)view.Close();
        view=new ResultView(engine,prefs,pair,area);
        view.Display(original,answer,note);view.Show();view.Activate();
        return view;
    }
    void ShowEditor(string pair){NewView(pair,new Rectangle(Cursor.Position,Size.Empty),"",null,"");}

    async void Trigger(int id){
        if(shuttingDown)return;
        if(active!=null){active.Cancel();if(capture!=null&&!capture.IsDisposed)capture.Close();return;}
        if(prefWindow!=null&&!prefWindow.IsDisposed && prefWindow.ContainsFocus)return;
        var origin=id==2?Focus.Get():null;
        var job=new CancellationTokenSource();active=job;
        try{
            if(id==1)await Screenshot(job.Token);
            if(id==2)await ToEnglish(origin,job.Token);
        }catch(OperationCanceledException){}
        catch{Tell("本次翻译未完成，请重新框选或在托盘打开翻译窗口。");}
        finally{if(active==job)active=null;job.Dispose();}
    }
    async Task Screenshot(CancellationToken token){
        if(view!=null&&!view.IsDisposed)view.Close();
        await Task.Delay(125,token);
        using(var overlay=Snip.FromDesktop()){
            capture=overlay;
            var done=overlay.ShowDialog();capture=null;
            if(done!=DialogResult.OK || overlay.Crop==null)return;
            using(var piece=overlay.Crop){
                var box=overlay.Area;
                overlay.Dispose();token.ThrowIfCancellationRequested();
                var card=NewView("en_zh",box,"",null,"正在本机识别英文…");
                string raw;
                try{raw=await ReadScreen.Recognize(piece);}
                catch(ReadScreen.Unavailable ex){
                    if(!card.IsDisposed&&!token.IsCancellationRequested)card.Display("",null,ex.Message);
                    return;
                }
                if(card.IsDisposed||token.IsCancellationRequested)return;
                if(String.IsNullOrWhiteSpace(raw)){card.Display("",null,"未识别到英文，请放大文字后再框选。");return;}
                card.Display(raw,null,"");await card.Translate(Scope.Screenshot,token);
            }
        }
    }
    async Task ToEnglish(Focus f,CancellationToken token){
        if(f==null){Tell("请在可编辑的普通输入框内使用中译英。");return;}
        if(!await Native.Released()||!f.Still())return;
        token.ThrowIfCancellationRequested();
        var options=prefs.Copy();
        var d=await Editor.Read(f,options.AllowWhole);
        if(!f.Still()||token.IsCancellationRequested)return;
        if(d==null||d.Range==Scope.Unknown){
            Tell("无法确认选区。请通过托盘的“输入转英文”粘贴要翻译的部分。");return;
        }
        if(!d.Selected && !options.AllowWhole){
            Tell("请先选中文字。也可以在设置中启用整框翻译确认。");return;
        }
        if(String.IsNullOrWhiteSpace(d.Text)){Tell("未读到文字，请重新选择。");return;}
        if(!Draft.HasHan(d.Text)){Tell("没有检测到中文，已保留原文。");return;}
        if(d.Text.Length>10000 || (!d.Selected && d.Text.Length>3000)){
            Tell("文字较长，请先选中要翻译的段落，每次最多一万字符。");return;
        }
        if(!f.Still())return;
        var scope=d.Selected?Scope.Selection:Scope.Whole;
        Answer answer;
        try{
            answer=await engine.Translate(d.Text,"zh_en",options,token,scope,async ()=>{
                if(!f.Still())return false;
                var fresh=await Editor.Read(f,options.AllowWhole);
                return !shuttingDown && !token.IsCancellationRequested && f.Still() && d.Same(fresh);
            });
        }catch(OperationCanceledException){if(!token.IsCancellationRequested)Tell("确认已取消或输入框有变化，未继续翻译。");return;}
         catch(InvalidOperationException){Tell("未完成翻译，请检查服务、模型和依赖。若已确认，服务可能已接到请求。");return;}
        token.ThrowIfCancellationRequested();
        if(shuttingDown)return;
        if(!f.Still()){Tell("输入焦点已变，已取消替换。");return;}
        string reason=Review.Reason(d.Text,answer.text);
        string detail=reason!=null?reason+"，请人工复核。":answer.Label;
        if(ClipboardLease.MayApply(d,answer.text,options,token.IsCancellationRequested)){
            WriteStatus result;
            try{result=await ClipboardLease.Apply(f,d,answer.text,options,token);}
            catch{result=WriteStatus.Uncertain;}
            if(result==WriteStatus.Verified){if(answer.fallback)Tell(answer.Label);return;}
            if(result==WriteStatus.Uncertain){Tell("写回结果待核对。请检查原输入框，未自动重试。");return;}
            detail="未满足写回条件，请核对原文。";
        }else if(reason==null&&!options.Preview)detail="此输入框仅支持预览，请手动复制译文。";
        if(answer.fallback&&detail!=answer.Label)detail=(answer.attempted?"已尝试服务，改用离线。":"已改用离线。")+detail;
        if(!f.Still()||shuttingDown||token.IsCancellationRequested)return;
        var again=await Editor.Read(f,options.AllowWhole);
        if(!f.Still()||!d.Same(again)||shuttingDown||token.IsCancellationRequested){Tell("输入内容有变化，未继续替换。");return;}
        NewView("zh_en",new Rectangle(Cursor.Position,Size.Empty),d.Text,answer,detail);
    }
    protected override void ExitThreadCore(){
        shuttingDown=true;clock.Stop();clock.Dispose();
        if(active!=null)active.Cancel();
        if(view!=null&&!view.IsDisposed)view.Close();
        if(capture!=null&&!capture.IsDisposed)capture.Close();
        if(prefWindow!=null&&!prefWindow.IsDisposed)prefWindow.Close();
        icon.Visible=false;icon.Dispose();menu.Dispose();shortcuts.Dispose();engine.Dispose();showPrefs.Dispose();quit.Dispose();
        base.ExitThreadCore();
    }
}
internal class Program {
    public static readonly string Instance=@"Local\QuickZh.Translate."+WindowsIdentity.GetCurrent().User.Value;
    [STAThread] public static int Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        return RunSingle(Instance,args,open=>{
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException+=(s,e)=>{ };
            Application.Run(new Tray(open));
        });
    }
    internal static int RunSingle(string name,string[] args,Action<bool> run){
        bool created;
        using(var mutex=new Mutex(true,name,out created)){
            if(!created){
                if(!args.Contains("--tray")){
                    try{using(var signal=EventWaitHandle.OpenExisting(name+(args.Contains("--quit")?"-quit":"-show")))signal.Set();}catch{}
                }
                return 0;
            }
            try{
                if(!args.Contains("--quit"))run(!args.Contains("--tray"));
                return 0;
            }catch{return 1;}
            finally{mutex.ReleaseMutex();}
        }
    }
}
}
