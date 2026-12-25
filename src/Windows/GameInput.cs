using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Gfn;
internal enum GameClient { None, Local, Cloud, Browser, Other }

internal static class GameInput
{
    internal const int ItemShortcut = 855, CurrencyShortcut = 856;
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,System.Text.StringBuilder text,int max);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle, out uint pid);
    [DllImport("user32.dll")] internal static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] internal static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll", EntryPoint="MapVirtualKeyW")] static extern uint MapVirtualKey(uint key, uint type);
    [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] input, int size);

    [StructLayout(LayoutKind.Sequential)]
    struct Input
    {
        public uint Type;
        public Keyboard Key;
        // The native INPUT union is the size of MOUSEINPUT, not KEYBDINPUT, on x64.
    }
    [StructLayout(LayoutKind.Explicit, Size = 32)]
    struct Keyboard
    {
        [FieldOffset(0)] public ushort Vk;
        [FieldOffset(2)] public ushort Scan;
        [FieldOffset(4)] public uint Flags;
        [FieldOffset(16)] public IntPtr Extra;
    }

    internal static IntPtr Active => GetForegroundWindow();
    internal static uint Owner(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return 0;
        GetWindowThreadProcessId(hwnd, out var process);
        return process;
    }
    internal static GameClient Identify(IntPtr hwnd, bool browser=false)
    {
        try
        {
            var id = Owner(hwnd);
            if (id == 0) return GameClient.None;
            using var proc = Process.GetProcessById((int)id);
            var client = ProcessClient(proc.ProcessName,browser);
            if (!browser && ProcessClient(proc.ProcessName,true)==GameClient.Browser) return GameClient.None;
            if (client!=GameClient.None) return client;
            // A stream may be hosted by a different executable. Title matching
            // never enables the local clipboard route.
            var title = new System.Text.StringBuilder(512);
            GetWindowText(hwnd,title,title.Capacity);
            return title.ToString().Contains("GeForce NOW",StringComparison.OrdinalIgnoreCase) ? GameClient.Cloud : GameClient.None;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { return GameClient.None; }
    }

    internal static GameClient ProcessClient(string process,bool browser) =>
        process.ToLowerInvariant() switch
            {
                "pathofexile" or "pathofexile_x64" or "pathofexilesteam" or "pathofexile_x64steam"
                or "pathofexile2" or "pathofexile2steam" or "pathofexile2_x64" or "pathofexile2_x64steam" => GameClient.Local,
                "geforcenow" or "geforcenowstreamer" or "nvstreamingclient" or "geforcenowclient" => GameClient.Cloud,
                "chrome" or "msedge" or "firefox" or "brave" or "opera" or "vivaldi" or "chromium" =>
                    browser ? GameClient.Browser : GameClient.None,
                _ => GameClient.None
            };

    const uint ModAlt = 0x0001, ModControl = 0x0002, ModNoRepeat = 0x4000;
    internal static Keys Binding(Preferences p, ScanTarget target, bool local)
    {
        bool currency = target==ScanTarget.Currency;
        if (local)
        {
            int n = currency ? p.LocalCurrencyKey : p.LocalItemKey;
            return n==0 ? (currency ? Keys.S : Keys.D) : Keys.F1+n-1;
        }
        return (Keys)(currency ? p.CurrencyKey[0] : p.Key[0]);
    }

    internal static bool FunctionKey(Keys key) => key is >= Keys.F1 and <= Keys.F12;
    internal static bool Register(IntPtr hwnd, int id, Keys key, bool local) =>
        RegisterHotKey(hwnd,id,local && FunctionKey(key) ? ModNoRepeat : ModControl | ModAlt | ModNoRepeat,(uint)key);
    internal static void Release(IntPtr hwnd, int id) => UnregisterHotKey(hwnd, id);
    internal static ScanTarget Target(int id, int vk, Preferences p, bool items, bool currency, bool local=false) =>
        id == ItemShortcut && items && vk == (int)Binding(p,ScanTarget.Items,local) ? ScanTarget.Items :
        id == CurrencyShortcut && currency && vk == (int)Binding(p,ScanTarget.Currency,local) ? ScanTarget.Currency : ScanTarget.Any;
    static bool Down(Keys key) => GetAsyncKeyState((int)key) < 0;
    // Check only the configured chord while the recognised cloud client is active.
    internal static bool NativeModifiers() => Down(Keys.ControlKey) && Down(Keys.Menu) &&
        !Down(Keys.ShiftKey) && !Down(Keys.LWin) && !Down(Keys.RWin);
    internal static bool InspectPressed() => Down(Keys.Menu) || Down(Keys.ControlKey);
    internal static bool UnitPressed() => Down(Keys.F6) && !Down(Keys.ControlKey) && !Down(Keys.Menu)
        && !Down(Keys.ShiftKey) && !Down(Keys.LWin) && !Down(Keys.RWin);
    internal static bool CloudChord(char key) => Down(Keys.ControlKey) && Down(Keys.Menu) &&
        Down((Keys)key) && !Down(Keys.ShiftKey) && !Down(Keys.LWin) && !Down(Keys.RWin);
    internal static bool FunctionPressed(Keys key) => Down(key) && !Down(Keys.ControlKey) && !Down(Keys.Menu) &&
        !Down(Keys.ShiftKey) && !Down(Keys.LWin) && !Down(Keys.RWin);
    internal static bool Pressed(Keys key) => FunctionKey(key) ? FunctionPressed(key) : CloudChord((char)key);
    internal static (Keys Key,bool Up)[] CopySequence(Keys trigger)
    {
        if (!FunctionKey(trigger) && trigger is not (Keys.D or Keys.S)) return [];
        List<(Keys Key,bool Up)> events = [(trigger,true)];
        if (!FunctionKey(trigger))
        {
            events.Add((Keys.Menu,true));
            events.Add((Keys.ControlKey,true));
        }
        events.AddRange([(Keys.ControlKey,false),(Keys.C,false),(Keys.C,true),(Keys.ControlKey,true)]);
        return events.ToArray();
    }
    static Input Key(Keys key, bool up) => new() { Type = 1, Key = new Keyboard { Vk = (ushort)key, Scan = (ushort)MapVirtualKey((uint)key,0), Flags = up ? 2u : 0u } };

    // One manually requested copy, never on a timer, a remote session or a clipboard event.
    internal static bool CopyOnce(IntPtr window, Keys key)
    {
        if (Active!=window || Identify(window)!=GameClient.Local || Down(Keys.ShiftKey) ||
            Down(Keys.LWin) || Down(Keys.RWin) || Down(Keys.C) ||
            (FunctionKey(key) && (Down(Keys.ControlKey) || Down(Keys.Menu)))) return false;
        // Submit releases and the single copy together so no movement key is pressed by us.
        var keys = CopySequence(key).Select(e=>Key(e.Key,e.Up)).ToArray();
        if (keys.Length==0 || Active!=window) return false;
        int size = Marshal.SizeOf<Input>();
        if (size != 40) return false;
        // Keep Ctrl pressed briefly after C up, as in EE2. Always release injected modifiers.
        var count = (uint)keys.Length-1;
        var sent = SendInput(count,keys,size);
        if (sent <= count-3) return false;
        bool released;
        try
        {
            if (sent==count) Thread.Sleep(10);
        }
        finally
        {
            Input[] release = sent==count-1 ? [Key(Keys.C,true),keys[^1]] : [keys[^1]];
            released = SendInput((uint)release.Length,release,size)==release.Length;
        }
        return sent==count && released;
    }
}
