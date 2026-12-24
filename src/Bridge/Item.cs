
namespace Gfn;
public sealed record Item(string Text, string Name)
{
    public const int Limit = 32768;
    public static Item? Parse(string raw)
    {
        if (raw.Length > Limit || raw.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            return null;
        var text = raw.TrimStart('\ufeff').ReplaceLineEndings("\n").TrimEnd('\n');
        var lines = text.Split('\n');
        if (lines.Length < 5 || lines.Length > 512 || lines.Any(l => l.Length > 2048)) return null;
        if (!Field(lines[0], "Item Class: ") || !Field(lines[1], "Rarity: ")) return null;
        int split = Array.IndexOf(lines, "--------");
        if (split < 3 || split > 6 || !lines.Skip(split + 1).Any(l => !string.IsNullOrWhiteSpace(l) && l != "--------"))
            return null;
        var name = lines[split - 1].Trim();
        if (name.Length is 0 or > 160 || name.Contains(':')) return null;
        return new Item(text + "\n", name);
    }

    private static bool Field(string line, string prefix) =>
        line.StartsWith(prefix, StringComparison.Ordinal) && line.Length < 160 &&
        !string.IsNullOrWhiteSpace(line[prefix.Length..]);
}

public sealed class Inbox(TimeProvider? time = null)
{
    private readonly object gate = new();
    private readonly TimeProvider clock = time ?? TimeProvider.System;
    private (Item Item, long At)? current;
    public long Revision { get; private set; }
    public Item? Peek()
    {
        lock (gate)
        {
            if (current is { } entry && clock.GetElapsedTime(entry.At) >= TimeSpan.FromMinutes(2))
                current = null;
            return current?.Item;
        }
    }
    public void Add(Item item)
    {
        lock (gate) { current = (item, clock.GetTimestamp()); Revision++; }
    }
    public void RemoveIfCurrent(Item item)
    {
        lock (gate) if (ReferenceEquals(current?.Item, item)) current = null;
    }
    public void Clear()
    {
        lock (gate) current = null;
    }
}
