using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Gfn;

internal static class LocalData
{
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbScope");
    internal static T? Load<T>(string file)
    {
        try {
            var path=Path.Combine(Root,file);
            if(new FileInfo(path).Length<=8_000_000) return JsonSerializer.Deserialize<T>(File.ReadAllText(path));
        } catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException) {}
        return default;
    }
    internal static void Save<T>(string file,T value)
    {
        try {
            Directory.CreateDirectory(Root);
            var path=Path.Combine(Root,file);
            File.WriteAllText(path+".tmp",JsonSerializer.Serialize(value));
            File.Move(path+".tmp",path,true);
        } catch(Exception e) when(e is IOException or UnauthorizedAccessException) {}
    }
    internal sealed record Placement(int X,int Y,int W,int H);
    internal static void Remember(Form form,string name,bool overlay=false)
    {
        var file="window-"+name+".json";
        var saved=Load<Placement>(file);
        if(saved!=null && saved.W>0 && saved.H>0)
        {
            var rect=new Rectangle(saved.X,saved.Y,saved.W,saved.H);
            var area=Screen.FromRectangle(rect).WorkingArea;
            if(area.Contains(rect))
            {
                form.StartPosition=FormStartPosition.Manual;
                if(!overlay && form.FormBorderStyle==FormBorderStyle.Sizable) form.Size=rect.Size;
                if(area.Contains(new Rectangle(rect.Location,form.Size))) form.Location=rect.Location;
            }
        }
        void Store()
        {
            if(form.WindowState==FormWindowState.Normal && form.Width>0 && form.Height>0)
                Save(file,new Placement(form.Left,form.Top,form.Width,form.Height));
        }
        form.ResizeEnd+=(_,_)=>Store();
        form.FormClosing+=(_,_)=>{if(!overlay) Store();};
    }
}

internal static class Advisor
{
    internal sealed record Sample(string Key,DateTimeOffset At,decimal Price);
    static readonly List<Sample> history=LocalData.Load<List<Sample>>("history.json")?.Where(s=>s!=null && s.Price>0 && s.Price<1e18m).TakeLast(4000).ToList()??[];
    internal static Sample[] Observe(Query q,Listings? page)
    {
        if(page==null || page.Offers.FirstOrDefault() is not {} first ||
            q.Body.ValueKind!=JsonValueKind.Object) return [];
        var key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(page.League+"\n"+first.Currency+"\n"+q.Body.GetRawText())));
        var now=DateTimeOffset.UtcNow;
        history.RemoveAll(s=>s.At<now.AddDays(-30));
        if(!page.FromCache && page.Reference(first.Currency) is >0 and <1e18m &&
            !history.Any(s=>s.Key==key && s.At>now.AddMinutes(-5)))
        {
            history.Add(new(key,now,page.Reference(first.Currency)!.Value));
            if(history.Count>4000) history.RemoveRange(0,history.Count-4000);
            LocalData.Save("history.json",history);
        }
        return history.Where(s=>s.Key==key).OrderBy(s=>s.At).ToArray();
    }

    internal static string Craft(Query query,string itemText)
    {
        var affixes=query.Mods.Where(m=>m.Affix is "prefix" or "suffix").ToList();
        var top=affixes.Where(m=>m.Tiers?.Split(" + ").Contains("T1")==true).ToList();
        var empty=query.Mods.FirstOrDefault(m=>m.Name.Contains("Empty Modifier",StringComparison.OrdinalIgnoreCase));
        var note=itemText.Split('\n').Any(x=>x.Trim().Equals("Corrupted",StringComparison.OrdinalIgnoreCase)) ?
            "Corrupted · check crafting restrictions first." :
            !itemText.Contains("Rarity: Rare") ? "Check rarity and crafting eligibility in game." :
            empty?.Roll>0 ? $"{empty.Roll} open modifier(s) reported · check prefix/suffix space before investing." :
            "No confirmed open slot · inspect advanced details before investing.";
        return $"Craft   ·   {top.Count} T1 lines   ·   {note}\r\n"+
            (top.Count>0?"Review before rerolling: "+string.Join(" / ",top.Select(m=>m.Display??m.Name)):"No T1 confirmed. Missing tiers are not low tiers.");
    }

    internal static void Show(Form owner,Query query,Listings? page,Sample[] samples,string itemText)
    {
        using var form=new Form {Text="OrbScope · Advisor",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(714,494),MinimumSize=new Size(660,500),Font=owner.Font,ShowInTaskbar=false};
        var first=page?.Offers.FirstOrDefault();
        decimal? median=first==null?null:page!.Reference(first.Currency);
        var unit=first==null?"—":Icons.Market.Label(first.Currency);
        var content=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(14)};
        foreach(var h in new[]{46,104,52,49,56,86})content.RowStyles.Add(new(SizeType.Absolute,h));
        content.RowStyles.Add(new(SizeType.Percent,100));
        form.Controls.Add(content);
        Label Line(string value,int index)
        {
            var l=new Label {Text=value,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
            content.Controls.Add(l,0,index);
            return l;
        }
        Line(median.HasValue?$"Loot · {page!.League} · seller median {median:0.####} {unit} · asking prices, not sales":
            "Loot · Apply filters and load at least 5 distinct sellers in one currency for a median.",0);
        var chart=new Panel {Dock=DockStyle.Fill};
        content.Controls.Add(chart,0,1);
        chart.Paint+=(_,e)=>{
            var g=e.Graphics;
            if(samples.Length<2) { TextRenderer.DrawText(g,"Chart needs two fresh searches with matching filters, league and currency.",chart.Font,chart.ClientRectangle,Skin.Muted); return; }
            var lo=samples.Min(s=>s.Price);var hi=samples.Max(s=>s.Price);
            var duration=Math.Max(1,(samples[^1].At-samples[0].At).TotalSeconds);
            var pts=samples.Select(s=>new PointF(10+(float)((s.At-samples[0].At).TotalSeconds/duration)*(chart.Width-20),
                hi==lo?45:12+56*(float)((hi-s.Price)/(hi-lo)))).ToArray();
            using var pen=new Pen(Skin.Gold,2);
            g.DrawLines(pen,pts);
            TextRenderer.DrawText(g,$"{samples[0].At.LocalDateTime:g}  —  {samples[^1].At.LocalDateTime:g}    ·    {lo:0.####} – {hi:0.####} {unit}",chart.Font,new Point(5,73),Skin.Text);
        };
        Line($"Local history · {samples.Length} observations in 30 days · same filters · 5 min minimum interval",2);
        var controls=new FlowLayoutPanel {Dock=DockStyle.Fill};
        content.Controls.Add(controls,0,3);
        var kind=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=196};
        kind.Items.AddRange(["Vendor · "+unit,"Ritual · Tribute","Expedition · Artifacts","Loot · threshold "+unit]);
        kind.SelectedIndex=0;
        var cost=new NumericUpDown {DecimalPlaces=4,Maximum=100000000,Width=146};
        controls.Controls.AddRange([kind,new Label{Text="Cost / target",AutoSize=true,Margin=new Padding(12,6,6,0)},cost]);
        var result=Line("",4);
        void Update()
        {
            result.Text=median is not decimal price ? "Insufficient comparable listings." : cost.Value<=0 ?
                "Enter the offer cost or your loot threshold. Compare only the same item and units." :
                kind.SelectedIndex switch {
                    0=>$"Median less cost: {price-cost.Value:0.####} {unit} · excludes fees and resale risk.",
                    3=>price>=cost.Value?"★ At or above your loot threshold.":"Below your loot threshold.",
                    _=>$"{price*1000/cost.Value:0.####} {unit} per 1,000 {(kind.SelectedIndex==1?"Tribute":"Artifacts")} · higher is better within the same resource." };
        }
        cost.ValueChanged+=(_,_)=>Update();
        kind.SelectedIndexChanged+=(_,_)=>{cost.Value=0;Update();};
        if(query.TributeCost is >0 and <=100000000)
        {
            kind.Items[1]="Ritual · Tribute (OCR)";
            kind.SelectedIndex=1;
            cost.Value=query.TributeCost.Value;
        }
        Update();
        Line(Craft(query,itemText),5);
        Line("★ maximum numeric roll · ◆ augment · ◇ implicit · ✦ corrupted. Lower rolls can be preferable.",6);
        Skin.Apply(form);
        LocalData.Remember(form,"advisor");
        form.ShowDialog(owner);
    }
}
