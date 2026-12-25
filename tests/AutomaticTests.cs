using Gfn;

public static class AutomaticTests
{
    public static void Run(Action<bool, string> check)
    {
        const string text = "Item Class: Rings\nRarity: Rare\nDoom Loop\nRuby Ring\n--------\nItem Level: 78\n--------\n+98 to maximum Life\n+37% to Cold Resistance\n";
        var ring = Item.Parse(text)!;
        var coin = ring with { Rarity = "Currency", Label = "Chaos Orb", Name = "Chaos Orb" };
        check(AutoLookup.Matches(ScanTarget.Items,ring) && !AutoLookup.Matches(ScanTarget.Currency,ring), "shortcuts: item only");
        check(AutoLookup.Matches(ScanTarget.Currency,coin) && !AutoLookup.Matches(ScanTarget.Items,coin), "shortcuts: currency only");
        check(AutoLookup.Matches(ScanTarget.Items,ring with {Rarity="Gem"}) && AutoLookup.Matches(ScanTarget.Items,ring with {Class="Waystones"}), "shortcuts: gems and waystones");
        check(AutoLookup.Matches(ScanTarget.Any,ring) && AutoLookup.Matches(ScanTarget.Any,coin), "manual OCR remains generic");
        var empty = new Listings("Test","abc",0,[]);
        var candidate = new Query(default,[],null,0);
        var original = candidate with { Similar = candidate, ApsCorrected = true, Unknown = 2 };
        var relaxed = AutoLookup.SimilarFor(original,empty,false,false);
        check(relaxed is { ApsCorrected: true, Unknown: 2, Similar: null }, "un solo tentativo per DPS");
        check(AutoLookup.SimilarFor(original,empty with { Total = 1 },false,false) == null &&
            AutoLookup.SimilarFor(original,empty,true,false) == null &&
            AutoLookup.SimilarFor(original,empty,false,true) == null &&
            AutoLookup.SimilarFor(relaxed!,empty,false,false) == null, "nessun retry per risultati, modifiche o secondo tentativo");
        check(AutoLookup.Route(ring) == LookupKind.Equipment, "raro: mai quotare la sola base");
        check(AutoLookup.Route(ring with { Rarity = "Unique" }) == LookupKind.Equipment, "unico: preserva gli affissi");
        check(AutoLookup.Route(ring with { Rarity = "Magic" }) == LookupKind.Equipment, "magico");
        check(AutoLookup.Route(ring with { Rarity = "Normal" }) == LookupKind.Equipment, "normale");
        check(AutoLookup.Route(ring with { Rarity = "Currency", Label = ring.Name }) == LookupKind.Market, "valuta per nome");
        check(AutoLookup.Route(ring with { Language = "fr" }) == LookupKind.Equipment, "lingua non inglese: parser");
        check(!AutoLookup.IsFresh(5, 5) && AutoLookup.IsFresh(5, 6) && !AutoLookup.IsFresh(5, 0), "solo copia nuova");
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
