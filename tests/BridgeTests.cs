using Gfn;
using Gfn.Icons;

public static class BridgeTests
{
    public static void Run(Action<bool, string> check)
    {
        const string text = "Item Class: Currency\nRarity: Currency\nExalted Orb\n--------\nStack Size: 1/20\n";
        var item = Item.Parse(text)!;
        var box = new Inbox();
        box.Add(item);
        var first = box.Snapshot()!;
        box.Add(item);
        var second = box.Snapshot()!;
        check(second.Duplicate && first.Id != second.Id, "identici, ricevute distinte");
        check(!box.Consume(first, _ => throw new Exception()), "rifiuta copia di una vecchia anteprima");
        check(!box.Consume(second, _ => false) && box.Snapshot() == second, "appunti occupati: conserva l’oggetto");
        check(box.Consume(second, t => t.Text == text) && box.Peek() == null, "conferma e consuma una sola volta");
        check(!box.Consume(second, _ => true), "nessuna ripetizione");
        check(Item.Parse(text.Replace("Orb", "Orb\u202e")) == null, "testo con direzione alterata");
        check(Item.Parse(text.Replace("Rarity:", "Rareza:")) == null, "lingue mescolate");
        check(Item.Parse(text.Replace("Item Class:", "Classe d'objet:").Replace("Rarity:", "Rareté:"))?.Language == "fr", "francese");
        check(Item.Parse(text.Replace("Item Class:", "Gegenstandsklasse:").Replace("Rarity:", "Seltenheit:"))?.Language == "de", "tedesco");
        check(Item.Parse(text.Replace("Item Class:", "Clase de objeto:").Replace("Rarity:", "Rareza:"))?.Language == "es", "spagnolo");
        check(Item.Parse(text.Replace("Item Class:", "Classe do Item:").Replace("Rarity:", "Raridade:"))?.Language == "pt", "portoghese");
        check(Item.Parse(text.Replace("Item Class:", "Класс предмета:").Replace("Rarity:", "Редкость:"))?.Language == "ru", "russo");
        check(Item.Parse(text.Replace("Item Class:", "アイテムクラス:").Replace("Rarity:", "レアリティ:"))?.Language == "ja", "giapponese");
        check(Item.Parse(text.Replace("Item Class:", "아이템 종류:").Replace("Rarity:", "아이템 희귀도:"))?.Language == "ko", "coreano");
        check(Item.Parse(text.Replace("Item Class:", "物品種類:").Replace("Rarity:", "稀有度:"))?.Language == "cmn-Hant", "cinese tradizionale");
        check(Item.Parse(text.Replace("Item Class:", "ชนิดไอเทม:"))?.Language == "th", "thai");
        check(item.IsCommodity && !item.IsWaystone, "valuta per stima diretta");
        var map = Item.Parse("Item Class: Waystones\nRarity: Rare\nMy Map\nWaystone (Tier 14)\n--------\nMonster Level: 78\n--------\nPlayers are Cursed\nExtra Chaos Damage\n")!;
        check(map.Label == "My Map · Waystone (Tier 14)" && !map.IsCommodity, "anteprima con nome e base");
        var result = Waystone.Read(map, ["curse", "CHAOS", "chaos", ""])!;
        check(result.Tier == 14 && result.Matches.Length == 2, "Waystone, livello e corrispondenze del testo");
        check(Waystone.Read(item, ["Chaos"]) == null, "nessun controllo mappe sulle valute");
        check(Waystone.Read(map, [])!.Matches.Length == 0, "nessun giudizio implicito sulla mappa");
        var tooltip = Tooltip.Read(["Exalted Orb", "Stack Size: 4/20"]);
        check(tooltip.Name == "Exalted Orb" && tooltip.Count == 4, "estrazione da righe OCR");
        check(Tooltip.Read(["Stack Size: 21/20"]).Count == null, "quantità impossibile");
        check(Tooltip.Read(["Stack Size: l/20"]).Count == null, "nessuna correzione inventata");
        var uri = new Uri("https://assets.poe.ninja/poe2/items/a.webp");
        var catalog = new Catalog("test", DateTimeOffset.UtcNow, [], 0, [], [
            new("Exalted Orb",uri,new(){["exalted"]=1}),
            new("Perfect Exalted Orb",uri,new(){["exalted"]=300})]);
        check(Market.Display(catalog.Lookup(" exalted orb "), "exalted") == "1 Ex", "nome esatto senza icona");
        check(catalog.Lookup("Exalt").Length == 0, "non completa nomi parziali");
        check(Market.Display(catalog.Lookup("Perfect Exalted Orb"), "exalted") == "300 Ex", "variante distinta");
    }
}
