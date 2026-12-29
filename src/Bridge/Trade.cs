using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Gfn;

public sealed record Mod(int Index, string Name, bool Enabled, string? Min, string? Max, bool Editable = false, string? Affix = null, string? Tag = null, decimal? Roll = null, decimal? Low = null, decimal? High = null, string? Display = null, bool DecimalRoll = false, string? Tiers = null);
public sealed record CurrencyStack(string Name, int? Count);
public sealed record SearchOptions(string? Preset = null, string Listing = "securable", bool All = false, int Range = 10, bool Collapse = true, bool None = false, Dictionary<string,bool>? Switches = null);
public sealed record Query(JsonElement Body, Mod[] Mods, string? Error, int Unknown, string? ScreenText = null, string? Ocr = null, bool Ambiguous = false,
    bool ApsCorrected = false, bool WrongTarget = false, CurrencyStack[]? Currencies = null,
    string[]? Presets = null, string? Active = null, string? Listing = null, string[]? Unread = null, double? TotalDps = null, Dictionary<string,bool>? Switches = null, bool CatalogOnly=false, string? Remnant=null,bool AutoSearch=true);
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
    internal string[] Remaining {get;init;}=[];
    public bool HasMore => Remaining.Length>0;
    public bool FromCache {get;init;}
    public string[]? RelativeDates {get;init;}
    public string? PageUrl {get;init;}
    public string Link => Trade.Page(League)+"/"+Uri.EscapeDataString(Id);
}
public sealed class TradeError(string message) : Exception(message);

public sealed class Trade : IDisposable
{
    const string Api = "https://www.pathofexile.com/api/trade2/";
    readonly bool recordTraffic;
    readonly HttpClient http;
    readonly SemaphoreSlim gate = new(1,1);
    readonly TimeProvider clock;
    DateTimeOffset blocked;
    public string WaitSource {get;private set;}="Trade";
    sealed record SearchPage(string Id,int Total,string[] Ids);
    readonly Dictionary<(string League,string Payload),(DateTimeOffset Until,SearchPage Value)> searches=new();
    readonly Dictionary<(string League,string Ids),(DateTimeOffset Until,Offer[] Value)> pages=new();
    TradeError Limited(DateTimeOffset until,Action<int>? report,CancellationToken token)
    {
        int seconds=(int)Math.Clamp(Math.Ceiling((until-clock.GetUtcNow()).TotalSeconds),1,int.MaxValue);
        report?.Invoke(seconds);
        token.ThrowIfCancellationRequested();
        var reason=ServerLimited ? "Server pause · "+WaitSource : "Local pacing";
        return new($"{reason} · retry after {until.ToLocalTime():HH:mm:ss}");
    }
    public Trade(HttpMessageHandler? handler = null, TimeProvider? time = null)
    {
        recordTraffic=handler==null;
        clock = time ?? TimeProvider.System;
        http = new HttpClient(handler ?? new HttpClientHandler
        {
            UseCookies = true, CookieContainer = new CookieContainer(), AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All
        }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 4_000_000 };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("OrbScope/0.6.44 (+https://github.com/germypan/germypan-Exiled-Exchange-2-GFN)");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    readonly Dictionary<HttpMethod,string> policies=new();
    // EE2 RateLimiter: reserve before dispatch, release each hit independently.
    // The search gate serializes changes, including replies to cancelled searches.
    sealed class Window(int capacity,int seconds)
    {
        readonly Queue<DateTimeOffset> expires=new();
        public int Capacity => capacity;
        public double Interval => (double)seconds/(capacity>=4 ? capacity-1 : capacity);
        public int Free(DateTimeOffset now)
        {
            while(expires.Count>0 && expires.Peek()<=now) expires.Dequeue();
            return capacity-expires.Count;
        }
        public DateTimeOffset Ready(DateTimeOffset now)
        {
            // Leave one slot for traffic not yet visible in the last response.
            int reserve=capacity>=4 ? 1 : 0;
            int needed=reserve-Free(now);
            return needed<0 ? now : expires.ElementAt(needed);
        }
        public void Reserve(DateTimeOffset now) => expires.Enqueue(now.AddSeconds(seconds));
        public void Sync(DateTimeOffset now,int used)
        {
            // Include traffic seen by the server but not by this process.
            int missing=Math.Min(used,capacity)-(capacity-Free(now));
            for(int i=0;i<missing;i++) Reserve(now);
        }
    }
    readonly Dictionary<string,Dictionary<(string,int),Window>> limits=new();
    Dictionary<(string,int),Window> Rules(HttpMethod method)
    {
        var key=policies.GetValueOrDefault(method,method.Method);
        if(!limits.TryGetValue(key,out var rules))
            limits[key]=rules=new(){[("initial",5)]=new Window(1,5)};
        return rules;
    }
    readonly Dictionary<HttpMethod,DateTimeOffset> nextRequest=new();
    double Interval(HttpMethod method) => Math.Max(method==HttpMethod.Post ? 3 : 0,
        Rules(method).Values.Max(w=>w.Interval));
    public int WaitSeconds(bool more=false)
    {
        var now=clock.GetUtcNow();
        var until=Ready(HttpMethod.Get,now);
        if(!more && Ready(HttpMethod.Post,now)>until) until=Ready(HttpMethod.Post,now);
        return (int)Math.Clamp(Math.Ceiling((until-now).TotalSeconds),0,int.MaxValue);
    }
    DateTimeOffset Ready(HttpMethod method,DateTimeOffset now) =>
        Rules(method).Values.Select(w=>w.Ready(now)).Append(blocked).Append(nextRequest.GetValueOrDefault(method)).Max();
    public bool ServerLimited => blocked>clock.GetUtcNow();
    void Observe(HttpMethod method,HttpResponseMessage response)
    {
        string Header(string name)=>response.Headers.TryGetValues(name,out var values)?string.Join(",",values):"";
        var policy=Header("X-Rate-Limit-Policy");
        if(policy.Length==0) policy=policies.GetValueOrDefault(method,method.Method);
        policies[method]=policy;
        var now=clock.GetUtcNow();
        var previous=Rules(method);
        var rejected=response.StatusCode==HttpStatusCode.TooManyRequests;
        var source=method==HttpMethod.Post ? "Search" : "Listings";
        var counters=new List<string>();
        var updated=new Dictionary<(string,int),Window>();
        foreach(var rule in Header("X-Rate-Limit-Rules").Split(',',StringSplitOptions.TrimEntries))
        {
            if(!Regex.IsMatch(rule,@"^[a-zA-Z0-9_-]{1,48}$")) continue;
            var name="X-Rate-Limit-"+rule;
            var states=Header(name+"-State").Split(',').Select(s=>s.Split(':')).ToArray();
            foreach(var spec in Header(name).Split(','))
            {
                var limit=spec.Split(':');
                if(limit.Length!=3 || !int.TryParse(limit[0],out int max) || max<=0 ||
                   !int.TryParse(limit[1],out int period) || period<=0 ||
                   max>100000 || period>int.MaxValue-2) continue;
                // Counters can arrive in a different order or be missing.
                var state=states.FirstOrDefault(row=>row.Length==3 && int.TryParse(row[1],out int window) && window==period);
                int used=1, penalty=0;
                if(state!=null && int.TryParse(state[0],out int hits) && hits>=0) used=hits;
                if(state!=null && int.TryParse(state[2],out int remaining) && remaining>0) penalty=remaining;
                counters.Add($"{rule} {used}/{max} in {period}s penalty={penalty}s");
                var key=(rule.ToLowerInvariant(),period);
                if(!previous.TryGetValue(key,out var bucket) || bucket.Capacity!=max)
                    bucket=new Window(max,period+2);
                // A rejected request reports existing traffic, not a new
                // burst at this instant. Preserve known reservations and
                // respect Retry-After and all active penalties below.
                if(penalty==0 && (!rejected || response.Headers.RetryAfter==null)) bucket.Sync(now,Math.Max(1,used));
                updated[key]=bucket;
                if(penalty>0 && now.AddSeconds(penalty+2d)>blocked)
                {
                    blocked=now.AddSeconds(penalty+2d);
                    WaitSource=source+" · "+rule;
                }
            }
        }
        if(updated.Count>0) limits[policy]=updated;
        else if(!rejected) foreach(var bucket in previous.Values) bucket.Sync(now,1);
        if(!rejected) nextRequest[method]=now.AddSeconds(Interval(method));
        if(recordTraffic)
        {
            // Exclude URLs, item data, account identifiers, cookies and response bodies.
            try
            {
                var dir=Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbScope"));
                var path=Path.Combine(dir.FullName,"trade-limits.log");
                if(new FileInfo(path) is {Exists:true,Length:>131072}) File.Move(path,path+".old",true);
                var retry=response.Headers.RetryAfter?.ToString()??"-";
                File.AppendAllText(path,$"{now:O} {source} HTTP {(int)response.StatusCode} {string.Join("; ",counters)} retry={retry} spacing={Interval(method):F2}s{Environment.NewLine}");
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or NotSupportedException) {}
        }
    }

    async Task<JsonDocument> Send(HttpMethod method,string url,string? payload,CancellationToken token,Action<int>? countdown)
    {
        var moment=clock.GetUtcNow();
        var until=Ready(method,moment);
        if(method==HttpMethod.Post && Ready(HttpMethod.Get,moment)>until)
            until=Ready(HttpMethod.Get,moment);
        // EE2 preflight: do not queue stale requests for later dispatch.
        if(ServerLimited || until-moment>=TimeSpan.FromMilliseconds(1500))
            throw Limited(until,countdown,token);
        if(until>moment) await Task.Delay(until-moment,clock,token);
        token.ThrowIfCancellationRequested();
            using var request=new HttpRequestMessage(method,url);
            if(payload!=null) request.Content=new StringContent(payload,Encoding.UTF8,"application/json");
            token.ThrowIfCancellationRequested();
            foreach(var bucket in Rules(method).Values) bucket.Reserve(clock.GetUtcNow());
            nextRequest[method]=clock.GetUtcNow().AddSeconds(Interval(method));
            using var response=await http.SendAsync(request,token);
            Observe(method,response);
            if(response.StatusCode!=HttpStatusCode.TooManyRequests) return await Decode(response,token);
            var now=clock.GetUtcNow();
            var delay=response.Headers.RetryAfter?.Delta ?? response.Headers.RetryAfter?.Date-now ?? TimeSpan.FromMinutes(1);
            var retry=now.AddSeconds(Math.Max(5,delay.TotalSeconds)+1);
            if(retry>blocked)
            {
                blocked=retry;
                WaitSource=(method==HttpMethod.Post ? "Search" : "Listings")+
                    (response.Headers.RetryAfter==null ? " · HTTP 429 fallback" : " · Retry-After");
            }
            throw Limited(blocked,countdown,token);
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
            foreach(var key in searches.Where(p=>p.Value.Until<=now).Select(p=>p.Key).ToArray()) searches.Remove(key);
            foreach(var key in pages.Where(p=>p.Value.Until<=now).Select(p=>p.Key).ToArray()) pages.Remove(key);
            var reused=searches.TryGetValue((league,payload),out var cached);
            if(!reused)
            {
                using var search=await Send(HttpMethod.Post,Api+"search/poe2/"+Uri.EscapeDataString(league),payload,token,countdown);
                var root=search.RootElement;
                var page=new SearchPage(Id(root.GetProperty("id"),4096),root.GetProperty("total").GetInt32(),
                    root.GetProperty("result").EnumerateArray().Take(100).Select(x=>Id(x)).Distinct().ToArray());
                searches[(league,payload)]=cached=(clock.GetUtcNow().AddMinutes(5),page);
            }
            var (id,total,ids)=cached.Value;
            return await LoadBatch(new Listings(league,id,total,[]){Remaining=ids,FromCache=reused},token,countdown);
        }
        finally { gate.Release(); }
    }

    public async Task<Listings> More(Listings previous,CancellationToken token)
    {
        if(!previous.HasMore) return previous;
        await gate.WaitAsync(token);
        try { return await LoadBatch(previous,token,null); }
        finally { gate.Release(); }
    }

    async Task<Listings> LoadBatch(Listings previous,CancellationToken token,Action<int>? countdown)
    {
        if(!previous.HasMore) return previous;
        var list=string.Join(',',previous.Remaining.Take(10));
        var key=(previous.League,list);
        bool cached=pages.TryGetValue(key,out var chunk) && chunk.Until>clock.GetUtcNow();
        if(!cached)
        {
            using var results=await Send(HttpMethod.Get,Api+"fetch/"+list+"?query="+previous.Id+"&realm=poe2",
                null,token,countdown);
            pages[key]=chunk=(clock.GetUtcNow().AddMinutes(5),ReadOffers(results));
        }
        return previous with {
            Offers=[..previous.Offers,..chunk.Value],
            Remaining=previous.Remaining.Skip(10).ToArray(),
            FromCache=previous.FromCache || cached
        };
    }

    static Offer[] ReadOffers(JsonDocument results)
    {
            var offers=new List<Offer>();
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
            return offers.ToArray();
    }
    public void Dispose() => http.Dispose();
}
