using SkiaSharp;
using Gfn.Icons;

public static class IconTests
{
    public static void ScanFile(string directory, string image)
    {
        var entries = Directory.EnumerateFiles(directory, "*.json").Where(f => !f.EndsWith("leagues.json") && !f.EndsWith("skia.json")).SelectMany(f => Market.Parse(File.ReadAllText(f))).ToList();
        var icons = entries.GroupBy(q => q.Icon).Select(group => { try { return new Icon(Icon.Decode(File.ReadAllBytes(Path.Combine(directory, "icons", group.Key.AbsolutePath.Split('/').Last()))), group.ToArray()); } catch { return null; } }).OfType<Icon>().ToArray(); Console.WriteLine(icons.Length);
        using var frame = SKBitmap.Decode(image);
        var scan = Scanner.Scan(frame, icons);
        Console.WriteLine($"{scan.Grids} grids, {scan.Hits.Length} hits");
        foreach (var hit in scan.Hits) Console.WriteLine($"{hit.X},{hit.Y} {hit.Score:0.00} {string.Join(" | ", hit.Quotes.Select(q => q.Name))} {Market.Display(hit.Quotes, "exalted")}");
    }

    public static void Run(Action<bool, string> check)
    {
        const string data = """
        {"core":{"primary":"divine","rates":{"exalted":300,"chaos":24}},
         "items":[{"id":"a","name":"A","image":"https://assets.poe.ninja/poe2/items/a.webp"},
                  {"id":"b","name":"B","image":"https://assets.poe.ninja/poe2/items/b.webp"},
                  {"id":"c","name":"C","image":"https://assets.poe.ninja/poe2/items/a.webp"},
                  {"id":"d","name":"D","image":"https://example.com/poe2/items/d.webp"}],
         "lines":[{"id":"a","primaryValue":0.125},{"id":"b","primaryValue":0},{"id":"c","primaryValue":0.25}]}
        """;
        var entries = Market.Parse(data);
        check(Market.Label("Divine Orb")=="Div" && Market.Label("exalted")=="Ex" &&
            Market.Label("chaos")=="C" && Market.Label("unknown")=="unknown","short currency labels");
        var pile=new Hit(5,5,64,1,[entries[0]],5);
        check(Market.Badge(pile,"divine")=="0,625 Div" && Market.Summary([pile],"divine").Contains("0,625 Div"),"Div badge and total");
        var unread=pile with {Count=null};
        var ambiguous=pile with {Quotes=[entries[0],entries[2]]};
        check(Market.Badge(pile,"chaos")=="15 C" && Market.Badge(pile,"exalted")=="187,5 Ex","stack prices recalculate with F6");
        check(Market.Badge(unread,"chaos")=="3 C/u" && Market.StackValue(ambiguous,"chaos")==null,"unknown stacks are unit prices only");
        check(Market.Summary([pile,unread,ambiguous],"chaos").StartsWith("Subtotal · 1/3 stacks    15 C"),"exclude unverified stacks");
        check(Market.Summary([pile,pile],"chaos").StartsWith("Total · 2/2 stacks    30 C"),"include repeated stacks");
        check(entries.Count == 3, "solo CDN previsto");
        check(Market.Display([entries[0]], "exalted") == "37,5 Ex", "cambio Ex");
        check(Market.Display([entries[0]], "chaos") == "3 C", "cambio Chaos");
        check(Market.Display([entries[0]], "divine") == "0,125 Div", "prezzo base");
        check(Market.Display([entries[1]], "exalted") == "—", "nessun prezzo inventato");
        check(Market.Display([entries[0], entries[2]], "chaos") == "3–6 C ?", "icona ambigua");
        check(!Market.Allowed(new Uri("http://assets.poe.ninja/poe2/items/a.webp")), "HTTPS obbligatorio");
        check(Market.Leagues("""{"economyLeagues":[{"name":"Test"},{"name":"Test"},{"name":"Private","isPrivate":true}]}""").SequenceEqual(["Test"]), "selezione leghe");
        using var tile = new SKBitmap(16, 16);
        using var tc = new SKCanvas(tile);
        tc.Clear(new SKColor(5, 5, 50));
        using var paint = new SKPaint { Color = SKColors.Orange };
        tc.DrawCircle(8, 8, 6, paint);
        paint.Color = SKColors.DarkRed;
        tc.DrawRect(5, 5, 4, 8, paint);
        paint.Color = SKColors.Aqua;
        tc.DrawRect(9, 4, 3, 7, paint);
        var icon = new Icon(tile.Pixels, [entries[0]]);
        var patch = tile.Pixels;
        patch[0] = SKColors.White;
        check(icon.Score(patch) > .99, "maschera della quantità");
        Array.Fill(patch,SKColors.Black,160,96);
        check(icon.Score(patch,true)>.99,"icona con parte inferiore coperta dal prezzo");
        check(icon.Score(new SKColor[256]) == 0, "cella vuota");
        using var image = new SKBitmap(1280, 1080);
        using var canvas = new SKCanvas(image);
        canvas.Clear(SKColors.Black);
        paint.Color = SKColors.Gray; paint.StrokeWidth = 2;
        for (int i = 0; i <= 12; i++) canvas.DrawLine(500 + 54 * i, 400, 500 + 54 * i, 670, paint);
        for (int i = 0; i <= 5; i++) canvas.DrawLine(500, 400 + 54 * i, 1148, 400 + 54 * i, paint);
        check(Scanner.Scan(image, []).Grids > 0, "riconoscimento griglia prima di scaricare le icone");
        check(Scanner.Scan(image, [icon]).Hits.Length == 0, "griglia vuota");
        canvas.DrawBitmap(tile, new SKRect(608, 454, 662, 508));
        var result = Scanner.Scan(image, [icon]);
        check(result.Hits.Length == 1 && Math.Abs(result.Hits[0].X - 608) < 6 && Math.Abs(result.Hits[0].Y - 454) < 6, "una cella, una quotazione");
        canvas.Clear(SKColors.Black);
        canvas.DrawBitmap(tile,new SKRect(100,100,154,154));
        var isolated=Scanner.Scan(image,[icon]);
        check(isolated.Hits.Length==1 && Math.Abs(isolated.Hits[0].X-100)<5,"casella isolata nella scheda valuta");
    }
}
