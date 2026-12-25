namespace Gfn;

public enum ScanTarget { Any, Items, Currency }
public enum LookupKind { Market, Equipment, Unsupported }

public static class AutoLookup
{
    public static bool Matches(ScanTarget target, Item item) => target switch
    {
        ScanTarget.Items => item.Rarity != "Currency" && !item.IsFragmentOrKey,
        ScanTarget.Currency => item.Rarity == "Currency" || item.IsFragmentOrKey,
        _ => true
    };

    // Never use a base-type quote for a rolled item. Use the integrated parser instead.
    public static LookupKind Route(Item item)
    {
        if (item.Language != "en") return LookupKind.Equipment;
        if (item.IsFragmentOrKey) return LookupKind.Market;
        return item.Rarity switch
        {
            "Currency" or "Gem" or "Divination Card" when item.Label == item.Name => LookupKind.Market,
            "Rare" or "Unique" or "Magic" or "Normal" or "Gem" or "Currency" => LookupKind.Equipment,
            _ => LookupKind.Unsupported
        };
    }

    public static Query? SimilarFor(Query query, Listings found, bool refine, bool hasEdits)
    {
        if (refine || hasEdits || found.Total != 0 || query.Similar is not { } alternative) return null;
        return alternative with { Unknown = query.Unknown, ApsCorrected = query.ApsCorrected,
            Ocr = query.Ocr, ScreenText = query.ScreenText, Similar = null };
    }

    public static bool IsFresh(uint before, uint after) => before != after && after != 0;
    // Some Windows clipboard writes have no owner HWND. Reject a known foreign owner.
    public static bool CanReadCopy(uint before,uint current,uint gamePid,uint? ownerPid) =>
        before!=0 && IsFresh(before,current) && gamePid!=0 && (ownerPid==null || ownerPid==gamePid);

    public static bool Current(Receipt receipt, Inbox inbox, CancellationToken token) =>
        !token.IsCancellationRequested && ReferenceEquals(inbox.Snapshot(), receipt);

    public static string? MatchTooltip(IEnumerable<string> lines, IEnumerable<string> names)
    {
        var index = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var matches = lines.Take(120).Select(s => s.Trim()).Where(index.Contains)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
}
