using System.Net;
using System.Text.Json;
using Gfn;

public sealed class TradeTests : HttpMessageHandler
{
    int requests;
    sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now=DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    bool pages, busyFetch, sameSeller, alternate;
    bool longWindow,nearLimit,series;
    int retrySeconds=5;
    bool throttleOnce, sharedLimit, fetchLimit;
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
                !alternate && await req.Content!.ReadAsStringAsync(token) != """{"query":{"type":"Ruby Ring"}}""") throw new Exception("Query");
            if(throttleOnce && requests==1)
            {
                var response=new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                if(longWindow){
                    response.Headers.Add("X-Rate-Limit-Rules","ip");
                    response.Headers.Add("X-Rate-Limit-Ip","100:600:60");
                    response.Headers.Add("X-Rate-Limit-Ip-State","101:600:0");
                }
                response.Headers.RetryAfter=new(TimeSpan.FromSeconds(retrySeconds));
                return response;
            }
            var ok=new HttpResponseMessage(status) { Content=new StringContent(search) };
            if(series){
                ok.Headers.Add("X-Rate-Limit-Policy","search");
                ok.Headers.Add("X-Rate-Limit-Rules","ip");
                ok.Headers.Add("X-Rate-Limit-Ip","4:10:30,10:60:60");
                ok.Headers.Add("X-Rate-Limit-Ip-State",$"{Math.Min(requests,9)}:60:0,{Math.Min(requests,2)}:10:0");
            }
            if(sharedLimit && requests==1){
                ok.Headers.Add("X-Rate-Limit-Policy","search");
                ok.Headers.Add("X-Rate-Limit-Rules","ip");
                ok.Headers.Add("X-Rate-Limit-Ip","4:10:30,10:60:60");
                ok.Headers.Add("X-Rate-Limit-Ip-State",nearLimit?"3:10:0,3:60:0":"4:10:0,4:60:0");
            }
            return ok;
        }
        if(pages){
            var batch=req.RequestUri.AbsolutePath.Split('/').Last().Split(',');
            if(batch.Length!=10 || batch[0]!="id"+((requests-2)*10)) throw new Exception("batch");
            var chunk=new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new {
                result=batch.Select(id=>new {listing=new {price=new {amount=1,currency="chance"},account=new {name=sameSeller?"one":id}},item=new {name=id}})}))};
            if(!busyFetch){
                chunk.Headers.Add("X-Rate-Limit-Rules","ip");
                chunk.Headers.Add("X-Rate-Limit-Ip","100:60:60");
                chunk.Headers.Add("X-Rate-Limit-Ip-State",$"{requests-1}:60:0");
            }
            if(busyFetch){
                chunk.Headers.Add("X-Rate-Limit-Rules","ip");
                chunk.Headers.Add("X-Rate-Limit-Ip","10:60:60");
                chunk.Headers.Add("X-Rate-Limit-Ip-State","8:60:0");
            }
            return chunk;
        }
        if (req.RequestUri.PathAndQuery != "/api/trade2/fetch/abc,def?query=" + QueryId + "&realm=poe2") throw new Exception("Fetch");
        if(fetchLimit && requests==2) {
            var busy=new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            busy.Headers.RetryAfter=new(TimeSpan.FromSeconds(5));
            return busy;
        }
        return new(status) { Content = new StringContent(results) };
    }

    public static async Task Run(Action<bool,string> check)
    {
        var query = new Query(JsonSerializer.Deserialize<JsonElement>("""{"query":{"type":"Ruby Ring"}}"""),[],null,0);
        var sample=new Listings("Test","test",7,[new(1,"divine","one",""),new(1,"divine","one",""),
            new(8,"divine","two",""),new(9,"divine","three",""),new(10,"divine","four",""),
            new(11,"divine","five",""),new(20,"exalted","six","")]);
        check(sample.Reference("divine")==9 && sample.Reference("exalted")==null,"trade: mediana per venditore e valuta");
        check(sample.Estimate is {Currency:"divine",Minimum:8,Median:9.5m,Quick:8,Normal:9,Sellers:4,Excluded:1},
            "pricing: one vote per seller, exclude a low outlier and keep currencies separate");
        check((sample with {Offers=sample.Offers.Take(5).ToArray()}).Estimate==null,"pricing: insufficient independent sellers");
        var paired=sample with {Offers=[..sample.Offers,new(1000,"divine","extra","")]};
        check(paired.Estimate is {Minimum:8,Excluded:2,Median:9.5m},"pricing: both tails");
        var priceFilters=query with {
            Body=JsonSerializer.Deserialize<JsonElement>("""{"query":{"type":"Ruby Ring","stats":[{"type":"and","filters":[{"id":"a","value":{"min":100}},{"id":"b","value":{"min":20}},{"id":"c","value":{"min":35},"disabled":true}]}]}}"""),
            Mods=[new(0,"life",true,"100",null,true,Tag:"explicit",Tiers:"T1",TradeId:"a"),
                new(1,"mana",true,"20",null,true,Tag:"explicit",Tiers:"T6",TradeId:"b"),
                new(2,"resistance",false,"35",null,true,Tag:"explicit",TradeId:"c")]};
        var steps=PriceSearch.Broaden(priceFilters).ToArray();
        check(steps.Length==2 && steps[0].Query.Mods[0].Min=="90" && steps[0].Query.Mods[1].Min=="18" &&
            steps[1].Query.Mods[0].Enabled && !steps[1].Query.Mods[1].Enabled && steps[1].Query.Mods[2].Min=="35" &&
            steps[1].Query.Body.GetProperty("query").GetProperty("type").GetString()=="Ruby Ring","pricing: progressive search preserves base and T1");
        check(PriceSearch.Without(priceFilters,0)!.Body.GetProperty("query").GetProperty("stats")[0].GetProperty("filters").GetArrayLength()==2 &&
            priceFilters.Mods[0].Min=="100" && priceFilters.Mods[0].Enabled && PriceSearch.Without(priceFilters,2)==null &&
            !PriceSearch.Broaden(query).Any(),"pricing: comparison only changes one active filter");
        check(Gfn.Icons.Market.Label("chance")=="Chance","chance label");
        var many=new TradeTests {pages=true, search=JsonSerializer.Serialize(new {id="abc",total=50,result=Enumerable.Range(0,50).Select(n=>"id"+n)})};
        using var paged=new Trade(many);
        var page=await paged.Search("Test League",query,default);
        check(page.Offers.Length==10 && page.HasMore && many.requests==2,"trade: una sola pagina iniziale");
        page=await paged.More(page,default);
        check(page.Offers.Length==20 && page.Total==50 && many.requests==3,"trade: due pagine sufficienti");
        var repeated=new TradeTests {pages=true,sameSeller=true,search=JsonSerializer.Serialize(new {id="abc",total=120,result=Enumerable.Range(0,120).Select(n=>"id"+n)})};
        using var duplicateTrade=new Trade(repeated);
        var full=await duplicateTrade.Search("Test League",query,default);
        check(full.Offers.Length==10 && repeated.requests==2,"trade: niente raffica per venditori ripetuti");
        while(full.HasMore) full=await duplicateTrade.More(full,default);
        check(full.Offers.Length==100 && repeated.requests==11,"trade: fino a 100 per venditori ripetuti");
        var busy=new TradeTests {pages=true,busyFetch=true,search=many.search};
        using var light=new Trade(busy);
        var firstPage=await light.Search("Test League",query,default);
        check(firstPage.Offers.Length==10 && busy.requests==2 && !light.ServerLimited,"trade: risparmia richieste in prossimità del limite");
        var mock = new TradeTests();
        using var trade = new Trade(mock);
        var found = await trade.Search("Test League",query,default);
        check(mock.requests==2 && found.Total==2 && found.Offers.Length==1,"trade: solo annunci disponibili con prezzo");
        check(found.Offers[0]==new Offer(1.5m,"divine","seller","Ring Ruby Ring"),"trade: valuta, decimali, venditore");
        check(found.Link=="https://www.pathofexile.com/trade2/search/poe2/Test%20League/" + QueryId,"trade: link con lega");
        check((await trade.Search("Test League",query,default)).Offers.SequenceEqual(found.Offers) && mock.requests==2,"trade: cache ricerca identica");
        var timer=new TestClock();
        var cacheMock=new TradeTests();
        using var cachedTrade=new Trade(cacheMock,timer);
        await cachedTrade.Search("Test League",query,default);
        timer.Now=timer.Now.AddSeconds(299);
        await cachedTrade.Search("Test League",query,default);
        check(cacheMock.requests==2,"trade: riuso fino a 299 secondi");
        timer.Now=timer.Now.AddSeconds(1);
        await cachedTrade.Search("Test League",query,default);
        check(cacheMock.requests==4,"trade: scadenza a 300 secondi");
        var filters=query with { Body=JsonSerializer.Deserialize<JsonElement>("""{"query":{"name":"A & B #1","stats":[{"type":"and","filters":[{"id":"explicit.stat_1","value":{"min":51,"max":62}}]}]},"sort":{"price":"asc"}}""") };
        timer.Now=timer.Now.AddSeconds(6);
        cacheMock.alternate=true;
        var reused=await cachedTrade.Search("Test League",filters,default);
        check(reused.FromCache && cacheMock.requests==5 && reused.Offers.Length==1,"trade: filtri diversi riusano lo stesso gruppo di annunci");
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
        var constrained=new TradeTests {sharedLimit=true,search="""{"total":0,"id":"None","result":[]}"""};
        using var paced=new Trade(constrained);
        using var cancelWait=new CancellationTokenSource();
        await paced.Search("Test League",query,default);
        try { await paced.Search("Test League",filters,cancelWait.Token,n=>{check(n>0 && !paced.ServerLimited,"trade: pausa preventiva distinta dal blocco");cancelWait.Cancel();});throw new Exception(); }
        catch(OperationCanceledException){check(constrained.requests==1,"trade: limite IP rispettato prima del 429");}
        var near=new TradeTests {sharedLimit=true,nearLimit=true,alternate=true,search=constrained.search};
        var nearClock=new TestClock();
        using var safe=new Trade(near,nearClock);
        await safe.Search("Test League",query,default);
        check(safe.WaitSeconds()==0 && !safe.ServerLimited,"trade: ultima ricerca disponibile subito");
        await safe.Search("Test League",filters,default);
        check(near.requests==2 && safe.WaitSeconds()==10,"trade: attesa solo a quota raggiunta");
        nearClock.Now=nearClock.Now.AddSeconds(10);
        check(safe.WaitSeconds()==0,"trade: ripresa alla scadenza senza margine aggiuntivo");
        var seriesClock=new TestClock();
        var sequence=new TradeTests {series=true,alternate=true,search=constrained.search};
        using var sustained=new Trade(sequence,seriesClock);
        for(int i=0;i<30;i++)
        {
            var next=query with { Body=JsonSerializer.SerializeToElement(new {query=new {name="Test "+i}}) };
            await sustained.Search("Test League",next,default);
            check(sequence.requests==i+1 && (i>=3 || sustained.WaitSeconds()==0),"trade: richieste immediate entro le quote sovrapposte");
            seriesClock.Now=seriesClock.Now.AddSeconds(sustained.WaitSeconds());
        }
        var fetch=new TradeTests {fetchLimit=true};
        var fetchClock=new TestClock();
        using var retryFetch=new Trade(fetch,fetchClock);
        try { await retryFetch.Search("Test League",query,default,_=>{}); throw new Exception(); }
        catch(TradeError) { check(fetch.requests==2,"trade: no automatic fetch after 429"); }
        fetchClock.Now=fetchClock.Now.AddSeconds(7);
        await retryFetch.Search("Test League",query,default);
        check(fetch.requests==3,"trade: ripete solo il fetch dopo 429");
        var actualBlock=new TradeTests {throttleOnce=true,longWindow=true,retrySeconds=550};
        using var locked=new Trade(actualBlock,new TestClock());
        using var abort=new CancellationTokenSource();
        try { await locked.Search("Test League",query,abort.Token,n=>{
            check(n==551 && locked.ServerLimited,"trade: conserva una pausa reale di 550s con margine");
            abort.Cancel();
        }); throw new Exception(); }
        catch(OperationCanceledException){ check(actualBlock.requests==1,"trade: nessuna richiesta durante il blocco"); }
        var transient=new TradeTests {throttleOnce=true,longWindow=true};
        var retryTime=new TestClock();
        using var retry=new Trade(transient,retryTime);
        var ticks=new List<int>();
        try { await retry.Search("Test League",query,default,ticks.Add);throw new Exception(); }
        catch(TradeError){check(transient.requests==1 && ticks.Single()==6,"trade: no automatic replay");}
        retryTime.Now=retryTime.Now.AddSeconds(7);
        var recovered=await retry.Search("Test League",query,default,ticks.Add);
        check(transient.requests==3 && recovered.Total==2,"trade: ripresa dopo Retry-After");
        check(retry.WaitSource.Contains("Retry-After"),"trade: fonte della pausa verificata");
        using var stop=new CancellationTokenSource();
        var limit = new TradeTests {status=HttpStatusCode.TooManyRequests};
        using var limited = new Trade(limit);
        try { await limited.Search("Test League",query,stop.Token,n=>{check(limited.ServerLimited && n is >0 and <=61,"trade: countdown 429");stop.Cancel();});throw new Exception(); }
        catch(OperationCanceledException){check(limit.requests==1,"trade: annullamento durante la pausa");}
        for (int i=0;i<2;i++)
            try { await limited.Search("Test League",query,default); throw new Exception(); }
            catch (TradeError) { check(limit.requests==1,"trade: blocco temporaneo dopo 429"); }
    }
}
