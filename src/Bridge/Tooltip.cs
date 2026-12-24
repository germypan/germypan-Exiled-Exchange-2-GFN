using System.Text.RegularExpressions;

namespace Gfn;
public sealed record Tooltip(string Name, int? Count)
{
    public static Tooltip Read(IEnumerable<string> lines)
    {
        var text = lines.Select(x => x.Trim()).Where(x => x.Length is > 0 and <= 120).Take(100).ToArray();
        var name = text.FirstOrDefault(x => !x.Contains(':') && !x.Any(char.IsDigit) && x.Any(char.IsLetter)) ?? "";
        int? count = null;
        foreach (var line in text)
        {
            var m = Regex.Match(line, @"^Stack Size\s*:\s*([0-9]{1,6})\s*/\s*([0-9]{1,6})\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!m.Success) continue;
            var n = int.Parse(m.Groups[1].Value);
            if (n > 0 && n <= int.Parse(m.Groups[2].Value)) count = n;
            break;
        }
        return new(name, count);
    }
}
