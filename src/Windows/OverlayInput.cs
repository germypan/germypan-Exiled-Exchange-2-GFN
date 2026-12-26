using System.Runtime.InteropServices;

namespace Gfn;

// Installed on the WinForms thread only while the corresponding UI is active.
// Never block in a callback: queue the action and return to Windows immediately.
internal sealed class OverlayInput : IDisposable
{
    delegate IntPtr Proc(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll", EntryPoint="SetWindowsHookExW", SetLastError=true)]
    static extern IntPtr Install(int type, Proc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr handle);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr handle,int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    internal static void FocusPanel(Form panel,IntPtr game)
    {
        if(game==IntPtr.Zero || !panel.Visible || panel.IsDisposed || GameInput.Active!=game) return;
        panel.Activate();
        if(GameInput.Active==game) SetForegroundWindow(panel.Handle);
    }
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint flags);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out RECT rect);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr window,ref Point point);
    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left,Top,Right,Bottom; }
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string? name);
    readonly Proc callback;
    IntPtr handle;
    internal bool Installed => handle!=IntPtr.Zero;
    OverlayInput(int type,Proc callback)
    {
        this.callback=callback;
        handle=Install(type,callback,GetModuleHandle(null),0);
    }
    readonly ClickGuard clicks=new();
    System.Windows.Forms.Timer? drain;
    public void Dispose()
    {
        if(handle==IntPtr.Zero || drain!=null) return;
        if(!clicks.Pending) { Unhook(); return; }
        // The panel has already gone away. Keep the delegate rooted just long
        // enough to eat the matching release, never a new click.
        drain=new System.Windows.Forms.Timer { Interval=3000 };
        drain.Tick+=(_,_)=>Unhook();
        drain.Start();
    }
    void Unhook()
    {
        drain?.Dispose();
        drain=null;
        if(handle!=IntPtr.Zero) UnhookWindowsHookEx(handle);
        handle=IntPtr.Zero;
        GC.KeepAlive(callback);
    }

    internal sealed class Chord
    {
        bool held;
        internal bool Take(bool up,bool chord,out bool fire)
        {
            fire=false;
            if(up) {var consumed=held; held=false; return consumed;}
            if(held) return true;
            if(!chord) return false;
            held=fire=true;
            return true;
        }
    }

    internal static OverlayInput Native(Form owner,IntPtr game,Keys items,Keys currency,Action<ScanTarget> trigger)
    {
        var d=new Chord();
        var s=new Chord();
        return new OverlayInput(13,(code,message,data)=>{
            if(code==0 && GameInput.Active==game && (Marshal.ReadInt32(data,8)&0x10)==0)
            {
                var key=(Keys)Marshal.ReadInt32(data);
                if(key is Keys.D or Keys.S && (key==items || key==currency))
                {
                    bool up=(Marshal.ReadInt32(data,8)&0x80)!=0;
                    var state=key==Keys.D ? d:s;
                    if(state.Take(up,GameInput.NativeModifiers(),out var fire))
                    {
                        if(fire && owner.IsHandleCreated && !owner.IsDisposed)
                            owner.BeginInvoke(new Action(()=>{
                                if(GameInput.Active==game) trigger(key==items?ScanTarget.Items:ScanTarget.Currency);
                            }));
                        return (IntPtr)1;
                    }
                }
            }
            return CallNextHookEx(IntPtr.Zero,code,message,data);
        });
    }

    static bool OverClient(IntPtr game,Point point)
    {
        if(game==IntPtr.Zero || GetAncestor(WindowFromPoint(point),2)!=game) return false;
        return ScreenToClient(game,ref point) && GetClientRect(game,out var r) &&
            point.X>=r.Left && point.Y>=r.Top && point.X<r.Right && point.Y<r.Bottom;
    }

    internal sealed class ClickGuard
    {
        readonly HashSet<int> held=new();
        internal bool Pending=>held.Count!=0;
        internal bool Release(int button)=>held.Remove(button);
        internal bool Press(int button,bool protect)
        {
            if(protect) held.Add(button);
            else held.Remove(button);
            return protect;
        }
    }

    internal static int Button(int message,int extra) => message switch {
        0x201 or 0x202=>1, 0x204 or 0x205=>2, 0x207 or 0x208=>3,
        0x20B or 0x20C=>3+((extra>>16)&3), _=>0
    };

    internal static OverlayInput Outside(TradeWindow panel,IntPtr game) =>
        Outside(panel,panel.InsideOverlay,panel.Hide,game);

    internal static OverlayInput Outside(Form panel, Func<Point,bool> inside, Action dismiss,IntPtr game)
    {
        if(game==IntPtr.Zero)
        {
            var active=GameInput.Active;
            if(GameInput.Identify(active) is GameClient.Local or GameClient.Cloud)
                game=active;
        }
        OverlayInput? hook=null;
        hook=new OverlayInput(14,(code,message,data)=>{
            IntPtr Next()=>CallNextHookEx(IntPtr.Zero,code,message,data);
            if(code!=0 || hook==null) return Next();
            int msg=message.ToInt32();
            int button=Button(msg,msg is 0x20B or 0x20C ? Marshal.ReadInt32(data,8) : 0);
            if(button==0) return Next();
            if(msg is 0x202 or 0x205 or 0x208 or 0x20C)
            {
                if(!hook.clicks.Release(button)) return Next();
                if(hook.drain!=null && !hook.clicks.Pending) hook.Unhook();
                return (IntPtr)1;
            }
            if(hook.drain!=null || !panel.IsHandleCreated || !panel.Visible || !panel.Enabled)
            {
                hook.clicks.Press(button,false);
                return Next();
            }
            var point=new Point(Marshal.ReadInt32(data),Marshal.ReadInt32(data,4));
            bool within=inside(point);
            if(!within)
                panel.BeginInvoke(new Action(()=>{
                    if(!panel.IsDisposed && panel.Visible && panel.Enabled) dismiss();
                }));
            // Controls, menus, the taskbar and other applications keep their clicks.
            bool onPanel=within && GetAncestor(WindowFromPoint(point),2)==panel.Handle;
            bool passive=onPanel && panel is PriceLayer or PriceToast;
            if(onPanel && panel is TradeWindow && game!=IntPtr.Zero && GameInput.Active==game)
            {
                // A stream may regain focus after the panel opens. The first
                // press then belongs to activation, never to the stream.
                panel.BeginInvoke(new Action(()=>FocusPanel(panel,game)));
                passive=true;
            }
            return hook.clicks.Press(button,passive || OverClient(game,point)) ? (IntPtr)1 : Next();
        });
        return hook;
    }
}
