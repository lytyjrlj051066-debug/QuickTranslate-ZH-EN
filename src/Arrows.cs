using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace QuickZh {
// The state machine has no OS dependencies. Its input is limited to the three arrows.
internal sealed class ArrowSequence {
    internal const int Left=0x25,Right=0x27,Down=0x28,WindowMs=250;
    internal const string Capture="↓ + ←",English="↓ + →";
    internal enum Result { Pass, Suppress, TapDown, HoldDown, Screenshot, ToEnglish }
    enum Phase { Idle, Waiting, Passed, Used }
    Phase phase;
    int blockedSides;
    uint start;
    internal bool Waiting {get{return phase==Phase.Waiting;}}
    internal bool Idle {get{return phase==Phase.Idle && blockedSides==0;}}
    internal uint Age(uint now){return unchecked(now-start);}
    internal Result Expire(uint now,bool same){
        if(!Waiting || Age(now)<WindowMs)return Result.Pass;
        phase=same?Phase.Passed:Phase.Used;
        return same?Result.HoldDown:Result.Suppress;
    }
    internal Result Input(int key,bool up,uint now,bool eligible){
        if(key==Down){
            if(up){
                var old=phase;phase=Phase.Idle;
                if(old==Phase.Waiting && eligible)return Result.TapDown;
                return old==Phase.Waiting || old==Phase.Used?Result.Suppress:Result.Pass;
            }
            if(phase==Phase.Idle){
                if(!eligible || blockedSides!=0){phase=Phase.Passed;return Result.Pass;}
                start=now;phase=Phase.Waiting;
            }
            if(Waiting && Age(now)>=WindowMs)phase=eligible?Phase.Passed:Phase.Used;
            return phase==Phase.Passed?Result.Pass:Result.Suppress;
        }
        if(key!=Left && key!=Right)return Result.Pass;
        int flag=key==Left?1:2;
        if((blockedSides&flag)!=0){
            if(up)blockedSides&=~flag;
            return Result.Suppress;
        }
        if(up)return Result.Pass;
        if(phase==Phase.Used && eligible){blockedSides|=flag;return Result.Suppress;}
        if(!Waiting)return Result.Pass;
        if(!eligible){phase=Phase.Used;return Result.Pass;}
        if(Age(now)>=WindowMs)return Result.Pass;
        phase=Phase.Used;blockedSides|=flag;
        return key==Left?Result.Screenshot:Result.ToEnglish;
    }
}

// Keep hook work away from both the WinForms UI and the translation engine.
internal sealed class ArrowListener : IDisposable {
    delegate IntPtr HookProc(int code,IntPtr msg,IntPtr data);
    [DllImport("user32.dll",SetLastError=true,EntryPoint="SetWindowsHookExW")]
    static extern IntPtr SetHook(int type,HookProc fn,IntPtr module,uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr msg,IntPtr data);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",EntryPoint="PostThreadMessageW")] static extern bool PostThreadMessage(uint thread,uint msg,IntPtr param,IntPtr data);
    readonly ArrowSequence state=new ArrowSequence();
    readonly HookProc callback;
    readonly Thread thread;
    readonly Action<int,IntPtr,IntPtr> notify;
    readonly ManualResetEventSlim ready=new ManualResetEventSlim(false);
    IntPtr hook,window,field;
    internal volatile IntPtr SettingsWindow;
    uint threadId;
    volatile bool stopping,installed;
    System.Windows.Forms.Timer timer;
    internal bool Active {get{return installed && !stopping && thread.IsAlive;}}
    internal ArrowListener(Action<int,IntPtr,IntPtr> fire){
        notify=fire;callback=Key;
        thread=new Thread(Run){IsBackground=true,Name="QuickZh.Arrows"};
        thread.SetApartmentState(ApartmentState.STA);
    }
    internal bool Start(){
        thread.Start();
        return ready.Wait(2000) && Active;
    }
    void Run(){
        try{
            threadId=GetCurrentThreadId();
            using(timer=new System.Windows.Forms.Timer()){
                timer.Interval=ArrowSequence.WindowMs;
                timer.Tick+=(s,e)=>Timeout();
                // Initialising this thread's queue before signalling ready prevents a quit race.
                using(var owner=new Control()){
                    var created=owner.Handle;
                    if(stopping)return;
                    hook=SetHook(13,callback,GetModuleHandle(null),0);
                    installed=hook!=IntPtr.Zero;
                    ready.Set();
                    if(installed && !stopping)Application.Run();
                }
            }
        }catch{}finally{
            installed=false;
            if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);
            hook=IntPtr.Zero;
            ready.Set();GC.KeepAlive(callback);
        }
    }
    public void Dispose(){
        stopping=true;
        if(thread.IsAlive){
            PostThreadMessage(threadId,0x0012,IntPtr.Zero,IntPtr.Zero); // WM_QUIT
            thread.Join(1500);
        }
        if(!thread.IsAlive)ready.Dispose();
    }
    internal static IntPtr Focused(IntPtr top){
        uint pid;uint id=Native.GetWindowThreadProcessId(top,out pid);
        var gui=new Native.GUI();gui.Size=Marshal.SizeOf(gui);
        return id!=0 && Native.GetGUIThreadInfo(id,ref gui)?gui.Focus:IntPtr.Zero;
    }
    bool SameTarget(){
        return !stopping && window!=IntPtr.Zero && window!=SettingsWindow &&
            Native.GetForegroundWindow()==window && Focused(window)==field && Native.ModifiersUp();
    }
    void Forward(bool tap){
        Native.ForwardDown(tap);
    }
    void Timeout(){
        if(!state.Waiting || stopping){timer.Stop();return;}
        uint now=unchecked((uint)Environment.TickCount);
        if(state.Age(now)<ArrowSequence.WindowMs){
            timer.Interval=(int)(ArrowSequence.WindowMs-state.Age(now));return;
        }
        timer.Stop();
        if(state.Expire(now,SameTarget())==ArrowSequence.Result.HoldDown)Forward(false);
    }
    static bool IsPhysical(int flags){return (flags&0x13)==1;}
    IntPtr Key(int code,IntPtr msg,IntPtr data){
        try{
            if(code==0 && !stopping){
                int key=Marshal.ReadInt32(data);
                if(key==ArrowSequence.Down || key==ArrowSequence.Left || key==ArrowSequence.Right){
                    int flags=Marshal.ReadInt32(data,8);
                    // Extended physical arrows only. Ignore keypad navigation and emulated events.
                    if(IsPhysical(flags) && Consume(key,(flags&0x80)!=0,unchecked((uint)Marshal.ReadInt32(data,12))))return (IntPtr)1;
                }
            }
        }catch{} // If Windows refuses an operation, pass through instead of blocking input.
        return CallNextHookEx(IntPtr.Zero,code,msg,data);
    }
    bool Consume(int key,bool up,uint now){
        if(state.Idle){
            if(up || key!=ArrowSequence.Down)return false;
            if(Native.GetAsyncKeyState(ArrowSequence.Left)<0 || Native.GetAsyncKeyState(ArrowSequence.Right)<0 ||
               Native.GetAsyncKeyState(ArrowSequence.Down)<0 || !Native.ModifiersUp())return false;
            window=Native.GetForegroundWindow();
            if(window==IntPtr.Zero || window==SettingsWindow)return false;
            field=Focused(window);
        }
        bool eligible=SameTarget();
        bool pending=state.Waiting;
        if(pending && key!=ArrowSequence.Down && state.Age(now)>=ArrowSequence.WindowMs){
            if(state.Expire(now,eligible)==ArrowSequence.Result.HoldDown)Forward(false);
        }
        var result=state.Input(key,up,now,eligible);
        if(state.Waiting && !pending){timer.Interval=ArrowSequence.WindowMs;timer.Start();}
        else if(!state.Waiting && pending)timer.Stop();
        switch(result){
            case ArrowSequence.Result.Pass:return false;
            case ArrowSequence.Result.TapDown:if(SameTarget())Forward(true);break;
            case ArrowSequence.Result.Screenshot:notify(1,window,field);break;
            case ArrowSequence.Result.ToEnglish:notify(2,window,field);break;
        }
        return true;
    }
}
}
