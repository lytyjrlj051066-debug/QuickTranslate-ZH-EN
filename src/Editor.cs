using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;
using System.Collections.Generic;
using System.IO;

namespace QuickZh {
internal static class Native {
    [StructLayout(LayoutKind.Sequential)]internal struct GUI {
        public int Size, Flags;
        public IntPtr Active, Focus, Capture, Menu, Move, Caret;
        public int Left,Top,Right,Bottom;
    }
    [DllImport("user32.dll")]internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
    [DllImport("user32.dll")]internal static extern bool GetGUIThreadInfo(uint thread,ref GUI info);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern int GetClassName(IntPtr w,StringBuilder s,int len);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]internal static extern int GetWindowLong(IntPtr w,int index);
    [DllImport("user32.dll")]internal static extern bool IsWindowEnabled(IntPtr w);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")]internal static extern IntPtr Timeout(IntPtr w,int msg,IntPtr param,IntPtr data,uint flags,uint ms,out IntPtr result);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")]internal static extern IntPtr TimeoutText(IntPtr w,int msg,IntPtr param,StringBuilder data,uint flags,uint ms,out IntPtr result);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")]internal static extern IntPtr TimeoutString(IntPtr w,int msg,IntPtr param,string data,uint flags,uint ms,out IntPtr result);
    [DllImport("user32.dll")]internal static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]internal static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")]internal static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll",SetLastError=true)]internal static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint vk);
    [DllImport("user32.dll")]internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")]internal static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")]internal static extern uint GetDpiForWindow(IntPtr hwnd);
    [StructLayout(LayoutKind.Explicit,Size=40)] struct Stroke {
        [FieldOffset(0)]public uint kind;
        [FieldOffset(8)]public ushort key;
        [FieldOffset(10)]public ushort scan;
        [FieldOffset(12)]public uint flags;
    }
    [DllImport("user32.dll",SetLastError=true)]static extern uint SendInput(uint count,Stroke[] inputs,int size);
    internal static string Class(IntPtr handle){var b=new StringBuilder(255);GetClassName(handle,b,b.Capacity);return b.ToString();}
    internal static bool ModifiersUp(){foreach(int k in new[]{16,17,18,91,92,1,2})if(GetAsyncKeyState(k)<0)return false;return true;}
    internal static async Task<bool> Released(){
        for(int i=0;i<55;i++){if(ModifiersUp())return true;await Task.Delay(20);}return false;
    }
    // Replay only the user's deferred extended Down. A held key gets its real key-up later.
    internal static bool ForwardDown(bool tap){
        var strokes=new[]{new Stroke{kind=1,scan=0x50,flags=9},new Stroke{kind=1,scan=0x50,flags=11}};
        uint count=tap?2u:1u;
        uint written=SendInput(count,strokes,40);
        if(tap && written==1)SendInput(1,new[]{strokes[1]},40);
        return written==count;
    }
    // Only called by an explicit editor hotkey. Never synthesize Enter, a mouse click or a window switch.
    internal static bool EditKeys(bool all,bool copy){
        if(!ModifiersUp())return false;
        var strokes=new List<Stroke>();
        Action<ushort,bool> add=(k,down)=>strokes.Add(new Stroke{kind=1,key=k,flags=down?0u:2u});
        add(17,true);if(all){add(65,true);add(65,false);}
        ushort code=copy?(ushort)67:(ushort)86;add(code,true);add(code,false);add(17,false);
        return SendInput((uint)strokes.Count,strokes.ToArray(),40)==strokes.Count;
    }
}
internal sealed class Focus {
    public IntPtr Window,Handle; public uint ProcessId;
    public string ClassName,App; public bool HasCaret;
    public static Focus Get(){
        var w=Native.GetForegroundWindow();if(w==IntPtr.Zero)return null;
        uint proc;uint thread=Native.GetWindowThreadProcessId(w,out proc);
        var info=new Native.GUI();info.Size=Marshal.SizeOf(info);
        if(thread==0||!Native.GetGUIThreadInfo(thread,ref info)||info.Focus==IntPtr.Zero||(info.Flags&30)!=0)return null;
        uint focusProc;Native.GetWindowThreadProcessId(info.Focus,out focusProc);
        string name="";try{using(var p=Process.GetProcessById((int)proc))name=p.ProcessName.ToLowerInvariant();}catch{return null;}
        if(name.Length==0||Regex.IsMatch(name,@"^(sldworks|acad|cmd|pwsh|powershell|powershell_ise|conhost|openconsole|windowsterminal|wezterm-gui|putty|mintty|mstsc|vmware-vmx|1password|keepass.*|bitwarden|credentialuibroker|logonui|explorer|taskmgr|regedit|devenv|ssms|excel|code|rider64|idea64|pycharm64)$") || proc==Process.GetCurrentProcess().Id)return null;
        string cls=Native.Class(info.Focus);
        if(Regex.IsMatch(cls,@"Console|Terminal|Password|Credential|PuTTY",RegexOptions.IgnoreCase))return null;
        return new Focus{Window=w,Handle=info.Focus,ClassName=cls,ProcessId=proc,App=name,HasCaret=info.Caret!=IntPtr.Zero};
    }
    public bool Still(){
        if(Native.GetForegroundWindow()!=Window)return false;
        uint p;uint thread=Native.GetWindowThreadProcessId(Window,out p);
        var info=new Native.GUI();info.Size=Marshal.SizeOf(info);
        return p==ProcessId && thread!=0 && Native.GetGUIThreadInfo(thread,ref info) && info.Focus==Handle && (info.Flags&30)==0 && Native.IsWindowEnabled(Handle);
    }
    public bool IsEdit {get{return Regex.IsMatch(ClassName,@"^(?:Edit|RichEdit(?:20[AW]|50W|D2DPT|D2D|[0-9]+[AW]?)?|WindowsForms\d+\.(?:EDIT|RichEdit\w*)\..+)$",RegexOptions.IgnoreCase);}}
    public bool IsChat {get{return Regex.IsMatch(App,@"^(wechat|weixin|qq|tim|ding[dt]alk|feishu|discord|telegram|wxwork|lark)$");}}
}
internal class Draft {
    public string Full,Text,Id,Mode;public int Start,End;public bool Selected,Document;
    public bool Same(Draft other){return other!=null && Mode==other.Mode && other.Id==Id && Full==other.Full && Text==other.Text && Selected==other.Selected && Start==other.Start && End==other.End;}
    public static string Normalize(string value){return (value??"").Replace("\r\n","\n").Replace('\r','\n');}
    public static bool HasHan(string t){return Regex.IsMatch(t,@"[\u3400-\u9fff\uf900-\ufaff]");}
    public static bool Safe(string text,string result){
        if(String.IsNullOrWhiteSpace(result)||!Regex.IsMatch(result,"[a-zA-Z]")||HasHan(result)||result.Contains("\u2581")||result.Contains("QZX")||result.Contains("<unk>")||Regex.IsMatch(result,@"[\x00-\x08\x0b\x0c\x0e-\x1f]"))return false;
        if(Normalize(text).Count(c=>c=='\n')!=Normalize(result).Count(c=>c=='\n'))return false;
        if(result.Length>Math.Max(180,text.Length*10) || result.Length<text.Length/5)return false;
        foreach(Match m in Regex.Matches(text,@"(?:https?://|www\.)[a-zA-Z0-9_~:/?#\[\]@!$&'()*+,;=%.\-]*[a-zA-Z0-9_~/#=&%\-]|[\w.+\-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}|[A-Za-z]:\\[a-zA-Z0-9_.\\\-]+|[0-9]+(?:[.:][0-9]+)*|[\uD800-\uDBFF][\uDC00-\uDFFF]")){
            if(!result.Contains(m.Value))return false;
        }
        return true;
    }
}
internal static class Editor {
    const int EM_GETSEL=0x00B0,EM_SETSEL=0x00B1,EM_REPLACESEL=0x00C2;
    static long Call(IntPtr h,int code,int a,int b){
        IntPtr r;if(Native.Timeout(h,code,(IntPtr)a,(IntPtr)b,2,450,out r)==IntPtr.Zero)throw new Exception("输入框未响应，请重新尝试。");return r.ToInt64();
    }
    internal static Draft NativeRead(IntPtr h){
        if((Native.GetWindowLong(h,-16)&(0x20|0x800))!=0 || !Native.IsWindowEnabled(h) || Call(h,0x00D2,0,0)!=0)return null;
        int size=(int)Call(h,14,0,0);if(size<1)return null;
        if(size>60000)throw new Exception("文档较长，请在独立的输入框中使用中译英。");
        var b=new StringBuilder(size+2);IntPtr result;
        if(Native.TimeoutText(h,13,(IntPtr)b.Capacity,b,2,500,out result)==IntPtr.Zero)return null;
        string raw=b.ToString();bool rich=Native.Class(h).IndexOf("RichEdit",StringComparison.OrdinalIgnoreCase)>=0;
        if(rich)raw=raw.Replace("\r\n","\r");
        long sel=Call(h,EM_GETSEL,0,0);
        int start=(int)(sel&65535),end=(int)((sel>>16)&65535);
        if(end>raw.Length || start>end)return null;
        return new Draft{Mode="native",Id=h.ToString(),Full=raw,Start=start,End=end,Selected=end>start,Text=end>start?raw.Substring(start,end-start):raw,Document=rich};
    }
    internal static bool NativeApply(IntPtr h,Draft d,string translated,Func<bool> focused){
        if(!focused()||!d.Same(NativeRead(h))||!focused())return false;
        string replace=Draft.Normalize(translated).Replace("\n",d.Document?"\r":"\r\n");
        int s=d.Selected?d.Start:0;int e=d.Selected?d.End:d.Full.Length;
        int limit=(int)Call(h,0x00D5,0,0);
        if(limit>0 && d.Full.Length-(e-s)+replace.Length>limit)return false;
        if(!d.Selected)Call(h,EM_SETSEL,s,e);
        var check=NativeRead(h);
        if(!focused()||check==null||check.Full!=d.Full||check.Start!=s||check.End!=e)return false;
        IntPtr r;
        if(Native.TimeoutString(h,EM_REPLACESEL,(IntPtr)1,replace,2,600,out r)==IntPtr.Zero)return false;
        var after=NativeRead(h);
        return after!=null && Draft.Normalize(after.Full)==Draft.Normalize(d.Full.Substring(0,s)+replace+d.Full.Substring(e));
    }
    static string Identity(AutomationElement el){return String.Join("/",el.GetRuntimeId().Select(x=>x.ToString()).ToArray());}
    internal static Draft UiaRead(Focus focus){
        var el=AutomationElement.FocusedElement;
        if(el==null || !focus.Still())return null;
        var cur=el.Current;
        if(cur.IsPassword || !cur.IsEnabled || !cur.HasKeyboardFocus)return null;
        var type=cur.ControlType;
        var id=Identity(el);
        object val,obj;
        bool canValue=el.TryGetCurrentPattern(ValuePattern.Pattern,out val);
        var vp=val as ValuePattern;
        if(canValue && vp!=null && vp.Current.IsReadOnly)return null;
        bool valid=type==ControlType.Edit||type==ControlType.ComboBox;
        bool doc=type==ControlType.Document;
        bool canText=el.TryGetCurrentPattern(TextPattern.Pattern,out obj);
        var tp=obj as TextPattern;
        string selection="",full=null;
        int start=0,end=0;
        if(canText && tp!=null){
            var range=tp.DocumentRange;
            object ro=range.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
            bool editable=ro is bool && !(bool)ro;
            if(ro is bool && (bool)ro && !valid)return null;
            if(!valid && editable && (doc||type==ControlType.Custom||type==ControlType.Pane))valid=true;
            if(valid){
                var sels=tp.GetSelection();
                if(sels.Length>1)return null;
                if(sels.Length==1){
                    var sel=sels[0];selection=sel.GetText(10001)??"";
                    if(selection.Length>0){
                        var prefix=range.Clone();prefix.MoveEndpointByRange(System.Windows.Automation.Text.TextPatternRangeEndpoint.End,sel,System.Windows.Automation.Text.TextPatternRangeEndpoint.Start);
                        start=prefix.GetText(30001).Length;end=start+selection.Length;
                    }
                }
                full=range.GetText(60001);
            }
        }
        if(!valid && canValue && (doc||type==ControlType.Custom))valid=true;
        if(!valid && !focus.IsChat)return null;
        if(String.IsNullOrEmpty(full) && canValue && vp!=null)full=vp.Current.Value;
        if(String.IsNullOrWhiteSpace(full)&&String.IsNullOrWhiteSpace(selection)){
            if((focus.IsChat && (focus.HasCaret||valid)) || (valid && !canText && !canValue))
                return new Draft{Id=id,Mode="compat",Text="",Full="",Document=doc};
            return null;
        }
        if(full==null)full=selection;
        if(full.Length>60000)return null;
        if(doc && selection.Length==0 && full.Length>2000)throw new Exception("当前文档较长，请先选中要翻译的段落。");
        return new Draft{Mode="uia",Document=doc,Id=id,Start=start,End=end,Selected=selection.Length>0,Full=full,Text=selection.Length>0?selection:full.TrimEnd('\r','\n','\u200b')};
    }
    internal static async Task<Draft> Read(Focus f){
        if(f==null||!f.Still())return null;
        if(f.IsEdit)return NativeRead(f.Handle);
        var t=Task.Run(()=>UiaRead(f));
        if(await Task.WhenAny(t,Task.Delay(1600))!=t)return null;
        try{return await t;}catch(ElementNotAvailableException){return null;}catch(InvalidOperationException){return null;}
    }
}

}
