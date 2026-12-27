namespace Gfn;

public sealed record Item(string Text, string Name, string Class, string Rarity, string Language, string Label)
{
    public const int Limit = 32768;
    public bool FromScreen { get; init; }
    // Only the two header labels are interpreted. The remaining text is passed intact to the parser.
    private static readonly (string Code, string Class, string Rarity)[] Headers =
    [
        ("en", "Item Class: ", "Rarity: "), ("fr", "Classe d'objet: ", "Rareté: "),
        ("de", "Gegenstandsklasse: ", "Seltenheit: "), ("es", "Clase de objeto: ", "Rareza: "),
        ("pt", "Classe do Item: ", "Raridade: "), ("ru", "Класс предмета: ", "Редкость: "),
        ("ja", "アイテムクラス: ", "レアリティ: "), ("ko", "아이템 종류: ", "아이템 희귀도: "),
        ("cmn-Hant", "物品種類: ", "稀有度: "), ("th", "ชนิดไอเทม: ", "Rarity: ")
    ];
    public bool IsWaystone => Language == "en" && Class.Equals("Waystones", StringComparison.OrdinalIgnoreCase);
    public bool IsFragmentOrKey => Language == "en" && Name == Label && Rarity is "Normal" or "Currency" &&
        (TradeCatalog.Fragments.Contains(Name) || Class is "Map Fragments" or "Vault Keys" or "VaultKeys" or "Pinnacle Keys" or "PinnacleKeys" ||
        Name.EndsWith(" Crisis Fragment",StringComparison.Ordinal) || Name.EndsWith(" Calamity Fragment",StringComparison.Ordinal) ||
        Name.EndsWith(" Reliquary Key",StringComparison.Ordinal) || Name is "Cryptic Key" or "Cowardly Fate" or "Deadly Fate" or "Victorious Fate");
    public int? StackCount
    {
        get
        {
            foreach (var line in Text.Split('\n'))
            {
                if (!line.StartsWith("Stack Size: ",StringComparison.Ordinal)) continue;
                var count=line[12..].Split('/')[0].Trim();
                if (!System.Text.RegularExpressions.Regex.IsMatch(count,@"^(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)$")) return null;
                return int.TryParse(count.Replace(",",""),out var n) && n>0 ? n : null;
            }
            return null;
        }
    }
    public bool IsCommodity => Language == "en" && (Rarity == "Currency" || IsFragmentOrKey ||
        (Rarity is "Normal" or "Wombgift" && TradeCatalog.Commodities.Contains(Name))) && Name == Label;

    public static Item? Parse(string raw)
    {
        if (raw.Length > Limit || raw.Any(c => (char.IsControl(c) && c is not ('\n' or '\r' or '\t')) ||
                c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069')) return null;
        var text = raw.TrimStart('\ufeff').ReplaceLineEndings("\n").TrimEnd('\n');
        var lines = text.Split('\n');
        if (lines.Length < 5 || lines.Length > 512 || lines.Any(l => l.Length > 2048)) return null;
        var lang = Headers.FirstOrDefault(x => Field(lines[0], x.Class) && Field(lines[1], x.Rarity));
        if (lang.Code == null) return null;
        int split = Array.IndexOf(lines, "--------");
        if (split < 3 || split > 6 || !lines.Skip(split + 1).Any(l => !string.IsNullOrWhiteSpace(l) && l != "--------"))
            return null;
        var names = lines[2..split];
        if (names.Any(n => string.IsNullOrWhiteSpace(n) || n.Length > 160 || (n.Contains(':') && !TradeCatalog.Commodities.Contains(n)))) return null;
        return new Item(text + "\n", names[^1].Trim(), lines[0][lang.Class.Length..].Trim(),
            lines[1][lang.Rarity.Length..].Trim(), lang.Code, string.Join(" · ", names.Select(x => x.Trim())));
    }

    private static bool Field(string line, string prefix) =>
        line.StartsWith(prefix, StringComparison.Ordinal) && line.Length < 160 &&
        !string.IsNullOrWhiteSpace(line[prefix.Length..]);
}

public sealed record Receipt(long Id, Item Item, bool Duplicate);
public sealed class Inbox(TimeProvider? time = null)
{
    private readonly object gate = new();
    private readonly TimeProvider clock = time ?? TimeProvider.System;
    private (Receipt Receipt, long At)? current;
    private long revision;
    public long Revision { get { lock (gate) return revision; } }
    public Receipt? Snapshot()
    {
        lock (gate)
        {
            if (current is { } entry && clock.GetElapsedTime(entry.At) >= TimeSpan.FromMinutes(2))
                current = null;
            return current?.Receipt;
        }
    }
    public Item? Peek() => Snapshot()?.Item;
    public void Add(Item item)
    {
        lock (gate)
        {
            var duplicate = Snapshot()?.Item.Text == item.Text;
            current = (new Receipt(++revision, item, duplicate), clock.GetTimestamp());
        }
    }
    public bool Consume(Receipt expected, Func<Item, bool> write)
    {
        lock (gate)
        {
            if (!ReferenceEquals(Snapshot(), expected) || !write(expected.Item)) return false;
            current = null;
            return true;
        }
    }
    public void RemoveIfCurrent(Item item)
    {
        lock (gate) if (ReferenceEquals(current?.Receipt.Item, item)) current = null;
    }
    public void Clear()
    {
        lock (gate) current = null;
    }
}
