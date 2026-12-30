using System.Collections.Concurrent;
using System.Net;
using System.Text;
using SkiaSharp;

namespace Gfn.Icons;
public record Catalog(string League, DateTimeOffset Updated, Icon[] Icons, int Missing, string[] Failed, Quote[] Entries)
{
    public Quote[] Lookup(string name) => Entries
        .Where(q => string.Equals(q.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
}
public sealed class Source : IDisposable
{
    readonly HttpClient http = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.All
    })
    { Timeout = TimeSpan.FromSeconds(18) };
    readonly ConcurrentDictionary<Uri, SKColor[]> cached = new();
    public Source() => http.DefaultRequestHeaders.UserAgent.ParseAdd("OrbScope/0.6.45 (+https://github.com/germypan/germypan-Exiled-Exchange-2-GFN)");

    async Task<byte[]> Get(Uri uri, int limit, CancellationToken cancel)
    {
        // ResponseHeadersRead stops the HTTP timeout when the headers arrive.
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        deadline.CancelAfter(http.Timeout);
        cancel=deadline.Token;
        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancel);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException();
        using var stream = await response.Content.ReadAsStreamAsync(cancel);
        using var output = new MemoryStream();
        var buffer = new byte[8192];
        int n;
        while ((n = await stream.ReadAsync(buffer, cancel)) > 0)
        {
            if (output.Length + n > limit) throw new InvalidDataException();
            output.Write(buffer, 0, n);
        }
        return output.ToArray();
    }
    Task<byte[]> Json(string path, CancellationToken cancel) => Get(new Uri(Market.Root + path), 2_000_000, cancel);
    public async Task<string[]> GetLeagues(CancellationToken cancel) =>
        Market.Leagues(Encoding.UTF8.GetString(await Json("data/index-state", cancel)));

    public Task<byte[]> IconBytes(Uri uri,CancellationToken token) =>
        Market.Allowed(uri) ? Get(uri,512_000,token) : throw new InvalidDataException("Invalid icon URL");

    public async Task<Catalog> CurrencyOnly(string league,CancellationToken token,bool fragments=false)
    {
        var path="economy/exchange/current/overview?league="+Uri.EscapeDataString(league)+"&type="+(fragments?"Fragments":"Currency");
        var entries=Market.Parse(Encoding.UTF8.GetString(await Json(path,token)));
        return new(league,DateTimeOffset.UtcNow,[],0,[],entries.ToArray());
    }

    public async Task<ExchangeHistory> History(string league,string category,CancellationToken token)
    {
        if(!Market.Categories.Contains(category) || string.IsNullOrWhiteSpace(league)) throw new InvalidDataException();
        var path="economy/exchange/current/overview?league="+Uri.EscapeDataString(league)+"&type="+category;
        var json=await Json(path,token).ConfigureAwait(false);
        return ExchangeHistory.Parse(json);
    }

    public async Task<Catalog> Fetch(string league, IProgress<string> progress, CancellationToken token, bool loadIcons = true)
    {
        var entries = new List<Quote>();
        var failed = new List<string>();
        foreach (var category in Market.Categories)
        {
            token.ThrowIfCancellationRequested();
            progress.Report("Lettura prezzi: " + category);
            try
            {
                var path = "economy/exchange/current/overview?league=" + Uri.EscapeDataString(league) + "&type=" + category;
                var quotes = Market.Parse(Encoding.UTF8.GetString(await Json(path, token)));
                if (quotes.Count == 0) failed.Add(category);
                entries.AddRange(quotes);
            }
            catch (Exception) when (!token.IsCancellationRequested) { failed.Add(category); }
        }
        if (entries.Count == 0) throw new InvalidDataException("Nessun dato per questa lega.");
        if (!loadIcons) return new(league, DateTimeOffset.Now, [], 0, failed.ToArray(), entries.ToArray());
        var icons = new ConcurrentBag<Icon>(Bundled(entries));
        var included=icons.SelectMany(i=>i.Entries).Select(q=>q.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var groups = entries.Where(q=>!included.Contains(q.Name)).GroupBy(q => q.Icon).ToArray();
        if (groups.Length > 1200) throw new InvalidDataException("Catalogo troppo grande.");
        int bundled=icons.Count;
        int completed = 0;
        await Parallel.ForEachAsync(groups, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = token },
            async (group, ct) =>
            {
                try
                {
                    if (!cached.TryGetValue(group.Key, out var pixels))
                    {
                        pixels = Icon.Decode(await Get(group.Key, 512_000, ct));
                        if (cached.Count < 1200) cached.TryAdd(group.Key, pixels);
                    }
                    icons.Add(new Icon(pixels, group.ToArray()));
                }
                catch (Exception) when (!ct.IsCancellationRequested) { }
                int n = Interlocked.Increment(ref completed);
                if (n % 10 == 0) progress.Report($"Icone: {n} / {groups.Length}");
            });
        if (icons.IsEmpty) throw new InvalidDataException("Nessuna icona caricata.");
        return new(league, DateTimeOffset.Now, icons.ToArray(), groups.Length + bundled - icons.Count, failed.ToArray(), entries.ToArray());
    }
    // The vendor reuses sprites across tiers. Keep every possible name and
    // never transfer the price of an active tier to an unquoted one.
    static readonly Lazy<(string[] Names,Uri Url,SKColor[] Pixels)[]> templates=new(()=>
    {
        using var stream=typeof(Source).Assembly.GetManifestResourceStream("OrbScope.exchange.json")!;
        using var data=System.Text.Json.JsonDocument.Parse(stream);
        return data.RootElement.EnumerateArray().Select(row=>(
            row.GetProperty("names").EnumerateArray().Select(n=>n.GetString()!).ToArray(),
            new Uri(row.GetProperty("url").GetString()!),
            System.Runtime.InteropServices.MemoryMarshal.Cast<byte,SKColor>(row.GetProperty("pixels").GetBytesFromBase64().AsSpan()).ToArray()
        )).ToArray();
    });

    public static Icon[] Bundled(List<Quote> entries)
    {
        var index=entries.ToLookup(q=>q.Name,StringComparer.OrdinalIgnoreCase);
        var result=new List<Icon>();
        foreach(var (names,url,pixels) in templates.Value)
        {
            var choices=new List<Quote>();
            foreach(var name in names)
            {
                if(index.Contains(name)) choices.AddRange(index[name]);
                else
                {
                    var unknown=new Quote(name,url,new());
                    entries.Add(unknown);
                    choices.Add(unknown);
                }
            }
            result.Add(new Icon(pixels,choices.ToArray()));
        }
        return result.ToArray();
    }

    public void Dispose() => http.Dispose();
}
