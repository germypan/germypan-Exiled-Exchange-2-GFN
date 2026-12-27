using Gfn;

public static class AutomaticTests
{
    public static void Run(Action<bool, string> check)
    {
        var quotes=new List<Gfn.Icons.Quote>();
        var sprites=Gfn.Icons.Source.Bundled(quotes);
        check(sprites.Length==683 && quotes.Count==746 && quotes.All(q=>q.Prices.Count==0),"Vendor icons");
        check(quotes.Any(q=>q.Name=="Waystone (Tier 1)") && quotes.Any(q=>q.Name=="Lavish Wombgift"),"Vendor tiers and Breach");
        check(TradeCatalog.Items.Length==4445 && TradeCatalog.Items.All(entry=>{
            var query=entry.Search().Body.GetProperty("query");
            bool Matches(string field,string value) {
                var part=query.GetProperty(field);
                return entry.Disc==null ? part.GetString()==value :
                    part.GetProperty("option").GetString()==value && part.GetProperty("discriminator").GetString()==entry.Disc;
            }
            return Matches("type",entry.Type) && (entry.Name==null ? !query.TryGetProperty("name",out _) : Matches("name",entry.Name));
        }),"catalog queries retain every title and variant");
        foreach(var name in TradeCatalog.Commodities) {
            var commodity=Item.Parse($"Item Class: Miscellaneous\nRarity: Normal\n{name}\n--------\nStack Size: 1/10\n");
            check(commodity is {IsCommodity:true} && AutoLookup.Matches(ScanTarget.Currency,commodity) && AutoLookup.Route(commodity)==LookupKind.Market,name);
        }
        foreach(var name in TradeCatalog.Fragments) {
            var fragment=Item.Parse($"Item Class: Miscellaneous\nRarity: Normal\n{name}\n--------\nStack Size: 1/10\n");
            check(fragment is {IsFragmentOrKey:true} && AutoLookup.Matches(ScanTarget.Currency,fragment),name);
        }
        const string text = "Item Class: Rings\nRarity: Rare\nDoom Loop\nRuby Ring\n--------\nItem Level: 78\n--------\n+98 to maximum Life\n+37% to Cold Resistance\n";
        var ring = Item.Parse(text)!;
        var stack=Item.Parse("Item Class: Stackable Currency\r\nRarity: Currency\r\nChaos Orb\r\n--------\r\nStack Size: 1,234/5,000\r\n")!;
        check(stack.StackCount==1234 && AutoLookup.Matches(ScanTarget.Currency,stack) &&
              AutoLookup.Route(stack)==LookupKind.Market && !stack.FromScreen,"native stack clipboard without OCR");
        check((stack with {Text=stack.Text.Replace("1,234","0")}).StackCount==null &&
              (stack with {Text=stack.Text.Replace("1,234","1,2")}).StackCount==null &&
              ring.StackCount==null,"missing or malformed stack count never creates a total");
        foreach(var rune in TradeCatalog.Runes) {
            var item=Item.Parse($"Item Class: Runes\nRarity: Currency\n{rune}\n--------\nLimited to: 1\n");
            check(item!=null && AutoLookup.Matches(ScanTarget.Items,item) && AutoLookup.Matches(ScanTarget.Currency,item),rune);
        }
        var coin = ring with { Rarity = "Currency", Label = "Chaos Orb", Name = "Chaos Orb" };
        check(AutoLookup.Matches(ScanTarget.Items,ring) && !AutoLookup.Matches(ScanTarget.Currency,ring), "shortcuts: item only");
        check(AutoLookup.Matches(ScanTarget.Currency,coin) && !AutoLookup.Matches(ScanTarget.Items,coin), "shortcuts: currency only");
        check(AutoLookup.Matches(ScanTarget.Items,ring with {Rarity="Gem"}) && AutoLookup.Matches(ScanTarget.Items,ring with {Class="Waystones"}), "shortcuts: gems and waystones");
        check(AutoLookup.Matches(ScanTarget.Any,ring) && AutoLookup.Matches(ScanTarget.Any,coin), "manual OCR remains generic");
        check(AutoLookup.Route(ring) == LookupKind.Equipment, "raro: mai quotare la sola base");
        check(AutoLookup.Route(ring with { Rarity = "Unique" }) == LookupKind.Equipment, "unico: preserva gli affissi");
        check(AutoLookup.Route(ring with { Rarity = "Magic" }) == LookupKind.Equipment, "magico");
        check(AutoLookup.Route(ring with { Rarity = "Normal" }) == LookupKind.Equipment, "normale");
        check(AutoLookup.Route(ring with { Rarity = "Currency", Label = ring.Name }) == LookupKind.Market, "valuta per nome");
        check(AutoLookup.Route(ring with { Language = "fr" }) == LookupKind.Equipment, "lingua non inglese: parser");
        check(!AutoLookup.IsFresh(5, 5) && AutoLookup.IsFresh(5, 6) && !AutoLookup.IsFresh(5, 0), "solo copia nuova");
        foreach(var target in new[]{ScanTarget.Items,ScanTarget.Currency})
        {
            check(AutoLookup.NeedsNativeOcr(target,"Clipboard busy"),"native: busy clipboard -> OCR "+target);
            check(AutoLookup.NeedsNativeOcr(target,"Other clipboard"),"native: foreign clipboard -> OCR "+target);
            check(!AutoLookup.NeedsNativeOcr(target,"Other item"),"native: wrong shortcut "+target);
        }
        check(AutoLookup.CanReadCopy(20,21,34,34),"copia del client locale");
        check(AutoLookup.CanReadCopy(20,21,34,null),"nuova copia senza finestra proprietaria");
        check(!AutoLookup.CanReadCopy(20,21,34,56) && !AutoLookup.CanReadCopy(20,21,34,0),"altra app o processo non identificato");
        check(!AutoLookup.CanReadCopy(20,20,34,null) && !AutoLookup.CanReadCopy(0,21,34,null)
            && !AutoLookup.CanReadCopy(20,21,0,null),"copia vecchia o contesto non valido");
        var box = new Inbox();
        box.Add(ring);
        var first = box.Snapshot()!;
        check(first.Item.Text == text && AutoLookup.Current(first, box, default), "testo completo con due affissi");
        box.Add(ring);
        check(!AutoLookup.Current(first, box, default), "risposta superata anche con testo identico");
        check(!AutoLookup.Current(box.Snapshot()!, box, new CancellationToken(true)), "annullamento ricerca");
        var names = new[]{"Exalted Orb", "Perfect Exalted Orb"};
        check(AutoLookup.MatchTooltip(["  exalted orb  ", "Stack Size: 1/20"], names) == "exalted orb", "nome esatto");
        check(AutoLookup.MatchTooltip(["Exalted"], names) == null, "niente nome parziale");
        check(AutoLookup.MatchTooltip(names, names) == null, "due tooltip: niente scelta arbitraria");
        check(AutoLookup.MatchTooltip(["Perfect Exalted Orb"], names) == "Perfect Exalted Orb", "variante");
        check(AutoLookup.MatchTooltip(["Ruby Ring"], names) == null, "niente prezzo inventato");
    }
}
