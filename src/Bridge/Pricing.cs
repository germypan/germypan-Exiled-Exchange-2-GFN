using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Gfn;

public sealed record PriceEstimate(string Currency,int Sellers,int Excluded,decimal Minimum,decimal Median,decimal Quick,decimal Normal)
{
    public string Summary(string label)=>$"Min {Minimum:0.########}   ·   Median {Median:0.########}   ·   Quick {Quick:0.########}   ·   Recommended {Normal:0.########} {label}   ·   {Sellers} sellers";
    public static PriceEstimate? For(IEnumerable<Offer> offers,string currency)
    {
        var rows=offers.Where(o=>o.Currency==currency && o.Amount>0 && !string.IsNullOrWhiteSpace(o.Seller))
            .GroupBy(o=>o.Seller.Trim(),StringComparer.OrdinalIgnoreCase).Select(g=>g.Min(o=>o.Amount)).Order().ToArray();
        if(rows.Length<5) return null;
        static decimal Middle(decimal[] a)=>a.Length%2==1?a[a.Length/2]:a[a.Length/2-1]/2+a[a.Length/2]/2;
        var center=Middle(rows);
        var clean=rows.Where(v=>v>=center/3 && v/3<=center).ToArray();
        if(clean.Length<4) return null;
        var median=Middle(clean);
        // Use actual asking prices. Lower quartile for a fast sale and the
        // highest observed ask no higher than the median for a normal sale.
        return new(currency,clean.Length,rows.Length-clean.Length,clean[0],median,
            clean[(clean.Length-1)/4],clean[(clean.Length-1)/2]);
    }
    public static PriceEstimate? Best(IEnumerable<Offer> offers)=>offers.GroupBy(o=>o.Currency)
        .Select(g=>For(g,g.Key)).OfType<PriceEstimate>().OrderByDescending(p=>p.Sellers).FirstOrDefault();
}

public static class PriceSearch
{
    // Match one unambiguous active filter only. Keep type, sockets, level,
    // implicit stats, special groups and all unrelated query fields intact.
    static Dictionary<int,JsonObject> Targets(Query q,JsonNode root)
    {
        var result=new Dictionary<int,JsonObject>();
        if(root["query"]?["stats"] is not JsonArray groups) return result;
        var active=groups.OfType<JsonObject>().Where(g=>g["type"]?.ToString()=="and")
            .SelectMany(g=>(g["filters"] as JsonArray)?.OfType<JsonObject>()??Enumerable.Empty<JsonObject>())
            .Where(s=>s["disabled"]?.ToString()!="true").ToList();
        foreach(var m in q.Mods.Where(m=>m.Enabled && m.TradeId!=null && m.Tag is "explicit" or "pseudo" or "fractured" or "desecrated" or "crafted"))
        {
            var match=active.Where(f=>f["id"]?.ToString()==m.TradeId).ToArray();
            if(match.Length==1 && q.Mods.Count(x=>x.Enabled && x.TradeId==m.TradeId)==1) result[m.Index]=match[0];
        }
        return result;
    }
    public static Mod[] Comparable(Query q)
    {
        if(q.Body.ValueKind!=JsonValueKind.Object) return [];
        var targets=Targets(q,JsonNode.Parse(q.Body.GetRawText())!);
        return q.Mods.Where(m=>targets.ContainsKey(m.Index)).ToArray();
    }
    static Query Changed(Query q,JsonNode root,Mod[] mods)=>q with {Body=JsonSerializer.SerializeToElement(root),Mods=mods};
    public static Query? Without(Query q,int index)
    {
        var root=JsonNode.Parse(q.Body.GetRawText())!;
        if(!Targets(q,root).TryGetValue(index,out var filter) || filter.Parent is not JsonArray array) return null;
        array.Remove(filter);
        return Changed(q,root,q.Mods.Select(m=>m.Index==index?m with {Enabled=false}:m).ToArray());
    }
    public static IEnumerable<(Query Query,string Reason)> Broaden(Query q)
    {
        if(q.Body.ValueKind!=JsonValueKind.Object || q.Mods.Length==0) yield break;
        var root=JsonNode.Parse(q.Body.GetRawText())!;
        var targets=Targets(q,root);
        if(targets.Count==0) yield break;
        var edits=new Dictionary<int,decimal>();
        foreach(var (index,filter) in targets)
        {
            if(filter["value"] is not JsonObject value || value["option"]!=null || value["min"] is not JsonValue min ||
               !min.TryGetValue<decimal>(out var n) || n<=1) continue;
            var threshold=decimal.Floor(n*.9m*(n%1==0?1:100))/(n%1==0?1:100);
            if(threshold>0 && threshold<n){ value["min"]=threshold; edits[index]=threshold; }
        }
        var reason="";
        if(edits.Count>0)
        {
            q=Changed(q,root,q.Mods.Select(m=>edits.TryGetValue(m.Index,out var n)?
                m with {Min=n.ToString(CultureInfo.InvariantCulture)}:m).ToArray());
            reason="Lowered "+edits.Count+" minimum(s)";
            yield return (q,reason);
        }
        var removable=q.Mods.Where(m=>targets.ContainsKey(m.Index) && m.Tiers?.Contains("T1")!=true &&
            targets[m.Index]["value"]?["option"]==null && targets[m.Index]["value"]?["max"]==null)
            .OrderByDescending(m=>int.TryParse(m.Tiers?.TrimStart('T'),out var t)?t:0)
            .ThenByDescending(m=>m.Index).FirstOrDefault();
        if(removable!=null && (targets.Count>1 || root["query"]?["name"]!=null || root["query"]?["type"]!=null) &&
           Without(q,removable.Index) is {} wider)
            yield return (wider,(reason==""?"":reason+" · ")+"Removed "+removable.Name);
    }
}
