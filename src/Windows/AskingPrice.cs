using System.Globalization;
using System.Text.RegularExpressions;
using Gfn.Icons;

namespace Gfn;

internal sealed record AskingPrice(ScreenLine Line, string Name, decimal Amount)
{
    internal static AskingPrice[] Read(ScreenLine[] rows)
    {
        var result = new List<AskingPrice>();
        foreach (var header in rows.Where(l=>Regex.IsMatch(l.Text, @"^asking\s+price\s*:?$", RegexOptions.IgnoreCase)))
        {
            var nearby = rows.Where(l=>l.Y > header.Y + header.H*.6 && l.Y < header.Y + header.H*4 &&
                Math.Abs(l.X+l.W/2-header.X-header.W/2) < header.W*1.6).OrderBy(l=>l.Y).ToArray();
            if (nearby.Length == 0) continue;
            var parts = nearby.Where(l=>l.Y-nearby[0].Y < header.H*.8).OrderBy(l=>l.X).ToArray();
            var text = string.Join(" ",parts.Select(l=>l.Text)).ToUpperInvariant();
            var match = Regex.Match(text, @"^([IL|]|\d{1,7}(?:[.,]\d{1,4})?)\s*[X×*]\s*([A-Z][A-Z '’-]{1,60})$");
            if (!match.Success) continue;
            string amount = match.Groups[1].Value.Replace(',','.');
            if (amount is "I" or "L" or "|") amount = "1";
            if (!decimal.TryParse(amount,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n) || n<=0) continue;
            var line = parts[0] with { W=parts.Max(l=>l.X+l.W)-parts[0].X };
            result.Add(new(line,match.Groups[2].Value.Trim(),n));
        }
        return result.ToArray();
    }

    internal Hit? ConvertPrice(Quote[] entries, int width, int height)
    {
        var q = entries.FirstOrDefault(e=>string.Equals(e.Name,Name,StringComparison.OrdinalIgnoreCase));
        if (q == null) return null;
        var total = q with { Prices = q.Prices.ToDictionary(p=>p.Key,p=>p.Value*Amount) };
        int size = Math.Clamp((int)(Line.H*5),48,72);
        int x = (int)(Line.X+Line.W+8);
        if (x + 2*size > width) x = Math.Max(0,(int)Line.X-2*size-8);
        int y = Math.Clamp((int)(Line.Y+Line.H/2)-size/4,0,height-size/2);
        return new Hit(x,y,size,1,[total]);
    }
}
