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
    internal static (Rectangle Panel, Point Overlay) Place(Rectangle area, Rectangle owner, Size size, Size minimum)
    {
        const int gap=10;
        int w=Math.Min(size.Width,area.Width), h=Math.Min(size.Height,area.Height);
        int x=Math.Clamp(owner.Left,area.Left,area.Right-w);
        int y=Math.Clamp(owner.Top,area.Top,area.Bottom-h);
        int room=area.Width-owner.Width-gap;
        if(room>=minimum.Width)
        {
            w=Math.Min(w,room);
            if(area.Right-owner.Right>=owner.Left-area.Left)
            {
                int left=Math.Min(owner.Left,area.Right-w-gap-owner.Width);
                return (new(left+owner.Width+gap,y,w,h),new(left,owner.Top));
            }
            int right=Math.Max(owner.Left,area.Left+w+gap);
            return (new(right-w-gap,y,w,h),new(right,owner.Top));
        }
        if(area.Bottom-owner.Bottom>=h+gap) y=owner.Bottom+gap;
        else if(owner.Top-area.Top>=h+gap) y=owner.Top-h-gap;
        else return (new(area.Left+(area.Width-w)/2,area.Top+(area.Height-h)/2,w,h),owner.Location);
        return (new(x,y,w,h),owner.Location);
    }

    internal sealed record Sample(string Key,DateTimeOffset At,decimal Price);
    static readonly List<Sample> history=LocalData.Load<List<Sample>>("history.json")?.Where(s=>s!=null && s.Price>0 && s.Price<1e18m).TakeLast(4000).ToList()??[];
    internal static Sample[] Observe(Query q,Listings? page)
    {
        if(page==null || page.Estimate is not {} first ||
            q.Body.ValueKind!=JsonValueKind.Object) return [];
        var key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(page.League+"\n"+first.Currency+"\n"+q.Body.GetRawText())));
        var now=DateTimeOffset.UtcNow;
        history.RemoveAll(s=>s.At<now.AddDays(-30));
        if(!page.FromCache && first.Median is >0 and <1e18m &&
            !history.Any(s=>s.Key==key && s.At>now.AddMinutes(-5)))
        {
            history.Add(new(key,now,first.Median));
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

    internal static void Show(Form owner,Query query,Listings? page,Sample[] samples,string itemText,Trade? trade,CancellationToken lookup)
    {
        using var form=new Form {Text="OrbScope · Advisor",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(745,620),MinimumSize=new Size(710,655),Font=owner.Font,ShowInTaskbar=false};
        var first=page?.Estimate;
        decimal? median=first?.Median;
        var unit=first==null?"—":Icons.Market.Label(first.Currency);
        var content=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=9,Padding=new Padding(14)};
        foreach(var h in new[]{54,104,42,49,48,75,46,89})content.RowStyles.Add(new(SizeType.Absolute,h));
        content.RowStyles.Add(new(SizeType.Percent,100));
        form.Controls.Add(content);
        Label Line(string value,int index)
        {
            var l=new Label {Text=value,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
            content.Controls.Add(l,0,index);
            return l;
        }
        Line(first!=null?first.Summary(unit)+"\r\n"+(page!.Relaxed==null?"Asking prices":"Similar · "+page.Relaxed)+$" · {first.Excluded} outlier seller(s) excluded":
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
        var compareRow=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false};
        content.Controls.Add(compareRow,0,6);
        var modList=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=415};
        var compare=new Button {Text="Compare without mod",AutoSize=true};
        compareRow.Controls.AddRange([modList,compare]);
        var mods=PriceSearch.Comparable(query);
        foreach(var m in mods) modList.Items.Add($"{FilterGrid.Source(m).Label} · {m.Display??m.Name}");
        if(mods.Length>0) modList.SelectedIndex=0;
        compare.Enabled=mods.Length>0 && first!=null && trade!=null;
        var effect=Line(compare.Enabled?
            "Compare this filter against a broader search. One extra search per click. Other mods may affect prices.":
            "Select a comparable mod and load enough sellers before comparing prices.",7);
        using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(lookup);
        form.FormClosing+=(_,_)=>lifetime.Cancel();
        modList.SelectedIndexChanged+=(_,_)=>effect.Text="Compare to see how this filter changes the seller median.";
        compare.Click+=async (_,_)=>{
            if(first==null || trade==null || page==null || modList.SelectedIndex<0) return;
            var without=PriceSearch.Without(query,mods[modList.SelectedIndex].Index);
            if(without==null) return;
            if(trade.WaitSeconds()>0) { effect.Text=$"Trade limit · retry in {trade.WaitSeconds()} s"; return; }
            compare.Enabled=modList.Enabled=false;
            effect.Text="Comparing seller medians…";
            var token=lifetime.Token;
            try
            {
                var match=await trade.Search(page.League,without,token);
                if(token.IsCancellationRequested) return;
                var other=PriceEstimate.For(match.Offers,first.Currency);
                if(other==null) {effect.Text=$"Too few comparable sellers in {unit} without the filter.";return;}
                var delta=first.Median-other.Median;
                effect.Text=$"With filter {first.Median:0.########} {unit} ({first.Sellers} sellers)   ·   Broader {other.Median:0.########} {unit} ({other.Sellers} sellers)\r\nDifference {delta:+0.########;-0.########;0} {unit} · The broader search can include items with this mod.";
            }
            catch(Exception ex)
            {
                if(!token.IsCancellationRequested) effect.Text=ex is TradeError?ex.Message:"Comparison unavailable.";
            }
            finally { if(!token.IsCancellationRequested) compare.Enabled=modList.Enabled=true; }
        };
        Line("★ maximum numeric roll · ◆ augment · ◇ implicit · ✦ corrupted. Lower rolls can be preferable.",8);
        Skin.Apply(form);
        LocalData.Remember(form,"advisor");
        form.StartPosition=FormStartPosition.Manual;
        var original=owner.Location;
        double opacity=owner.Opacity;
        void UpdateVisibility()
        {
            if(!owner.IsDisposed && !owner.Disposing)
                owner.Opacity=form.Bounds.IntersectsWith(owner.Bounds)?0:opacity;
        }
        form.Load+=(_,_)=>{
            var area=Screen.FromControl(owner).WorkingArea;
            var layout=Place(area,owner.Bounds,form.Size,form.MinimumSize);
            if(owner.WindowState==FormWindowState.Normal) owner.Location=layout.Overlay;
            form.AutoScroll=true;
            content.MinimumSize=new Size(680,600);
            form.MinimumSize=new Size(Math.Min(area.Width,form.MinimumSize.Width),Math.Min(area.Height,form.MinimumSize.Height));
            form.Bounds=layout.Panel;
            form.LocationChanged+=(_,_)=>UpdateVisibility();
            form.SizeChanged+=(_,_)=>UpdateVisibility();
            UpdateVisibility();
        };
        try { form.ShowDialog(owner); }
        finally
        {
            if(!owner.IsDisposed && !owner.Disposing)
            {
                if(owner.WindowState==FormWindowState.Normal) owner.Location=original;
                owner.Opacity=opacity;
            }
        }
    }
}
