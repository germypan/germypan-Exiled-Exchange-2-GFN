using System.Text.RegularExpressions;

namespace Gfn;

internal static class ScanReview
{
    internal static bool NeedsCheck(Query q)=>q.Unknown>0 || q.Unread is {Length:>0} || q.ApsCorrected;
    internal static string Status(Query q)
    {
        int n=Math.Max(q.Unknown,q.Unread?.Length??0);
        return n>0 ? $"Review {n} · {q.Mods.Length} filters" :
            q.ApsCorrected ? "Check attack speed" : q.Mods.Length==0 ? "Name only" : "No flagged lines";
    }

    // Only accept a more complete parse of the same item. Never mix rolls
    // between different hovers or replace a tier/range with a weaker reading.
    internal static bool Better(Query a,Query b)
    {
        if(b.Error!=null || b.Ambiguous || b.WrongTarget || b.Unknown>a.Unknown ||
            (b.Unread?.Length??0)>(a.Unread?.Length??0) || b.ApsCorrected && !a.ApsCorrected ||
            a.ScreenText==null || b.ScreenText==null ||
            Item.Parse(a.ScreenText) is not {} x || Item.Parse(b.ScreenText) is not {} y ||
            x.Class!=y.Class || x.Rarity!=y.Rarity || !x.Label.Equals(y.Label,StringComparison.OrdinalIgnoreCase) ||
            a.TotalDps!=null && a.TotalDps!=b.TotalDps) return false;
        var left=b.Mods.ToList();
        bool details=false;
        foreach(var m in a.Mods)
        {
            int index=left.FindIndex(t=>t.Tag==m.Tag && t.Name==m.Name && m.Roll==t.Roll &&
                (m.Tiers==null || m.Tiers==t.Tiers) && (m.Low==null || m.Low==t.Low) && (m.High==null || m.High==t.High));
            if(index<0) return false;
            var candidate=left[index];
            if((m.Tiers==null && candidate.Tiers!=null) ||
                (m.Low==null && candidate.Low!=null && candidate.High!=null)) details=true;
            left.RemoveAt(index);
        }
        return details || left.Any(t=>t.Tag!="pseudo" && t.Tag!="unread");
    }

    internal static int? Tribute(ScreenLine[] rows,string itemText)
    {
        static string Key(string s)=>Regex.Replace(s.ToUpperInvariant(),"[^A-Z0-9]","");
        var names=itemText.Replace("\r","").Split('\n').Skip(2).TakeWhile(l=>!l.StartsWith("---")).Select(Key).Where(n=>n.Length>=5).ToHashSet();
        var costs=rows.Where(l=>Regex.IsMatch(l.Text.Trim(),"^cost\\s*:?$",RegexOptions.IgnoreCase)).ToArray();
        if(costs.Length!=1) return null;
        var c=costs[0];
        double h=Math.Max(c.H,10),center=c.X+c.W/2;
        if(!rows.Any(r=>r.Y<c.Y && c.Y-r.Y<h*48 && Math.Abs(r.X+r.W/2-center)<h*3 && names.Contains(Key(r.Text)))) return null;
        var below=rows.Where(r=>r.Y>c.Y+.7*h && r.Y<c.Y+3*h && Math.Abs(r.X+r.W/2-center)<h*9).OrderBy(r=>r.X);
        var match=Regex.Match(string.Join(" ",below.Select(r=>r.Text.Trim())),
            @"^([1-9]\d{0,2}(?:,\d{3})+|[1-9]\d{0,6})\s*[x×]?\s*tribute$",RegexOptions.IgnoreCase);
        return match.Success && int.TryParse(match.Groups[1].Value.Replace(",",""),out var n) && n<=100000000 ? n:null;
    }

    internal static string Expedition(string text)
    {
        var lines=text.Split('\n');
        var danger=lines.Skip(1).Where(l=>Regex.IsMatch(l,@"immune|cannot (?:be|leech)|penetrate|reflect|cannot recover",RegexOptions.IgnoreCase));
        var rewards=lines.Skip(1).Where(l=>Regex.IsMatch(l,@"logbooks?|artifacts?|quantity of items|rarity of items|additional currency",RegexOptions.IgnoreCase));
        return string.Join("\n",new[]{lines[0]}.Concat(danger.Select(l=>"⚠ "+l))
            .Concat(rewards.Except(danger).Select(l=>"◆ "+l)).Concat(lines.Skip(1).Except(danger).Except(rewards)));
    }
}
