namespace Gfn;

internal sealed partial class BridgeWindow
{
    static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbScope","settings.json");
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

    void ApplyPreferences()
    {
        applying = true;
        try
        {
            UnregisterShortcut();
            game = IntPtr.Zero;
            mode = GameClient.None;
            copying = false;
            copyTime++;
            toast?.Close(); toast = null;
            Skin.Select(preferences.Theme);
            Skin.Apply(this);
            TopMost = preferences.Pin;
            automatic.Text = preferences.Hotkey + " in game";
            automatic.Checked = preferences.Shortcut;
            shortcutStatus.Text = automatic.Checked
                ? $"Hover over an item and press {preferences.Hotkey}."
                : "In-game shortcut disabled.";
            UpdateBar();
            prices.Unit = Icons.Market.Units[preferences.Unit];
            if (results is { IsDisposed:false }) results.Restyle(preferences);
            if (iconWindow is { IsDisposed:false })
                iconWindow.Restyle(preferences.Unit);
        }
        finally { applying = false; }
    }
}
