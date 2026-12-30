using System.Text.Json;

namespace Gfn;

public sealed record CatalogItem(string Category,string Type,string? Name=null,string? Disc=null)
{
    public string Label => (Name==null ? Type : Name+" · "+Type)+(Disc==null ? "" : $" ({Disc})");
    public Query Search()
    {
        object Option(string value) => Disc==null ? value : new {option=value,discriminator=Disc};
        var fields=new Dictionary<string,object> {
            ["status"]=new {option="any"},["type"]=Option(Type),
            ["stats"]=new[]{new {type="and",filters=Array.Empty<object>()}}
        };
        if(Name!=null) fields["name"]=Option(Name);
        return new(JsonSerializer.SerializeToElement(new {query=fields,sort=new {price="asc"}}),[],null,0,Listing:"any");
    }
}

public static class TradeCatalog
{
    public static CatalogItem[] Items { get; private set; }
    public static HashSet<string> Fragments { get; private set; }
    public static HashSet<string> Commodities { get; private set; }
    public static HashSet<string> Runes { get; private set; }
    public static void Extend(CatalogItem[] items,string[] runes,string[] commodities,string[] fragments)
    {
        Items=Items.Union(items).ToArray();
        Runes=new(Runes.Concat(runes),StringComparer.OrdinalIgnoreCase);
        Commodities=new(Commodities.Concat(commodities),StringComparer.OrdinalIgnoreCase);
        Fragments=new(Fragments.Concat(fragments),StringComparer.OrdinalIgnoreCase);
    }
    static TradeCatalog()
    {
        using var stream=typeof(TradeCatalog).Assembly.GetManifestResourceStream("OrbScope.catalog.json")!;
        using var data=JsonDocument.Parse(stream);
        Items=data.RootElement.GetProperty("items").Deserialize<CatalogItem[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Runes=new(data.RootElement.GetProperty("runes").Deserialize<string[]>()!,StringComparer.OrdinalIgnoreCase);
        Commodities=new(data.RootElement.GetProperty("commodities").Deserialize<string[]>()!,StringComparer.OrdinalIgnoreCase);
        Fragments=new(data.RootElement.GetProperty("fragments").Deserialize<string[]>()!,StringComparer.OrdinalIgnoreCase);
    }
}
