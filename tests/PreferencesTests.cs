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
            check(defaults.Hotkey == "Ctrl+Alt+D" && defaults.Shortcut && defaults.FullResults, "settings: defaults");
            var value = new Preferences { Theme = "Ember", League = "Standard", Opacity = 76, Key = "K",
                Pin = true, IconFallback = false, FullResults = false, Shortcut = false, Seconds = 10, Unit = 2 };
            value.Save(path);
            check(Preferences.Load(path) == value, "settings: round trip");
            defaults.Save(path);
            check(Preferences.Load(path) == defaults && dir.GetFiles().Length == 1, "settings: reset");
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
