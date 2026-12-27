using System.Text.Json;
using System.Globalization;


namespace Gfn.Icons;
public record Quote(string Name, Uri Icon, Dictionary<string, decimal> Prices);
public static class Market
{
    public static readonly string[] Units = ["divine", "exalted", "chaos"];
    public static readonly string[] Categories = ["Currency", "Fragments", "Essences", "Runes", "Ritual", "SoulCores", "UncutGems",
        "Forgemarks", "Verisium", "Expedition", "Delirium", "Breach", "Idols", "Abyss", "LineageSupportGems"];
    public const string Root = "https://poe.ninja/poe2/api/";
    public static string[] Leagues(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("economyLeagues").EnumerateArray()
            .Where(s => !s.TryGetProperty("isPrivate", out var p) || p.ValueKind != JsonValueKind.True)
            .Select(s => s.GetProperty("name").GetString()!)
            .Where(n => !string.IsNullOrWhiteSpace(n) && n.Length <= 80).Distinct().ToArray();
    }
    public static bool Allowed(Uri uri) => uri.IsAbsoluteUri && uri.Scheme == "https" &&
        uri.Host == "assets.poe.ninja" && uri.IsDefaultPort && uri.UserInfo == "" &&
        uri.AbsolutePath.StartsWith("/poe2/items/", StringComparison.Ordinal) &&
        uri.AbsolutePath.EndsWith(".webp", StringComparison.OrdinalIgnoreCase);

    public static List<Quote> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var core = root.GetProperty("core");
        var primary = core.GetProperty("primary").GetString();
        if (!Units.Contains(primary)) throw new InvalidDataException("Valuta base sconosciuta");
        var rates = new Dictionary<string, decimal> { [primary!] = 1 };
        foreach (var u in Units)
            if (u != primary && core.GetProperty("rates").TryGetProperty(u, out var r)
                && r.ValueKind == JsonValueKind.Number && r.TryGetDecimal(out var rate) && rate > 0 && rate < 1e9m)
                rates[u] = rate;
        var result = new List<Quote>();
        // Use the exchange rates for the three reference currencies, including the primary.
        if (core.TryGetProperty("items", out var basics))
            foreach (var basic in basics.EnumerateArray())
            {
                var id = basic.GetProperty("id").GetString();
                if (id == null || !rates.TryGetValue(id,out var rate) ||
                    !Uri.TryCreate(basic.GetProperty("image").GetString(),UriKind.Absolute,out var icon) || !Allowed(icon)) continue;
                result.Add(new(basic.GetProperty("name").GetString()!,icon,rates.ToDictionary(p=>p.Key,p=>p.Value/rate)));
            }
        var values = new Dictionary<string, decimal>();
        foreach (var line in root.GetProperty("lines").EnumerateArray())
            if (line.TryGetProperty("primaryValue", out var p) && p.ValueKind == JsonValueKind.Number
                && p.TryGetDecimal(out var price) && price > 0 && price < 1e12m)
                values[line.GetProperty("id").GetString()!] = price;

        foreach (var item in root.GetProperty("items").EnumerateArray())
        {
            var name = item.GetProperty("name").GetString();
            if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || !item.TryGetProperty("image", out var image)
                || !Uri.TryCreate(image.GetString(), UriKind.Absolute, out var uri) || !Allowed(uri)) continue;
            if (result.Any(q=>q.Name==name && q.Icon==uri)) continue;
            var prices = new Dictionary<string, decimal>();
            if (values.TryGetValue(item.GetProperty("id").GetString()!, out var v))
                foreach (var (u, r) in rates) prices[u] = v * r;
            result.Add(new(name, uri, prices));
        }
        return result;
    }

    public static decimal? StackValue(Hit hit,string unit)
    {
        if (hit.Count is not >0 || hit.Quotes.Length==0) return null;
        var first=hit.Quotes[0];
        if (!first.Prices.TryGetValue(unit,out var price) || price<=0 ||
            hit.Quotes.Any(q=>q.Name!=first.Name || q.Prices.GetValueOrDefault(unit)!=price)) return null;
        return price*hit.Count.Value;
    }

    public static string Badge(Hit hit,string unit)
    {
        if (StackValue(hit,unit) is decimal amount)
            return Display([hit.Quotes[0] with {Prices=new(){[unit]=amount}}],unit);
        var value=Display(hit.Quotes,unit);
        return value=="—" ? value : value+"/u";
    }

    // Only shorten labels at display time. API IDs and saved units stay unchanged.
    public static string Label(string unit) => unit.Trim().ToLowerInvariant() switch
    {
        "divine" or "divine orb" => "Div",
        "exalted" or "exalted orb" => "Ex",
        "chaos" or "chaos orb" => "C",
        "alch" or "alchemy" => "Alch",
        "aug" or "augmentation" => "Aug",
        "transmute" or "transmutation" => "Trans",
        "chance" or "orb of chance" => "Chance",
        "regal" => "Reg",
        "vaal" => "Vaal",
        "annul" or "annulment" => "Annul",
        "mirror" => "Mirror",
        _ => unit
    };

    public static string Summary(Hit[] hits,string unit)
    {
        var values=hits.Select(h=>StackValue(h,unit)).OfType<decimal>().ToArray();
        var label=values.Length==hits.Length ? "Total" : "Subtotal";
        var value=values.Length==0 ? "—" : values.Sum().ToString("0.####",System.Globalization.CultureInfo.GetCultureInfo("it-IT"));
        return $"{label} · {values.Length}/{hits.Length} stacks    {value} {Label(unit)}    ·    F6";
    }

    public static string Display(IEnumerable<Quote> candidates, string unit)
    {
        var items = candidates.ToArray();
        if (items.Length == 0 || items.Any(q => !q.Prices.ContainsKey(unit))) return "—";
        var prices = items.Select(x => x.Prices[unit]).ToArray();
        var culture = CultureInfo.GetCultureInfo("it-IT");
        string Format(decimal v) => v < .001m ? "<0,001" : v.ToString(v < 1 ? "0.###" : v < 100 ? "0.##" : "0.#", culture);
        var lo = Format(prices.Min());
        var hi = Format(prices.Max());
        var value = lo == hi ? lo : lo + "–" + hi;
        return value + " " + Label(unit) + (items.Length > 1 ? " ?" : "");
    }
}
