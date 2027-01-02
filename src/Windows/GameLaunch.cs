using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Gfn;

internal static class GameLaunch
{
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name="OrbScope.GameLaunch";
    const string Signal=@"Local\OrbScope.OpenWaiting";
    static string Command=>$"\"{Application.ExecutablePath}\" --wait-game";
    internal static bool Enabled
    {
        get
        {
            try { using var key=Registry.CurrentUser.OpenSubKey(Key);
                return string.Equals(key?.GetValue(Name) as string,Command,StringComparison.OrdinalIgnoreCase); }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return false; }
        }
    }

    internal static bool Configure(bool enabled)
    {
        if(enabled==Enabled) return true;
        try
        {
            using var key=Registry.CurrentUser.CreateSubKey(Key);
            if(enabled) key.SetValue(Name,Command);
            else key.DeleteValue(Name,false);
            return Enabled==enabled;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return false; }
    }

    internal static bool Matches(GameClient client,string title)
    {
        if(client==GameClient.Local) return true;
        return client==GameClient.Cloud && Regex.IsMatch(title,
            @"\b(?:Path\s+of\s+Exile(?:\s*2)?|PoE2?)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }

    delegate bool Visit(IntPtr hwnd,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit callback,IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int max);
    internal static bool Playing()
    {
        bool found=false;
        var title=new StringBuilder(512);
        EnumWindows((hwnd,_)=>{
            if(!IsWindowVisible(hwnd) || GetWindowText(hwnd,title,title.Capacity)==0) return true;
            string value=title.ToString();
            if(!Matches(GameClient.Cloud,value)) return true;
            try
            {
                using var process=System.Diagnostics.Process.GetProcessById((int)GameInput.Owner(hwnd));
                found=Matches(GameInput.ProcessClient(process.ProcessName,true),value);
            }
            catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) {}
            return !found;
        },IntPtr.Zero);
        return found;
    }

    internal static bool Wake()
    {
        if(!EventWaitHandle.TryOpenExisting(Signal,out var signal)) return false;
        using(signal) return signal.Set();
    }

    internal static bool Wait(bool next,bool resume,out bool detected,out bool restart)
    {
        detected=false;
        restart=false;
        if(!resume && !Enabled) return false;
        using var signal=new EventWaitHandle(false,EventResetMode.AutoReset,Signal);
        using var context=new ApplicationContext();
        using var menu=new ContextMenuStrip();
        using var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        using var tray=new NotifyIcon {Icon=icon??SystemIcons.Application,Text="OrbScope · Waiting for Path of Exile",
            ContextMenuStrip=menu,Visible=true};
        bool open=false, gameStarted=false;
        void Open() { open=true; context.ExitThread(); }
        menu.Items.Add("Open OrbScope",null,(_,_)=>Open());
        menu.Items.Add("Exit until next sign-in",null,(_,_)=>context.ExitThread());
        tray.DoubleClick+=(_,_)=>Open();
        using var timer=new System.Windows.Forms.Timer {Interval=1000};
        using var cancel=new CancellationTokenSource();
        Task<GitHubUpdate.Pending?>? check=null;
        long due=Environment.TickCount64+5000;
        bool updated=false;
        bool skip=next && Playing();
        timer.Tick+=(_,_)=>{
            if(signal.WaitOne(0)) { Open(); return; }
            if(Playing())
            {
                if(!skip) { gameStarted=true; Open(); }
                return;
            }
            skip=false;
            if(check is {IsCompleted:true})
            {
                var pending=check.Result;
                check=null;
                if(pending==null) return;
                try
                {
                    if(!BridgeWindow.TrayUpdatesEnabled) return;
                    GitHubUpdate.Apply(Application.ExecutablePath,pending);
                    updated=true;
                    context.ExitThread();
                }
                catch(Exception) { tray.Text="OrbScope · Update failed, retrying later"; }
                finally { if(!updated) GitHubUpdate.Discard(pending.FileName); }
                return;
            }
            if(check!=null || Environment.TickCount64<due) return;
            due=Environment.TickCount64+15*60*1000;
            if(!BridgeWindow.TrayUpdatesEnabled) return;
            var token=cancel.Token;
            check=Task.Run(async ()=>{
                try { return await GitHubUpdate.Prepare(Application.ExecutablePath,
                    typeof(Program).Assembly.GetName().Version!,token,true); }
                catch(Exception) { return null; } // Offline or rejected package. Retry at the next interval.
            });
        };
        timer.Start();
        Application.Run(context);
        cancel.Cancel();
        if(check!=null)
            _=check.ContinueWith(t=>{if(t.IsCompletedSuccessfully && t.Result is {} staged)
                GitHubUpdate.Discard(staged.FileName);},TaskScheduler.Default);
        restart=updated;
        detected=gameStarted;
        return open;
    }
}
