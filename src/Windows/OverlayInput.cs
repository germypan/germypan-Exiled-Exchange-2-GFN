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
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string? name);
    readonly Proc callback;
    IntPtr handle;
    internal bool Installed => handle!=IntPtr.Zero;
    OverlayInput(int type,Proc callback)
    {
        this.callback=callback;
        handle=Install(type,callback,GetModuleHandle(null),0);
    }
    public void Dispose()
    {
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

    internal static OverlayInput Outside(TradeWindow panel) =>
        Outside(panel,panel.InsideOverlay,panel.Hide);

    internal static OverlayInput Outside(Form panel, Func<Point,bool> inside, Action dismiss)
    {
        return new OverlayInput(14,(code,message,data)=>{
            if(code==0 && message.ToInt32() is 0x201 or 0x204 or 0x207 or 0x20B &&
                panel.IsHandleCreated && panel.Visible && panel.Enabled &&
                !inside(new Point(Marshal.ReadInt32(data),Marshal.ReadInt32(data,4))))
                panel.BeginInvoke(new Action(()=>{
                    if(!panel.IsDisposed && panel.Visible && panel.Enabled) dismiss();
                }));
            return CallNextHookEx(IntPtr.Zero,code,message,data);
        });
    }
}
