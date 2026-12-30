using Gfn.Icons;
using System.Drawing.Drawing2D;

namespace Gfn;

internal sealed partial class BridgeWindow
{
    CurrencyChart? chart;
    void OpenChart(Form owner,string league,string? name=null)
    {
        if(string.IsNullOrWhiteSpace(league)) { notice.Text="Select a league first."; return; }
        if(chart!=null) return;
        using var dialog=new CurrencyChart(league,prices.Unit,name);
        chart=dialog;
        try { dialog.ShowDialog(owner); }
        finally { chart=null; }
    }
}

internal sealed class CurrencyChart : Form
{
    static readonly Dictionary<(string,string),ExchangeHistory> cache=new();
    readonly string league;
    readonly Source source=new();
    readonly ComboBox group=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    readonly ComboBox asset=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    readonly ComboBox unit=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    readonly Button refresh=new(){Text="Refresh"};
    readonly Label caption=new(){TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
    readonly Label status=new(){TextAlign=ContentAlignment.MiddleLeft,Tag="muted",AutoEllipsis=true};
    readonly Plot plot=new();
    readonly CancellationTokenSource life=new();
    ExchangeHistory? book,reference;
    string? requested;
    bool busy;
    internal CurrencyChart(string league,string initial,string? name)
    {
        this.league=league;
        requested=name;
        Text="OrbScope · Currency chart · "+league;
        StartPosition=FormStartPosition.CenterParent;
        Font=new Font("Segoe UI",10);
        ClientSize=new Size(788,478);
        MinimumSize=new Size(695,420);
        ShowInTaskbar=false;
        KeyPreview=true;
        var grid=new TableLayoutPanel { Dock=DockStyle.Fill,Padding=new Padding(16,12,16,12),ColumnCount=4,RowCount=6 };
        foreach(var w in new[]{24,42,19,15}) grid.ColumnStyles.Add(new(SizeType.Percent,w));
        foreach(var h in new[]{26,41,46,0,36,29}) grid.RowStyles.Add(h==0?new(SizeType.Percent,100):new(SizeType.Absolute,h));
        Controls.Add(grid);
        var labels=new[]{"Category","One unit of","Value in · F6"};
        for(int i=0;i<3;i++) grid.Controls.Add(new Label{Text=labels[i],Dock=DockStyle.Fill,Tag="muted"},i,0);
        Control[] selectors=[group,asset,unit,refresh];
        for(int i=0;i<4;i++){selectors[i].Dock=DockStyle.Fill;grid.Controls.Add(selectors[i],i,1);}
        void Wide(Control c,int row){c.Dock=DockStyle.Fill;grid.Controls.Add(c,0,row);grid.SetColumnSpan(c,4);}
        Wide(caption,2); Wide(plot,3); Wide(status,4);
        Wide(new Label {Text="poe.ninja   ·   Historical estimates from rounded changes. Gaps indicate missing data.",Tag="muted"},5);
        group.Items.AddRange(Market.Categories);
        group.SelectedIndex=0;
        unit.Items.AddRange(["Divine Orb","Exalted Orb","Chaos Orb"]);
        unit.SelectedIndex=Math.Max(0,Array.IndexOf(Market.Units,initial));
        asset.DropDownWidth=440;
        group.SelectedIndexChanged+=async (_,_)=>{requested=null;await LoadBook(false);};
        asset.SelectedIndexChanged+=(_,_)=>{if(!busy) DrawPrices();};
        unit.SelectedIndexChanged+=(_,_)=>{if(!busy) DrawPrices();};
        refresh.Click+=async (_,_)=>{requested=asset.Text;await LoadBook(true);};
        KeyDown+=(_,e)=>{
            if(e.KeyCode==Keys.Escape) { e.SuppressKeyPress=true; Close(); }
            else if(e.KeyData==Keys.F6){e.SuppressKeyPress=true;Cycle();}
        };
        Shown+=async (_,_)=>await LoadBook(false);
        Skin.Apply(this);
        LocalData.Remember(this,"chart");
    }
    internal void Cycle()=>unit.SelectedIndex=(unit.SelectedIndex+1)%Market.Units.Length;
    protected override void Dispose(bool disposing)
    {
        if(disposing && !life.IsCancellationRequested){life.Cancel();source.Dispose();life.Dispose();}
        base.Dispose(disposing);
    }
    async Task<ExchangeHistory> Read(string category,bool force)
    {
        var key=(league,category);
        if(cache.TryGetValue(key,out var saved) && DateTimeOffset.UtcNow-saved.Loaded<TimeSpan.FromMinutes(force?1:10)) return saved;
        var fresh=await source.History(league,category,life.Token);
        if(cache.Count>=20) cache.Remove(cache.MinBy(p=>p.Value.Loaded).Key);
        return cache[key]=fresh;
    }
    async Task LoadBook(bool force)
    {
        if(busy) return;
        busy=true;
        group.Enabled=asset.Enabled=refresh.Enabled=false;
        string category=group.Text;
        caption.Text="Loading "+category+" · "+league;
        status.Text="";
        asset.Items.Clear();
        plot.Set([], "");
        book=reference=null;
        try
        {
            book=await Read(category,force);
            if(IsDisposed || life.IsCancellationRequested) return;
            if(category!="Currency")
            {
                try {reference=await Read("Currency",force);}
                catch(Exception) when(!life.IsCancellationRequested) { /* allow primary quotes */ }
            }
        }
        catch(Exception) when(!life.IsCancellationRequested)
        {
            cache.TryGetValue((league,category),out book);
        }
        catch(OperationCanceledException) { return; }
        catch(ObjectDisposedException) { return; }
        if(IsDisposed || life.IsCancellationRequested) return;
        busy=false;
        group.Enabled=refresh.Enabled=true;
        if(book==null || book.Assets.Length==0){caption.Text="No prices available for "+category+" · "+league;return;}
        asset.Enabled=true;
        asset.Items.AddRange(book.Assets);
        var pick=book.Assets.FirstOrDefault(x=>x.Name.Equals(requested,StringComparison.OrdinalIgnoreCase));
        if(pick==null && !string.IsNullOrWhiteSpace(requested))
        {
            caption.Text=requested+" · not found in "+category;
            status.Text="Choose another category or select an asset above.";
            requested=null;
            return;
        }
        pick??=book.Assets.FirstOrDefault(x=>x.Id==(unit.SelectedIndex==0?"exalted":"divine") && category=="Currency")??
            book.Assets.FirstOrDefault(x=>!Market.Units.Contains(x.Id))??book.Assets[0];
        if(pick.Id==Market.Units[unit.SelectedIndex]) Cycle();
        asset.SelectedItem=pick;
        requested=null;
    }
    void DrawPrices()
    {
        if(book==null || asset.SelectedItem is not ExchangeHistory.Asset selected) return;
        string basis=Market.Units[unit.SelectedIndex],abbr=Market.Label(basis);
        var data=book.Prices(selected.Id,basis,reference);
        plot.Set(data,abbr);
        caption.Text=data[^1] is decimal now ? $"1 {selected.Name}   =   {Price(now)} {abbr}" : "No conversion available";
        var valid=data.OfType<decimal>().ToArray();
        if(valid.Length>1 && valid[0]>0 && data[^1]!=null)
        {
            double change=((double)valid[^1]/(double)valid[0]-1)*100;
            caption.Text+=$"      {change:+0.##;-0.##;0}%   ·   first available to latest";
        }
        var range=valid.Length>1?$"Low {Price(valid.Min())}    High {Price(valid.Max())} {abbr}":"No comparable history";
        status.Text=$"{range}    ·    {league}    ·    Loaded {book.Loaded.LocalDateTime:g}";
    }
    static string Price(decimal v)=>v.ToString(v>=1?"0.##":v>=.01m?"0.####":"G4");
    sealed class Plot : Control
    {
        decimal?[] values=[];
        int hover=-1;
        string unit="";
        int X(int i)=>98+(Width-132)*i/6;
        public Plot(){DoubleBuffered=true;ResizeRedraw=true;}
        internal void Set(decimal?[] data,string label){values=data;unit=label;hover=-1;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i=Math.Clamp((int)Math.Round((e.X-98)*6d/Math.Max(1,Width-132)),0,6);
            if(i!=hover){hover=i;Invalidate();}
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(Skin.Panel);
            var valid=values.OfType<decimal>().ToArray();
            if(valid.Length==0 || Width<200 || Height<100) return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int bottom=Height-38,top=42;
            double lo=(double)valid.Min(),hi=(double)valid.Max();
            var pad=hi>lo?(hi-lo)*.09:Math.Max(.000001,lo*.05);
            hi+=pad;lo=Math.Max(0,lo-pad);
            int Y(double v)=>top+(int)Math.Round((hi-v)/(hi-lo)*(bottom-top));
            void Label(string s,int x,int y,int width,Color color,TextFormatFlags align=TextFormatFlags.HorizontalCenter)=>
                TextRenderer.DrawText(g,s,Font,new Rectangle(x,y,width,Font.Height+4),color,align|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis);
            using var grid=new Pen(Color.FromArgb(78,Skin.Muted));
            using var stroke=new Pen(Skin.Gold,2.4f);
            using var dot=new SolidBrush(Skin.Gold);
            for(int j=0;j<=4;j++)
            {
                double v=lo+(hi-lo)*j/4;
                int y=Y(v);
                g.DrawLine(grid,X(0),y,X(6),y);
                Label(v.ToString(hi-lo>=1?"0.##":"G5"),4,y-Font.Height/2,85,Skin.Muted,TextFormatFlags.Right);
            }
            Point? previous=null;
            for(int i=0;i<values.Length;i++)
            {
                int x=X(i);
                Label(i==6?"Now":$"−{6-i}",x-30,bottom+7,60,Skin.Muted);
                if(values[i] is not decimal value){previous=null;continue;}
                var point=new Point(x,Y((double)value));
                if(previous.HasValue) g.DrawLine(stroke,previous.Value,point);
                int r=i==hover || i==6?5:3;
                g.FillEllipse(dot,x-r,point.Y-r,r*2,r*2);
                previous=point;
            }
            int focus=hover<0?6:hover;
            g.DrawLine(grid,X(focus),top,X(focus),bottom);
            var text=values[focus] is decimal price?Price(price)+" "+unit:"No data";
            Label((focus==6?"Latest":(6-focus)+" intervals ago")+"   ·   "+text,8,9,Width-16,Skin.Gold);
        }
    }
}
