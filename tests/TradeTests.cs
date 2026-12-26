using System.Net;
using System.Text.Json;
using Gfn;

public sealed class TradeTests : HttpMessageHandler
{
    int requests;
    static readonly string QueryId = "H4sI" + new string('Z',290);
    string search = """{"total":2,"id":"Search123","result":["abc","def"]}""".Replace("Search123",QueryId);
    string results = """{"result":[{"listing":{"price":{"amount":1.5,"currency":"divine"},"account":{"name":"seller"}},"item":{"name":"Ring","typeLine":"Ruby Ring"}},{"gone":true},null,{"listing":{}},{"listing":{"price":{"amount":0,"currency":"exalted"}}}]}""";
    HttpStatusCode status = HttpStatusCode.OK;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken token)
    {
        requests++;
        if (req.RequestUri!.Host != "www.pathofexile.com" || req.Headers.Contains("Cookie")) throw new Exception("Destinazione");
        if (req.Method == HttpMethod.Post)
        {
            if (req.RequestUri.AbsolutePath != "/api/trade2/search/poe2/Test%20League" ||
                await req.Content!.ReadAsStringAsync(token) != """{"query":{"type":"Ruby Ring"}}""") throw new Exception("Query");
            return new(status) { Content = new StringContent(search) };
        }
        if (req.RequestUri.PathAndQuery != "/api/trade2/fetch/abc,def?query=" + QueryId + "&realm=poe2") throw new Exception("Fetch");
        return new(status) { Content = new StringContent(results) };
    }

    public static async Task Run(Action<bool,string> check)
    {
        var query = new Query(JsonSerializer.Deserialize<JsonElement>("""{"query":{"type":"Ruby Ring"}}"""),[],null,0);
        var mock = new TradeTests();
        using var trade = new Trade(mock);
        var found = await trade.Search("Test League",query,default);
        check(mock.requests==2 && found.Total==2 && found.Offers.Length==1,"trade: solo annunci disponibili con prezzo");
        check(found.Offers[0]==new Offer(1.5m,"divine","seller","Ring Ruby Ring"),"trade: valuta, decimali, venditore");
        check(found.Link=="https://www.pathofexile.com/trade2/search/poe2/Test%20League/" + QueryId,"trade: link con lega");
        var filters=query with { Body=JsonSerializer.Deserialize<JsonElement>("""{"query":{"name":"A & B #1","stats":[{"type":"and","filters":[{"id":"explicit.stat_1","value":{"min":51,"max":62}}]}]},"sort":{"price":"asc"}}""") };
        var url=Trade.FilterLink("Test League",filters);
        check(url.StartsWith("https://www.pathofexile.com/trade2/search/poe2/Test%20League?q=") &&
            Uri.UnescapeDataString(new Uri(url).Query[3..])==filters.Body.GetRawText(),"trade: link con filtri, limiti e ordinamento");
        var dated=new TradeTests();
        dated.results=dated.results.Replace("\"account\":","\"indexed\":\"2026-02-01T10:00:00Z\",\"account\":");
        using var datedTrade=new Trade(dated);
        var offer=(await datedTrade.Search("Test League",query,default)).Offers.Single();
        var now=new DateTimeOffset(2026,2,1,10,0,0,TimeSpan.Zero);
        check(offer.Listed(now)=="Just now" && offer.Listed(now.AddMinutes(17))=="17 min ago" &&
            offer.Listed(now.AddHours(3))=="3 h ago" && offer.Listed(now.AddDays(2))=="2 d ago" &&
            found.Offers[0].Listed(now)=="—","trade: età annuncio e data mancante");
        try { await trade.Search("Test League",query,new CancellationToken(true)); throw new Exception(); }
        catch (OperationCanceledException) { check(mock.requests==2,"trade: annullamento senza nuove richieste"); }
        var empty = new TradeTests { search = """{"total":0,"id":"None","result":[]}""" };
        using var noOffers = new Trade(empty);
        check((await noOffers.Search("Test League",query,default)).Offers.Length==0 && empty.requests==1,"trade: nessun fetch a vuoto");
        var longId = new TradeTests { search = $$"""{"total":1,"id":"{{new string('x',4097)}}","result":["abc"]}""" };
        using var tooLong = new Trade(longId);
        try { await tooLong.Search("Test League",query,default); throw new Exception(); }
        catch (InvalidDataException) { check(longId.requests==1,"trade: ID oltre il limite"); }
        var bad = new TradeTests { search = """{"total":1,"id":"../../","result":["abc"]}""" };
        using var invalid = new Trade(bad);
        try { await invalid.Search("Test League",query,default); throw new Exception(); }
        catch (InvalidDataException) { check(bad.requests==1,"trade: ID non valido"); }
        var limit = new TradeTests {status=HttpStatusCode.TooManyRequests};
        using var limited = new Trade(limit);
        for (int i=0;i<2;i++)
            try { await limited.Search("Test League",query,default); throw new Exception(); }
            catch (TradeError) { check(limit.requests==1,"trade: blocco temporaneo dopo 429"); }
    }
}
