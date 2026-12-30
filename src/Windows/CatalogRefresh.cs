using System.Text.Json;

namespace Gfn;

internal static class CatalogRefresh
{
    const string FileName="trade-update.json";
    const string Feed="https://raw.githubusercontent.com/germypan/germypan-Exiled-Exchange-2-GFN/main/engine/trade-catalog.json";
    internal record Data(CatalogItem[] Items,string[] Runes,string[] Commodities,string[] Fragments);
    static readonly Data BuiltIn=new(TradeCatalog.Items,TradeCatalog.Runes.ToArray(),TradeCatalog.Commodities.ToArray(),TradeCatalog.Fragments.ToArray());
    internal static volatile Data? Extra;
    internal static string Status="Built-in catalog";
    static bool Name(string? s)=>!string.IsNullOrWhiteSpace(s) && s.Length<=180 && !s.Any(char.IsControl);
    internal static bool Valid(Data? d)=>d is {Items.Length:>=4000 and <=30000,Runes.Length:>0 and <5000,Commodities.Length:>0 and <20000,Fragments.Length:>=35 and <5000}
        && d.Items.All(i=>i!=null && Name(i.Type) && Name(i.Category) && (i.Name==null || Name(i.Name)) && (i.Disc==null || Name(i.Disc)))
        && d.Runes.Concat(d.Fragments).Concat(d.Commodities).All(Name);
    static void Apply(Data d)
    {
        var add=new Data(d.Items.Except(BuiltIn.Items).ToArray(),d.Runes.Except(BuiltIn.Runes).ToArray(),
            d.Commodities.Except(BuiltIn.Commodities).ToArray(),d.Fragments.Except(BuiltIn.Fragments).ToArray());
        TradeCatalog.Extend(d.Items,d.Runes,d.Commodities,d.Fragments);
        if(add.Items.Length+add.Runes.Length+add.Commodities.Length+add.Fragments.Length>0) Extra=add;
        Status=$"Catalog · {TradeCatalog.Items.Length:N0} items";
    }
    static bool running;
    internal static async Task Refresh(bool force=false)
    {
        if(running) return;
        running=true;
        try
        {
            var cached=await Task.Run(()=>LocalData.Load<Data>(FileName));
            if(Valid(cached))
            {
                Apply(cached!);
                if(!force && DateTime.UtcNow-File.GetLastWriteTimeUtc(Path.Combine(LocalData.Root,FileName))<TimeSpan.FromDays(1)) return;
            }
            using var client=new HttpClient {Timeout=TimeSpan.FromSeconds(15),MaxResponseContentBufferSize=8_000_000};
            var json=await client.GetStringAsync(Feed);
            var fresh=await Task.Run(()=>JsonSerializer.Deserialize<Data>(json,new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            if(!Valid(fresh)) throw new InvalidDataException();
            var merged=cached==null || !Valid(cached)?fresh!:new Data(cached.Items.Union(fresh!.Items).ToArray(),
                cached.Runes.Union(fresh.Runes).ToArray(),cached.Commodities.Union(fresh.Commodities).ToArray(),cached.Fragments.Union(fresh.Fragments).ToArray());
            if(!Valid(merged)) throw new InvalidDataException();
            Apply(merged);
            await Task.Run(()=>LocalData.Save(FileName,merged));
        }
        catch(Exception ex) when(ex is HttpRequestException or TaskCanceledException or IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
        { Status="Catalog offline · local data"; }
        finally {running=false;}
    }
}
