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
    // Each seller gets one vote. Never compare prices in different units.
    public decimal? Reference(string currency)
    {
        var values=Offers.Where(o=>o.Currency==currency && !string.IsNullOrWhiteSpace(o.Seller))
            .GroupBy(o=>o.Seller,StringComparer.OrdinalIgnoreCase).Select(g=>g.Min(o=>o.Amount)).Order().ToArray();
        if(values.Length<5) return null;
        int mid=values.Length/2;
        return values.Length%2==1 ? values[mid] : values[mid-1]/2+values[mid]/2;
    }
    public string PriceSummary(Offer first,string label) => Reference(first.Currency) is decimal median
        ? $"Seller median: {median:0.########} {label}"
        : $"First listing: {first.Amount:0.########} {label}";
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
    readonly Dictionary<(string League,string Payload),(DateTimeOffset Until,Listings Value)> recent=new();
    TradeError Limited() => new($"Market rate limit. Retry in {Math.Max(1,Math.Ceiling((blocked-clock.GetUtcNow()).TotalSeconds))} s.");
    public Trade(HttpMessageHandler? handler = null, TimeProvider? time = null)
    {
        clock = time ?? TimeProvider.System;
        http = new HttpClient(handler ?? new HttpClientHandler
        {
            UseCookies = false, AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All
        }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 4_000_000 };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("OrbScope/0.6.37 (+https://github.com/germypan/germypan-Exiled-Exchange-2-GFN)");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    readonly Dictionary<HttpMethod,string> policies=new();
    readonly Dictionary<string,DateTimeOffset> resume=new();

    void Observe(HttpMethod method,HttpResponseMessage response)
    {
        string Header(string name)=>response.Headers.TryGetValues(name,out var values)?string.Join(",",values):"";
        var policy=Header("X-Rate-Limit-Policy");
        if(policy.Length==0) policy=policies.GetValueOrDefault(method,method.Method);
        policies[method]=policy;
        var now=clock.GetUtcNow();
        foreach(var rule in Header("X-Rate-Limit-Rules").Split(',',StringSplitOptions.TrimEntries))
        {
            if(!Regex.IsMatch(rule,@"^[a-zA-Z0-9_-]{1,48}$")) continue;
            var name="X-Rate-Limit-"+rule;
            foreach(var pair in Header(name).Split(',').Zip(Header(name+"-State").Split(',')))
            {
                var limit=pair.First.Split(':');
                var state=pair.Second.Split(':');
                if(limit.Length!=3 || state.Length!=3 || !int.TryParse(limit[0],out int max) || max<=0 ||
                   !int.TryParse(limit[1],out int period) || period<=0 ||
                   !int.TryParse(state[1],out int window) || window!=period ||
                   !int.TryParse(state[0],out int used) || used<0 || !int.TryParse(state[2],out int penalty)) continue;
                // Space the remaining requests out. At capacity there is no
                // timestamp for the oldest hit, so allow a full window.
                var spacing=used>=max ? period+1d : (double)period/(max-used+1d);
                var until=now.AddSeconds(Math.Max(spacing,penalty>0?penalty+1d:0));
                if(until>resume.GetValueOrDefault(policy)) resume[policy]=until;
            }
        }
    }

    async Task<JsonDocument> Send(HttpMethod method,string url,string? payload,CancellationToken token,Action<int>? countdown)
    {
        for(int attempt=0;;attempt++)
        {
            var until=resume.GetValueOrDefault(policies.GetValueOrDefault(method,method.Method));
            if(blocked>until) until=blocked;
            var display=until-clock.GetUtcNow()>TimeSpan.FromSeconds(1);
            while(until-clock.GetUtcNow() is var left && left>TimeSpan.Zero)
            {
                token.ThrowIfCancellationRequested();
                if(countdown==null && blocked>clock.GetUtcNow()) throw Limited();
                if(display) countdown?.Invoke((int)Math.Min(int.MaxValue,Math.Ceiling(left.TotalSeconds)));
                await Task.Delay(left.TotalSeconds>1 ? TimeSpan.FromSeconds(1) : left,clock,token);
            }
            token.ThrowIfCancellationRequested();
            if(display) countdown?.Invoke(0);
            using var request=new HttpRequestMessage(method,url);
            if(payload!=null) request.Content=new StringContent(payload,Encoding.UTF8,"application/json");
            using var response=await http.SendAsync(request,token);
            Observe(method,response);
            if(response.StatusCode!=HttpStatusCode.TooManyRequests) return await Decode(response,token);
            var now=clock.GetUtcNow();
            var delay=response.Headers.RetryAfter?.Delta ?? response.Headers.RetryAfter?.Date-now ?? TimeSpan.FromMinutes(1);
            blocked=now.AddSeconds(Math.Max(5,delay.TotalSeconds)+1);
            if(countdown==null || attempt>0) throw Limited();
        }
    }

    static async Task<JsonDocument> Decode(HttpResponseMessage result,CancellationToken token)
    {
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

    public async Task<Listings> Search(string league, Query query, CancellationToken token, Action<int>? countdown=null)
    {
        _=Page(league);
        var payload=Payload(query);
        await gate.WaitAsync(token);
        try
        {
            var now = clock.GetUtcNow();
            foreach(var key in recent.Where(p=>p.Value.Until<=now).Select(p=>p.Key).ToArray()) recent.Remove(key);
            if(recent.TryGetValue((league,payload),out var cached)) return cached.Value;
            var found=await Lookup(league,payload,token,countdown);
            recent[(league,payload)]=(clock.GetUtcNow().AddSeconds(20),found);
            return found;
        }
        finally { gate.Release(); }
    }

    async Task<Listings> Lookup(string league,string payload,CancellationToken token,Action<int>? countdown)
    {
            var now=clock.GetUtcNow();
            if (next > now) await Task.Delay(next - now, clock, token);
            token.ThrowIfCancellationRequested();
            next = clock.GetUtcNow().AddSeconds(5);
            using var search = await Send(HttpMethod.Post,Api+"search/poe2/"+Uri.EscapeDataString(league),payload,token,countdown);
            var root = search.RootElement;
            var id = Id(root.GetProperty("id"), 4096);
            var total = root.GetProperty("total").GetInt32();
            var ids = root.GetProperty("result").EnumerateArray().Take(30).Select(x=>Id(x)).Distinct().ToArray();
            if (ids.Length == 0) return new(league, id, total, []);
            var offers = new List<Offer>();
            foreach(var batch in ids.Chunk(10))
            {
            // Return the prices already collected if another page would
            // require a long cooldown.
            if(offers.Count>0 && resume.GetValueOrDefault(policies.GetValueOrDefault(HttpMethod.Get,"GET"))>
                clock.GetUtcNow().AddSeconds(5)) break;
            JsonDocument page;
            try {
                page=await Send(HttpMethod.Get,Api+"fetch/"+string.Join(',',batch)+"?query="+id+"&realm=poe2",null,token,
                    offers.Count==0 ? countdown : null);
            }
            catch(Exception ex) when(offers.Count>0 && !token.IsCancellationRequested &&
                ex is TradeError or HttpRequestException or TaskCanceledException) { break; }
            using var results=page;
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
            }
            return new(league, id, total, offers.ToArray());
    }
    public void Dispose() => http.Dispose();
}
