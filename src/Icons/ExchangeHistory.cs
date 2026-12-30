using System.Text.Json;

namespace Gfn.Icons;

public sealed class ExchangeHistory
{
    public sealed record Asset(string Id,string Name)
    {
        public override string ToString()=>Name;
    }
    readonly Dictionary<string,decimal?[]> series=new(StringComparer.Ordinal);
    public Asset[] Assets {get;private set;}=[];
    public DateTimeOffset Loaded {get;}=DateTimeOffset.UtcNow;
    public string Primary {get;private set;}="";
    const int Count=7;
    // The API publishes cumulative percentage changes, not absolute prices.
    // Normalize each day's index against the latest index before conversion.
    public static ExchangeHistory Parse(byte[] bytes)
    {
        using var doc=JsonDocument.Parse(bytes);
        var root=doc.RootElement;
        var core=root.GetProperty("core");
        var book=new ExchangeHistory {Primary=core.GetProperty("primary").GetString()??""};
        if(!Market.Units.Contains(book.Primary)) throw new InvalidDataException();
        foreach(var line in root.GetProperty("lines").EnumerateArray())
        {
            if(line.GetProperty("id").GetString() is not string id ||
                !line.TryGetProperty("primaryValue",out var p) || p.ValueKind!=JsonValueKind.Number ||
                !p.TryGetDecimal(out var price) || price is <=0 or >1e12m) continue;
            var points=new decimal?[Count];
            if(line.TryGetProperty("sparkline",out var spark) && spark.ValueKind==JsonValueKind.Object &&
                spark.TryGetProperty("data",out var data) && data.ValueKind==JsonValueKind.Array &&
                spark.TryGetProperty("totalChange",out var total) && total.ValueKind==JsonValueKind.Number &&
                total.TryGetDecimal(out var change) && change is >=-99.9999m and <1e9m)
            {
                int i=Count-data.GetArrayLength();
                foreach(var pct in data.EnumerateArray())
                {
                    if(i>=0 && pct.ValueKind==JsonValueKind.Number && pct.TryGetDecimal(out var d) && d is >-100m and <1e9m)
                        points[i]=price*(100m+d)/(100m+change);
                    i++;
                }
            }
            points[^1]=price;
            book.series[id]=points;
        }
        book.series[book.Primary]=Enumerable.Repeat<decimal?>(1m,Count).ToArray();
        if(core.TryGetProperty("rates",out var rates))
            foreach(var u in Market.Units)
                if(!book.series.ContainsKey(u) && rates.TryGetProperty(u,out var r) && r.ValueKind==JsonValueKind.Number &&
                    r.TryGetDecimal(out var rate) && rate is >=.000000000001m and <1e9m)
                    book.series[u]=[null,null,null,null,null,null,1m/rate];
        book.Assets=root.GetProperty("items").EnumerateArray().Concat(core.GetProperty("items").EnumerateArray())
            .Select(i=>new Asset(i.GetProperty("id").GetString()??"",i.GetProperty("name").GetString()??""))
            .Where(a=>a.Name.Length is >0 and <=120 && book.series.ContainsKey(a.Id))
            .DistinctBy(a=>a.Id).OrderBy(a=>a.Name,StringComparer.OrdinalIgnoreCase).ToArray();
        return book;
    }

    public decimal?[] Prices(string id,string unit,ExchangeHistory? reference=null)
    {
        var result=new decimal?[Count];
        if(!series.TryGetValue(id,out var asset)) return result;
        series.TryGetValue(unit,out var basis);
        if(reference?.Primary==Primary && reference.series.TryGetValue(unit,out var historical) &&
            (basis==null || basis.Take(Count-1).All(v=>v==null))) basis=historical;
        if(basis==null) return result;
        for(int i=0;i<Count;i++)
            if(asset[i] is decimal a && basis[i] is decimal b && b>0)
                try {result[i]=a/b;} catch(OverflowException) { /* unavailable */ }
        return result;
    }
}
