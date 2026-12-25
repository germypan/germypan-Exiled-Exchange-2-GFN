using Gfn;

static class PreferencesTests
{
    internal static void Run(Action<bool,string> check)
    {
        var dir = Directory.CreateTempSubdirectory("OrbScope-settings-");
        var path = Path.Combine(dir.FullName, "settings.json");
        try
        {
            var defaults = Preferences.Load(path);
            check(defaults.Hotkey == "Ctrl+Alt+D" && defaults.Shortcut && defaults.BrowserOcr && !defaults.ExtraOcrWindows && defaults.FullResults && defaults.FloatingBar, "settings: defaults");
            var value = new Preferences { Theme = "Ember", League = "Standard", Opacity = 76, Key = "K",
                Pin = true, BrowserOcr = false, ExtraOcrWindows = true, FloatingBar = false, BarLocation = new(450,90), IconFallback = false, FullResults = false, Shortcut = false, Seconds = 10, Unit = 2 };
            value.Save(path);
            check(Preferences.Load(path) == value, "settings: round trip");
            defaults.Save(path);
            check(Preferences.Load(path) == defaults && dir.GetFiles().Length == 1, "settings: reset");
            File.WriteAllText(path, "{\"League\":\"Standard\"}");
            check(Preferences.Load(path).BrowserOcr && Preferences.Load(path).FloatingBar, "settings: old profiles enable the bar");
            var area = new System.Drawing.Rectangle(-1600,40,1600,860);
            var size = new System.Drawing.Size(440,38);
            var corner = BarPosition.From(new(-2000,1100),area,size);
            check(corner.Place(area,size) == new System.Drawing.Point(-1600,862), "bar: clamp to working area");
            var monitor = new System.Drawing.Rectangle(0,0,1920,1080);
            check(corner.Place(monitor,size) == new System.Drawing.Point(0,1042), "bar: follow primary resolution");
            check(!new BarPosition(-1,500).Valid && !new BarPosition(1001,500).Valid, "bar: reject invalid settings");
            var small = new System.Drawing.Rectangle(0,0,1280,720);
            var results = new System.Drawing.Rectangle(12,20,720,660);
            var topBar = new System.Drawing.Rectangle(409,10,462,38);
            var adjusted = BarPosition.Avoid(results,small,topBar);
            check(!adjusted.IntersectsWith(topBar) && small.Contains(adjusted), "bar: keep results below status");
            var bottomBar = new System.Drawing.Rectangle(409,650,462,38);
            adjusted = BarPosition.Avoid(results,small,bottomBar);
            check(!adjusted.IntersectsWith(bottomBar) && small.Contains(adjusted), "bar: keep results above status");
            check(BarPosition.Avoid(results,small,System.Drawing.Rectangle.Empty)==results, "bar: disabled does not move panels");
            foreach (var json in new[] { "{", "null", "{\"Key\":\"C\"}", "{\"Theme\":null}", "{\"Unit\":9}",
                "{\"Opacity\":1}", "{\"Seconds\":999}", "{\"League\":null}", new string(' ',9000) })
            {
                File.WriteAllText(path, json);
                check(Preferences.Load(path) == defaults, "settings: invalid input");
            }
        }
        finally { dir.Delete(true); }
    }
}
