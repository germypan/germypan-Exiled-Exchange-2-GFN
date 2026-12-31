using SkiaSharp;

namespace Gfn;

internal sealed partial class BridgeWindow
{
    FloatingBar? bar;
    Rectangle BarBounds => bar is {Visible:true} ? bar.Bounds : Rectangle.Empty;
    int captures;
    string? ocrState;
    Color ocrColor;
    long stateUntil;
    long nextSessionCheck;
    bool gameSessionOpen;

    internal bool BarSessionActive(long now, Func<bool> detect)
    {
        // Check all game windows, even when the foreground window is unchanged.
        if(now>=nextSessionCheck)
        {
            gameSessionOpen=detect();
            nextSessionCheck=now+500;
        }
        return gameSessionOpen;
    }

    void SetOcrState(string? text, Color color, bool pending=false)
    {
        ocrState = text;
        ocrColor = color;
        stateUntil = pending ? long.MaxValue : Environment.TickCount64 + preferences.Seconds * 1000L;
        UpdateBar();
    }

    void UpdateBar()
    {
        if (closing || selfTest || !IsHandleCreated) return;
        if (!preferences.FloatingBar || captures>0 || Screen.PrimaryScreen is not { } primary ||
            !BarSessionActive(Environment.TickCount64,GameLaunch.Playing))
        {
            bar?.Hide();
            return;
        }
        if (bar == null || bar.IsDisposed) bar = new FloatingBar(OpenFromBar, SaveBarPosition, async ()=>{ if (Enabled && !closing) await ScanTooltip(null, fromBar: true); });
        var league = marketLeague.SelectedIndex >= 0 ? marketLeague.Text :
            loadingLeagues ? "Loading league" : "Select league";
        var text = "OCR ready";
        var color = Color.FromArgb(128,197,143);
        if (ocrState != null && Environment.TickCount64 < stateUntil)
        {
            text = ocrState;
            color = ocrColor;
        }
        else if (!automatic.Checked)
        {
            text = "Manual OCR";
            color = Skin.Muted;
        }
        else if (mode == GameClient.None)
        {
            text = "Awaiting game";
            color = Skin.Muted;
        }
        else if (!itemsRegistered || !currencyRegistered)
        {
            text = !itemsRegistered && !currencyRegistered ? "Hotkeys busy" :
                Binding(!itemsRegistered ? ScanTarget.Items : ScanTarget.Currency).ToString() + " busy";
            color = Color.OrangeRed;
        }
        else if (mode == GameClient.Local)
        {
            text = "Local · native";
            color = Skin.Gold;
        }
        else if (mode == GameClient.Browser) text = "Browser OCR";
        else if (mode == GameClient.Cloud) text = "GFN · OCR";
        else if (localClient) text = "Local · OCR";
        var activeUnit=inventory is {Visible:true} || nativePrices!=null ? prices.Unit : iconWindow?.OverlayUnit ?? prices.Unit;
        bar.UpdateBar(preferences,league,text,color,primary.WorkingArea,localClient,activeUnit);
        if (!bar.Visible) bar.Show();
    }

    void OpenFromBar()
    {
        if (closing || !Enabled) return;
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Show();
        Activate();
    }

    void SaveBarPosition(BarPosition location)
    {
        if (!closing && !SavePreferences(preferences with {BarLocation=location}))
            notice.Text = "Could not save the bar position.";
    }

    // Always hide before acquiring pixels, including the optional icon and manual OCR tools.
    async Task<SKBitmap> CaptureScreen(Rectangle bounds, CancellationToken token)
    {
        bool wasVisible = bar is {Visible:true};
        captures++;
        try
        {
            bar?.Hide();
            if (wasVisible) await Task.Delay(80,token);
            return await Task.Run(()=>IconWindow.Screenshot(bounds),token);
        }
        finally
        {
            captures--;
            UpdateBar();
        }
    }
}
