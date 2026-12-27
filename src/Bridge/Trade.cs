using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Gfn;

public sealed record Mod(int Index, string Name, bool Enabled, string? Min, string? Max, bool Editable = false, string? Affix = null, string? Tag = null, decimal? Roll = null, decimal? Low = null, decimal? High = null, string? Display = null, bool DecimalRoll = false, string? Tiers = null);
public sealed record CurrencyStack(string Name, int? Count);
public sealed record SearchOptions(string? Preset = null, string Listing = "securable", bool All = true, int Range = 10, bool Collapse = true, bool None = false, Dictionary<string,bool>? Switches = null);
public sealed record Query(JsonElement Body, Mod[] Mods, string? Error, int Unknown, string? ScreenText = null, string? Ocr = null, bool Ambiguous = false,
    bool ApsCorrected = false, bool WrongTarget = false, CurrencyStack[]? Currencies = null,
    string[]? Presets = null, string? Active = null, string? Listing = null, string[]? Unread = null, double? TotalDps = null, Dictionary<string,bool>? Switches = null, bool CatalogOnly=false, string? Remnant=null);
public sealed record Offer(decimal Amount, string Currency, string Seller, string Name, DateTimeOffset? Indexed=null)
{
    public string Listed(DateTimeOffset now)
    {
        if(Indexed is not { } at) return "—";
        var age=now-at;
        if(age.TotalMinutes<1) return "Just now";
        if(age.TotalHours<1) return $"{age.Minutes} min ago";
        if(age.TotalDays<1) return $"{age.Hours} h ago";
        return $"{age.Days} d ago";
    }
}
public sealed record Listings(string League, string Id, int Total, Offer[] Offers)
{
    public string[]? RelativeDates {get;init;}
    public string? PageUrl {get;init;}
    public string Link => Trade.Page(League)+"/"+Uri.EscapeDataString(Id);
}
public sealed class TradeError(string message) : Exception(message);

public sealed class Trade : IDisposable
{
    const string Api = "https://www.pathofexile.com/api/trade2/";
    readonly HttpClient http;
    readonly SemaphoreSlim gate = new(1,1);
    readonly TimeProvider clock;
    DateTimeOffset next, blocked;
    public Trade(HttpMessageHandler? handler = null, TimeProvider? time = null)
    {
        clock = time ?? TimeProvider.System;
        http = new HttpClient(handler ?? new HttpClientHandler
        {
            UseCookies = false, AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All
        }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 4_000_000 };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("OrbScope/0.6.36 (+https://github.com/germypan/germypan-Exiled-Exchange-2-GFN)");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    async Task<JsonDocument> Send(HttpRequestMessage request, CancellationToken token)
    {
        using var result = await http.SendAsync(request, token);
        if (result.StatusCode == HttpStatusCode.TooManyRequests)
        {
            var now = clock.GetUtcNow();
            var delay = result.Headers.RetryAfter?.Delta ?? result.Headers.RetryAfter?.Date - now ?? TimeSpan.FromMinutes(1);
            blocked = now + (delay >= TimeSpan.FromSeconds(5) ? delay : TimeSpan.FromSeconds(5));
            throw new TradeError("Market rate limit. Wait before trying again.");
        }
        if (result.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
            throw new TradeError("The market rejected the request. No prices available.");
        if (result.StatusCode == HttpStatusCode.BadRequest)
            throw new TradeError("Search rejected. Check your league and filters.");
        result.EnsureSuccessStatusCode();
        var doc = JsonDocument.Parse(await result.Content.ReadAsByteArrayAsync(token));
        if (!doc.RootElement.TryGetProperty("error", out var error) || error.ValueKind == JsonValueKind.Null) return doc;
        doc.Dispose();
        throw new TradeError("Check your league and filters.");
    }

    static string Id(JsonElement element, int maxLength = 128)
    {
        var id = element.GetString();
        if (id == null || id.Length > maxLength || !Regex.IsMatch(id, @"\A[A-Za-z0-9_-]+\z")) throw new InvalidDataException();
        return id;
    }

    internal static string Page(string league)
    {
        if (league.Length is 0 or > 100 || league is "." or ".." || league.Any(c=>char.IsControl(c) || c is '/' or '\\'))
            throw new TradeError("Select a valid league.");
        return "https://www.pathofexile.com/trade2/search/poe2/"+Uri.EscapeDataString(league);
    }
    static string Payload(Query query)
    {
        if (query.Error != null) throw new TradeError(query.Error);
        if (query.Body.ValueKind != JsonValueKind.Object || !query.Body.TryGetProperty("query",out _))
            throw new InvalidDataException();
        return query.Body.GetRawText();
    }
    public static string FilterLink(string league,Query query) =>
        Page(league)+"?q="+Uri.EscapeDataString(Payload(query));

    public async Task<Listings> Search(string league, Query query, CancellationToken token)
    {
        _=Page(league);
        var payload=Payload(query);
        await gate.WaitAsync(token);
        try
        {
            var now = clock.GetUtcNow();
            if (blocked > now) throw new TradeError("Market rate limit. Wait before trying again.");
            if (next > now) await Task.Delay(next - now, clock, token);
            token.ThrowIfCancellationRequested();
            next = clock.GetUtcNow().AddSeconds(5);
            using var post = new HttpRequestMessage(HttpMethod.Post, Api + "search/poe2/" + Uri.EscapeDataString(league))
                { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
            using var search = await Send(post, token);
            var root = search.RootElement;
            var id = Id(root.GetProperty("id"), 4096);
            var total = root.GetProperty("total").GetInt32();
            var ids = root.GetProperty("result").EnumerateArray().Take(10).Select(x=>Id(x)).ToArray();
            if (ids.Length == 0) return new(league, id, total, []);
            using var get = new HttpRequestMessage(HttpMethod.Get, Api + "fetch/" + string.Join(',', ids) + "?query=" + id + "&realm=poe2");
            using var results = await Send(get, token);
            var offers = new List<Offer>();
            foreach (var row in results.RootElement.GetProperty("result").EnumerateArray().Take(10))
            {
                if (row.ValueKind != JsonValueKind.Object || (row.TryGetProperty("gone",out var gone) && gone.ValueKind == JsonValueKind.True)
                    || !row.TryGetProperty("listing", out var listing) || !listing.TryGetProperty("price",out var price)
                    || price.ValueKind != JsonValueKind.Object || !price.TryGetProperty("amount",out var value)
                    || value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out var amount) || amount <= 0
                    || !price.TryGetProperty("currency", out var cur) || cur.GetString() is not {Length: > 0 and <= 80} currency) continue;
                var seller = listing.GetProperty("account").GetProperty("name").GetString() ?? "";
                var item = row.GetProperty("item");
                var name = string.Join(" ",new[]{"name","typeLine"}.Select(k=> item.TryGetProperty(k,out var v) ? v.GetString() : "")).Trim();
                DateTimeOffset? indexed=listing.TryGetProperty("indexed",out var stamp) &&
                    stamp.ValueKind==JsonValueKind.String && stamp.TryGetDateTimeOffset(out var at) ? at : null;
                offers.Add(new(amount, currency, seller, name,indexed));
            }
            return new(league, id, total, offers.ToArray());
        }
        finally { gate.Release(); }
    }
    public void Dispose() => http.Dispose();
}
