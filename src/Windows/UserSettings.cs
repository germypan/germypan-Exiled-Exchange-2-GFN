namespace Gfn;

internal sealed partial class BridgeWindow
{
    static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbScope","settings.json");
    internal static bool FirstRun()
    {
        if (File.Exists(SettingsPath)) return true;
        using var setup=new PlaySetup();
        if (setup.ShowDialog()!=DialogResult.OK) return false;
        try { setup.Configure(new Preferences()).Save(SettingsPath); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show("Could not save your profile. Check access to the OrbScope settings folder.","OrbScope");
            return false;
        }
    }

    internal static bool OverlayPinned { get; private set; } = true;
    Preferences preferences = Preferences.Load(SettingsPath);
    bool applying;
    bool SavePreferences(Preferences next)
    {
        try
        {
            next.Save(SettingsPath);
            preferences = next;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    void ApplyPreferences(Preferences? previous=null)
    {
        engine.Defaults=new SearchOptions(All:false,None:preferences.StartWithoutMods);
        applying = true;
        try
        {
            if(previous==null || previous.Shortcut!=preferences.Shortcut ||
                previous.Key!=preferences.Key || previous.CurrencyKey!=preferences.CurrencyKey ||
                previous.LocalItemKey!=preferences.LocalItemKey || previous.LocalCurrencyKey!=preferences.LocalCurrencyKey ||
                previous.LocalOcr!=preferences.LocalOcr || previous.CloudOcr!=preferences.CloudOcr ||
                previous.BrowserOcr!=preferences.BrowserOcr || previous.ExtraOcrWindows!=preferences.ExtraOcrWindows)
            {
                UnregisterShortcut();
                game = IntPtr.Zero;
                mode = GameClient.None;
                copying = false;
                copyTime++;
                toast?.Close(); toast = null;
            }
            Skin.Select(preferences.Theme);
            Skin.Apply(this);
            TopMost = preferences.Pin;
            OverlayPinned = preferences.OverlayOnTop;
            foreach(Form overlay in Application.OpenForms.Cast<Form>().ToArray())
                if (overlay is FloatingBar or PriceToast or PriceLayer or TradeWindow && !overlay.IsDisposed)
                    overlay.TopMost = OverlayPinned;
            automatic.Text = "In-game shortcuts";
            automatic.Checked = preferences.Shortcut;
            shortcutStatus.Text = automatic.Checked
                ? ShortcutHint()
                : "In-game shortcut disabled.";
            prices.Unit = Icons.Market.Units[preferences.Unit];
            if(previous?.Unit!=preferences.Unit && inventory is {IsDisposed:false}) inventory.UpdateUnit(prices.Unit);
            RefreshCurrencyArt();
            UpdateBar();
            if (results is { IsDisposed:false }) results.Restyle(preferences);
            if (iconWindow is { IsDisposed:false })
                iconWindow.Restyle(preferences.Unit);
        }
        finally { applying = false; }
    }
}
