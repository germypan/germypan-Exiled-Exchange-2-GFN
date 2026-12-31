using System.Text.Json;

namespace Gfn;

// Client dimensions in 96-DPI units. Monitor limits are applied only for display.
public readonly record struct ItemPanelSize(int Width,int Height);

public sealed record Preferences
{
    public const string Keys = "ABDEFGHIJKLMNOPQRSTUVWXYZ"; // C is reserved for the local copy.
    public string Key { get; init; } = "D";
    public string CurrencyKey { get; init; } = "S";
    // Zero selects the command's Ctrl+Alt chord. Existing function-key choices remain valid.
    public static readonly int[] LocalKeys = [0,2,3,4,5,8,9,10];
    public static string LocalLabel(int n, bool currency) =>
        n==0 ? (currency ? "Ctrl+Alt+S" : "Ctrl+Alt+D") : "F"+n;
    public int LocalItemKey { get; init; }
    public int LocalCurrencyKey { get; init; }
    public bool Shortcut { get; init; } = true;
    public bool LocalOcr { get; init; }
    public bool CloudOcr { get; init; } = true;
    public bool BrowserOcr { get; init; } = true;
    public bool ExtraOcrWindows { get; init; }
    public bool OverlayOnTop { get; init; } = true;
    public bool Pin { get; init; }
    public bool FloatingBar { get; init; } = true;
    public int BarScale { get; init; } = 100;
    public int? BarOpacity { get; init; }
    public ItemPanelSize? ItemPanel { get; init; }
    public BarPosition? BarLocation { get; init; }
    public bool FullResults { get; init; } = true;
    public bool IconFallback { get; init; } = true;
    public string League { get; init; } = "";
    public string Theme { get; init; } = "Obsidian";
    public int ItemOpacity { get; init; } = 88;
    public int Opacity { get; init; } = 100;
    public int Seconds { get; init; } = 6;
    public bool AutoUpdate { get; init; } = true;
    public bool StartWithoutMods { get; init; }
    public bool CurrencyIcons { get; init; }
    public int Unit { get; init; } = 1;

    [System.Text.Json.Serialization.JsonIgnore]
    public string Hotkey => "Ctrl+Alt+" + Key;
    [System.Text.Json.Serialization.JsonIgnore]
    public string CurrencyHotkey => "Ctrl+Alt+" + CurrencyKey;
    public bool Valid() => Key is { Length: 1 } && Keys.Contains(Key[0]) &&
        CurrencyKey is { Length: 1 } && Keys.Contains(CurrencyKey[0]) && Key != CurrencyKey &&
        LocalKeys.Contains(LocalItemKey) && LocalKeys.Contains(LocalCurrencyKey) && (LocalItemKey==0 || LocalItemKey!=LocalCurrencyKey) &&
        Theme is "Obsidian" or "Ember" or "Slate" && Opacity is >= 65 and <= 100 &&
        BarScale is >= 60 and <= 200 &&
        BarOpacity is null or (>= 20 and <= 100) &&
        ItemOpacity is >= 65 and <= 100 && Seconds is >= 2 and <= 20 && Unit is >= 0 and <= 2 &&
        BarLocation is not { Valid: false } && League is { Length: <= 100 } && !League.Any(char.IsControl);

    public static Preferences Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length <= 8192 && JsonSerializer.Deserialize<Preferences>(stream) is { } p)
            {
                // Older profiles only had Key. Preserve their theme and league if S was in use.
                if (p.Key == "S" && p.CurrencyKey == "S") p = p with {Key="D"};
                if (p.Valid()) return p;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return new();
    }

    public void Save(string path)
    {
        if (!Valid()) throw new InvalidDataException("Invalid preferences.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(stream, this);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
