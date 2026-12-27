using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuickZh {
internal sealed class Snip : Form {
    Bitmap screen;
    Rectangle desktop,selection;
    Point origin,pos;
    bool drawing,ready;
    public Bitmap Crop;
    public Rectangle Area;
    public Snip(Rectangle bounds,Bitmap input){
        desktop=bounds; screen=input;
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;TopMost=true;Cursor=Cursors.Cross;
        KeyPreview=true;Bounds=bounds;pos=new Point(Cursor.Position.X-desktop.X,Cursor.Position.Y-desktop.Y);
        BackColor=Color.Black;
    }
    internal static Snip FromDesktop(){
        var rect=SystemInformation.VirtualScreen;
        var b=new Bitmap(rect.Width,rect.Height,PixelFormat.Format32bppRgb);
        try{using(Graphics g=Graphics.FromImage(b))g.CopyFromScreen(rect.X,rect.Y,0,0,b.Size,CopyPixelOperation.SourceCopy);return new Snip(rect,b);}
        catch{b.Dispose();throw;}
    }
    internal static Rectangle MakeArea(Point a,Point b,Size size){
        return Rectangle.Intersect(new Rectangle(Point.Empty,size),Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y)));
    }
    internal static Bitmap Extract(Bitmap b,Rectangle r){
        if(r.Width<5||r.Height<5)return null;
        return b.Clone(r,PixelFormat.Format32bppRgb);
    }
    protected override void OnShown(EventArgs e){base.OnShown(e);Bounds=desktop;Activate();ready=true;Invalidate();}
    protected override void OnDeactivate(EventArgs e){base.OnDeactivate(e);if(ready && Visible && !IsDisposed){ready=false;Close();}}
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Escape){e.Handled=true;ready=false;Close();}base.OnKeyDown(e);}
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Right){ready=false;Close();return;}
        if(e.Button==MouseButtons.Left){drawing=true;Capture=true;origin=pos=e.Location;selection=Rectangle.Empty;Invalidate();}
    }
    protected override void OnMouseMove(MouseEventArgs e){pos=e.Location;if(drawing)selection=MakeArea(origin,pos,screen.Size);Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){
        if(!drawing||e.Button!=MouseButtons.Left)return;
        drawing=false;Capture=false;
        selection=MakeArea(origin,e.Location,screen.Size);
        Crop=Extract(screen,selection);
        if(Crop==null){Invalidate();return;}
        Area=selection;Area.Offset(desktop.Location);ready=false;DialogResult=DialogResult.OK;Close();
    }
    protected override void OnPaint(PaintEventArgs e){
        if(screen==null)return;var g=e.Graphics;g.DrawImageUnscaled(screen,0,0);
        using(var shade=new SolidBrush(Color.FromArgb(89,2,14,20)))g.FillRectangle(shade,ClientRectangle);
        float scale=g.DpiX/96f;
        if(drawing && selection.Width>0 && selection.Height>0){
            g.DrawImage(screen,selection,selection,GraphicsUnit.Pixel);
            using(var line=new Pen(Color.FromArgb(56,238,196),Math.Max(2f,scale*1.7f)))g.DrawRectangle(line,selection);
        }
        string detail=drawing?(selection.Width+" × "+selection.Height+"    松开翻译"):"框选英文即可翻译    Esc 取消";
        using(var font=new Font("Microsoft YaHei UI",10f,FontStyle.Regular)){
            var size=TextRenderer.MeasureText(detail,font);
            var rc=new Rectangle(pos.X+(int)(15*scale),pos.Y+(int)(22*scale),size.Width+(int)(22*scale),size.Height+(int)(12*scale));
            if(rc.Right>ClientSize.Width)rc.X=Math.Max(0,pos.X-rc.Width-10);
            if(rc.Bottom>ClientSize.Height)rc.Y=Math.Max(0,pos.Y-rc.Height-10);
            using(var brush=new SolidBrush(Color.FromArgb(236,8,41,50)))g.FillRectangle(brush,rc);
            TextRenderer.DrawText(g,detail,font,rc,Color.White,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
        }
    }
    protected override void Dispose(bool disposing){if(disposing&&screen!=null){screen.Dispose();screen=null;}base.Dispose(disposing);}
}

internal class Sheet : Form {
    internal static readonly Color Ink=Color.FromArgb(27,45,55), Teal=Color.FromArgb(1,108,100),Muted=Color.FromArgb(77,97,108),Soft=Color.FromArgb(239,246,246);
    protected float scale;
    protected int P(int n){return (int)Math.Round(n*scale);}
    [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(Point pt,uint mode);
    [DllImport("shcore.dll")]static extern int GetDpiForMonitor(IntPtr m,int type,out uint x,out uint y);
    internal static float DpiAt(Point pt){
        try{uint x,y;return GetDpiForMonitor(MonitorFromPoint(pt,2),0,out x,out y)==0?x/96f:1f;}catch{return 1f;}
    }
    protected static Font Face(float size,bool bold){return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Point);}
    protected Sheet(string title,int w,int h,Point loc){
        scale=DpiAt(loc);
        Font=Face(9.5f,false);AutoScaleMode=AutoScaleMode.None;
        BackColor=Color.White;ForeColor=Ink;Text=title;ShowInTaskbar=false;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);KeyPreview=true;MaximizeBox=false;MinimizeBox=false;
        StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.FixedSingle;
        ClientSize=new Size(P(w),P(h));
        var bounds=Screen.FromPoint(loc).WorkingArea;
        Location=new Point(bounds.X+Math.Max(0,(bounds.Width-Width)/2),bounds.Y+Math.Max(0,(bounds.Height-Height)/2));
    }
    protected T Put<T>(T control,int x,int y,int w,int h) where T:Control{
        control.SetBounds(P(x),P(y),P(w),P(h));Controls.Add(control);return control;
    }
    protected Label Caption(string text,int x,int y,int w,int h,float size,bool bold,Color color){
        return Put(new Label{Text=text,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Font=Face(size,bold),ForeColor=color,UseMnemonic=false},x,y,w,h);
    }
    protected Button Btn(string text,int x,int y,int w,int h,bool primary){
        var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,TabStop=true,ForeColor=primary?Color.White:Teal,BackColor=primary?Teal:Soft,Font=Face(9.5f,true),UseVisualStyleBackColor=false};
        b.FlatAppearance.BorderSize=0;
        return Put(b,x,y,w,h);
    }
    protected TextBox Box(string text,int x,int y,int w,bool hidden){
        return Put(new TextBox{Text=text,UseSystemPasswordChar=hidden,BorderStyle=BorderStyle.FixedSingle,Font=Face(10f,false),ForeColor=Ink},x,y,w,30);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys data){if(data==Keys.Escape){Close();return true;}return base.ProcessCmdKey(ref msg,data);}
}

internal sealed class ReviewWindow : Sheet {
    internal ReviewWindow(RequestReview r):base("中英快译 · 核对原文",536,406,Cursor.Position){
        bool local=r.Channel=="offline";
        Caption(r.RangeLabel+"  ·  "+(r.Direction=="zh_en"?"中译英":"英译中"),22,12,486,30,12f,true,Ink);
        Caption(local?"本次将翻译整个输入框，请核对范围。":"仅本次发送以下文字至 "+Options.Labels[r.Channel].Replace(" 优先",""),22,47,490,26,9.7f,true,Teal);
        Put(new TextBox{Text=r.Destination,ReadOnly=true,BorderStyle=BorderStyle.None,BackColor=Color.White,
            AccessibleName="服务地址",ForeColor=Muted,Multiline=true,ScrollBars=ScrollBars.Vertical},22,79,490,43);
        Put(new TextBox{Text=Draft.Normalize(r.Text).Replace("\n","\r\n"),ReadOnly=true,Multiline=true,
            ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.FixedSingle,BackColor=Soft,ForeColor=Ink,
            Font=Face(11f,false),AccessibleName="原文核对"},22,128,490,170);
        Caption(r.Text.Length+" 字符  ·  "+(local?"仅本机处理":"取消后不向该服务发送。截图始终留在本机。"),22,303,490,30,9.3f,false,Muted);
        var cancel=Btn("取消",232,349,105,36,false);cancel.DialogResult=DialogResult.Cancel;
        var send=Btn(local?"翻译整个输入框":"确认本次发送",351,349,161,36,true);send.DialogResult=DialogResult.OK;
        CancelButton=cancel;ActiveControl=cancel;
        TopMost=true;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        if(Height>area.Height-8){AutoScroll=true;AutoScrollMinSize=new Size(P(528),P(407));Height=area.Height-8;Width+=SystemInformation.VerticalScrollBarWidth;Top=area.Y+3;}
    }
    internal static bool Confirm(RequestReview request){
        using(var dialog=new ReviewWindow(request))return dialog.ShowDialog()==DialogResult.OK;
    }
}
internal sealed class ResultView : Sheet {
    TextBox source,target;
    Label heading,note,caption;
    Button translate,copy,swap;
    string pair;
    Engine engine;Options prefs;
    CancellationTokenSource running;
    public ResultView(Engine eng,Options prefs,string direction,Rectangle area):base("中英快译",512,370,area.Location){
        engine=eng;this.prefs=prefs;pair=direction;
        TopMost=true;
        FormBorderStyle=FormBorderStyle.SizableToolWindow;
        MinimumSize=new Size(P(410),P(348));
        heading=Caption("",22,10,306,32,12f,true,Ink);
        swap=Btn("交换语言",382,12,108,30,false);swap.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        var host=Put(new Panel{BackColor=Soft,Padding=new Padding(P(8),P(6),P(8),P(6))},16,50,480,98);
        source=new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,AcceptsReturn=true,BorderStyle=BorderStyle.None,BackColor=Soft,ForeColor=Ink,Font=Face(11f,false),MaxLength=10000,Dock=DockStyle.Fill};
        host.Controls.Add(source);
        host.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        caption=Caption("译文",22,154,466,26,9.4f,true,Teal);
        target=Put(new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical,ReadOnly=true,BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=Ink,Font=Face(12.0f,false)},22,184,468,96);
        target.Anchor=AnchorStyles.Bottom|AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        note=Caption("",22,285,465,26,9.0f,false,Muted);note.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;
        translate=Btn("重新翻译",22,317,108,35,false);translate.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;
        var copyIn=Btn("复制原文",268,317,103,35,false);copyIn.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
        copy=Btn("复制译文",382,317,108,35,true);copy.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
        translate.Click+=async (o,e)=>await Translate();
        swap.Click+=(o,e)=>{
            string before=target.Text;Cancel();
            pair=pair=="zh_en"?"en_zh":"zh_en";Titles();if(!String.IsNullOrWhiteSpace(before))source.Text=before;
            target.Clear();note.Text="按 Ctrl+Enter 翻译";copy.Enabled=false;source.Focus();source.SelectAll();
        };
        copy.Click+=(o,e)=>CopyText(target.Text);copyIn.Click+=(o,e)=>CopyText(source.Text);
        source.TextChanged+=(o,e)=>{if(running!=null)Cancel();if(target.TextLength>0)note.Text="原文有改动，按 Ctrl+Enter 重新翻译";};
        FormClosed+=(o,e)=>Cancel();Titles();copy.Enabled=false;
        var frame=Screen.FromPoint(area.Location).WorkingArea;
        int x=area.Left,y=area.Bottom+P(9);
        if(y+Height>frame.Bottom && area.Y-P(10)-Height>=frame.Top)y=area.Top-Height-P(9);
        Location=new Point(Math.Max(frame.X,Math.Min(x,frame.Right-Width)),Math.Max(frame.Y,Math.Min(y,frame.Bottom-Height)));
    }
    void CopyText(string text){
        try{if(text.Length>0){Clipboard.SetText(text);note.Text="已复制到剪贴板";}}catch{note.Text="剪贴板正在使用，请再试一次。";}
    }
    void Titles(){heading.Text=pair=="zh_en"?"中文    →    英语":"英语    →    简体中文";caption.Text=pair=="zh_en"?"英文译文":"中文释义";}
    void Cancel(){if(running!=null){running.Cancel();running=null;}if(!IsDisposed)translate.Enabled=true;}
    public void Display(string original,Answer answer,string hint){
        if(IsDisposed)return;
        source.Text=Draft.Normalize(original).Replace("\n","\r\n");
        target.Text=Draft.Normalize(answer==null?"":answer.text).Replace("\n","\r\n");
        copy.Enabled=target.TextLength>0;
        note.Text=String.IsNullOrEmpty(hint)?(answer==null?"输入原文后按 Ctrl+Enter 翻译":answer.Label):hint;
        translate.Text=answer==null?"翻译":"重新翻译";
        source.SelectionStart=source.TextLength;source.SelectionLength=0;target.SelectionStart=0;target.SelectionLength=0;
    }
    public async Task Translate(Scope scope=Scope.Manual,CancellationToken parent=default(CancellationToken)){
        if(IsDisposed||String.IsNullOrWhiteSpace(source.Text))return;
        Cancel();var cts=CancellationTokenSource.CreateLinkedTokenSource(parent,CancellationToken.None);running=cts;translate.Enabled=false;copy.Enabled=false;target.Clear();note.Text="正在翻译…";
        string original=source.Text;
        try{
            var r=await engine.Translate(original,pair,prefs,cts.Token,scope,()=>Task.FromResult(!IsDisposed&&running==cts&&original==source.Text));
            if(!IsDisposed && !cts.IsCancellationRequested && original==source.Text){running=null;Display(original,r,"");}
        }catch(OperationCanceledException){if(!IsDisposed&&running==cts)note.Text="已取消本次翻译。";}
         catch{if(!IsDisposed && !cts.IsCancellationRequested)note.Text=prefs.Effective=="offline"?"未取得译文，请检查文字长度和离线模型。":"未取得译文，已确认的服务可能已接到请求。";}
        finally{if(running==cts)running=null;cts.Dispose();if(!IsDisposed&&running==null)translate.Enabled=true;}
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys data){
        if(data==(Keys.Control|Keys.Enter)){var ignored=Translate();return true;}
        return base.ProcessCmdKey(ref msg,data);
    }
}

internal sealed class PrefView : Sheet {
    Options original;
    Button channel;
    int selected;
    TextBox key,extra;
    Label keyName,extraName,guide,status,offlineInfo;
    Button capture,english;
    CheckBox preview,compat,login,whole,service;
    Func<Options,bool?,string> save;
    readonly Startup.State startupState;
    string[] ids;
    public PrefView(Options prefs,Func<Options,bool?,string> apply):this(prefs,apply,Startup.Inspect()){}
    internal PrefView(Options prefs,Func<Options,bool?,string> apply,Startup.State state):base("中英快译设置 · v1.1.0",556,582,Cursor.Position){
        original=prefs.Copy();save=apply;TopMost=false;ShowInTaskbar=true;
        Caption("快捷键",24,12,175,35,13f,true,Ink);
        Caption("按住 ↓，在 0.25 秒内按 ← 或 →",196,15,329,27,9f,false,Muted).TextAlign=ContentAlignment.MiddleRight;
        Caption("框选英文，查看中文释义",25,52,280,32,10f,false,Ink);
        Caption("当前输入框或选区转成英文",25,94,280,32,10f,false,Ink);
        capture=HotButton(prefs.Capture,52);english=HotButton(prefs.English,94);
        Put(new Panel{BackColor=Soft},24,142,508,2);
        Caption("翻译渠道",24,151,147,35,13f,true,Ink);
        channel=Btn("",214,154,317,34,false);
        channel.Name="RouteChoice";
        ids=Options.Labels.Keys.ToArray();
        var menu=new ContextMenuStrip{Font=Face(10f,false)};
        foreach(string id in ids){
            var option=new ToolStripMenuItem(Options.Labels[id]);
            option.Click+=(o,e)=>{int next=Array.IndexOf(ids,id);if(next!=selected){selected=next;Change();}};
            menu.Items.Add(option);
        }
        channel.Click+=(o,e)=>{
            for(int n=0;n<menu.Items.Count;n++)((ToolStripMenuItem)menu.Items[n]).Checked=n==selected;
            menu.Show(channel,new Point(0,channel.Height));
        };
        FormClosed+=(o,e)=>menu.Dispose();
        guide=Caption("",25,192,510,46,9.3f,false,Muted);
        offlineInfo=Caption("  默认仅读取选区。允许整框翻译后，每次仍需确认。\r\n  无法确认选区时，请从托盘打开手动翻译窗口。",25,246,506,60,9.4f,false,Teal);
        offlineInfo.BackColor=Soft;
        keyName=Caption("密钥",25,242,166,28,9.6f,false,Ink);key=Box("",188,242,343,true);
        extraName=Caption("服务地址",25,279,166,28,9.6f,false,Ink);extra=Box("",188,279,343,false);
        Put(new Panel{BackColor=Soft},24,318,508,2);
        preview=Check("中译英时只显示译文，保留输入框原文",328,prefs.Preview);
        compat=Check("允许通过剪贴板替换可核实的网页或聊天选区",362,prefs.AllowCompat);
        whole=Check("无选区时允许核对并翻译整个输入框",396,prefs.AllowWhole);
        service=Check("允许使用所选翻译服务，每次发送前核对原文",430,prefs.AllowService);
        startupState=state;
        string label=state==Startup.State.OtherCopy?"登录启动项指向其他副本，已保留原快捷方式":
            state==Startup.State.Unknown?"无法核对登录启动项，已保留原设置":"登录 Windows 后自动运行此副本";
        login=Check(label,464,state==Startup.State.ThisCopy);login.Name="Login";
        login.Enabled=state==Startup.State.ThisCopy||state==Startup.State.Absent;
        status=Caption("",24,495,508,30,9.1f,false,Color.FromArgb(171,60,30));
        selected=Math.Max(0,Array.IndexOf(ids,prefs.Channel));Change();status.Text=prefs.Notice??"";
        var dismiss=Btn("取消",311,529,98,36,false);dismiss.Click+=(o,e)=>Close();
        var commit=Btn("保存设置",421,529,110,36,true);commit.Click+=(o,e)=>Apply();
        var arrows=Btn("方向键组合",25,529,122,36,false);
        arrows.Click+=(o,e)=>{capture.Text=ArrowSequence.Capture;english.Text=ArrowSequence.English;status.Text="保存后启用方向键组合。右键单击托盘图标可暂停快捷键。";};
        var reset=Btn("字母组合",157,529,122,36,false);
        reset.Click+=(o,e)=>{capture.Text="Ctrl+Alt+Q";english.Text="Ctrl+Alt+Y";status.Text="保存后使用 Ctrl+Alt+Q 和 Ctrl+Alt+Y。";};
        var frame=Screen.FromPoint(Cursor.Position).WorkingArea;
        if(Height>frame.Height-8){AutoScroll=true;AutoScrollMinSize=new Size(P(547),P(583));Height=frame.Height-8;Width+=SystemInformation.VerticalScrollBarWidth;Top=frame.Y+3;}
    }
    CheckBox Check(string s,int y,bool on){return Put(new CheckBox{Text=s,Checked=on,AutoSize=false,Cursor=Cursors.Hand},24,y,512,31);}
    Button HotButton(string label,int y){
        var b=Btn(label,323,y,208,34,false);
        string saved=label;
        b.Click+=(o,e)=>{if(b.Text!="请按组合键…")saved=b.Text;b.Text="请按组合键…";b.Focus();status.Text="字母配两个修饰键。要用方向键，请点左下角“方向键组合”。";};
        b.Leave+=(o,e)=>{if(b.Text=="请按组合键…")b.Text=saved;};
        b.KeyDown+=(o,e)=>{
            if(e.KeyCode<Keys.A||e.KeyCode>Keys.Z)return;
            e.Handled=true;e.SuppressKeyPress=true;
            if((e.Control?1:0)+(e.Alt?1:0)+(e.Shift?1:0)<2){status.Text="请用 Ctrl、Alt、Shift 中的至少两个键加一个字母。";return;}
            b.Text=(e.Control?"Ctrl+":"")+(e.Alt?"Alt+":"")+(e.Shift?"Shift+":"")+e.KeyCode.ToString();
            if(b==capture && english.Text==ArrowSequence.English)english.Text="Ctrl+Alt+Y";
            if(b==english && capture.Text==ArrowSequence.Capture)capture.Text="Ctrl+Alt+Q";
            saved=b.Text;status.Text="";
        };
        return b;
    }
    void Change(){
        key.Text="";extra.Text="";status.Text="";
        string c=ids[selected];channel.Text=Options.Labels[c]+"      ▾";
        offlineInfo.Visible=c=="offline";service.Enabled=c!="offline";service.Checked=c==original.Channel&&c!="offline"&&original.AllowService;
        key.Visible=keyName.Visible=c=="azure"||c=="deepl"||c=="libre";
        extra.Visible=extraName.Visible=c=="azure"||c=="libre"||c=="ollama";
        keyName.Text=c=="libre"?"密钥（可选）":"API 密钥";
        switch(c){
          case "azure":key.Text=Options.Reveal(original.MsKey);extraName.Text="区域（按资源填写）";extra.Text=original.Region;break;
          case "deepl":key.Text=Options.Reveal(original.DeepKey);break;
          case "libre":key.Text=Options.Reveal(original.LibreKey);extraName.Text="完整翻译地址";extra.Text=original.Server;break;
          case "ollama":extraName.Text="本机模型名";extra.Text=original.LocalModel;break;
        }
        if(c=="offline")guide.Text="在本机识别截图并翻译，文字和截图均不上传。\r\n离线词典支持单词及常见短语。";
        else if(c=="ollama")guide.Text="优先调用本机运行的 Ollama 模型（127.0.0.1:11434）。\r\n需要自行配置模型，连接失败时使用内置离线翻译。";
        else guide.Text="勾选允许后逐次核对原文，确认后才发送。服务可能收费。\r\n请求失败时自动使用离线翻译。密钥仅供当前 Windows 用户使用。";
    }
    void Apply(){
        try{
            var p=original.Copy();p.Channel=ids[selected];p.Preview=preview.Checked;p.AllowCompat=compat.Checked;p.AllowWhole=whole.Checked;
            p.AllowService=p.Channel!="offline"&&service.Checked;p.Revision=2;
            p.Capture=capture.Text;p.English=english.Text;
            switch(p.Channel){
                case "deepl":p.DeepKey=Options.Protect(key.Text);break;
                case "azure":p.MsKey=Options.Protect(key.Text);p.Region=extra.Text.Trim();break;
                case "libre":p.LibreKey=Options.Protect(key.Text);p.Server=extra.Text.Trim();break;
                case "ollama":p.LocalModel=extra.Text.Trim();break;
            }
            if(p.AllowService)p.Validate();string issue=save(p,Startup.Requested(startupState,login.Checked));
            if(String.IsNullOrEmpty(issue))Close();else status.Text=issue;
        }catch(Exception ex){status.Text=ex.Message;}
    }
}
}
