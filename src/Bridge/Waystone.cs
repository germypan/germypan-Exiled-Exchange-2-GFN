using System.Text.RegularExpressions;

namespace Gfn;
public sealed record Waystone(int? Tier, string[] Lines, string[] Matches)
{
    public static Waystone? Read(Item item, IEnumerable<string> filters)
    {
        if (!item.IsWaystone) return null;
        var match = Regex.Match(item.Name, @"\bTier ([0-9]{1,2})\b", RegexOptions.CultureInvariant);
        int? tier = match.Success ? int.Parse(match.Groups[1].Value) : null;
        var lines = item.Text.Split('\n').SkipWhile(s => s != "--------")
            .Where(s => s.Length > 0 && s != "--------").ToArray();
        var terms = filters.Select(s => s.Trim()).Where(s => s.Length is >= 2 and <= 100)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(30).ToArray();
        var found = lines.Where(l => terms.Any(t => l.Contains(t, StringComparison.OrdinalIgnoreCase))).ToArray();
        return new(tier, lines, found);
    }
}
