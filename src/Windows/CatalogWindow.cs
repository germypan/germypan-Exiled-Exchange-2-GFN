namespace Gfn;

internal sealed class CatalogWindow : Form
{
    readonly ListBox list=new() {DisplayMember=nameof(CatalogItem.Label),IntegralHeight=false};
    internal CatalogItem? Selected=>list.SelectedItem as CatalogItem;
    internal int Count=>list.Items.Count;

    internal CatalogWindow()
    {
        Text="OrbScope · Path of Exile 2 catalog";
        Font=new Font("Segoe UI",10);
        StartPosition=FormStartPosition.CenterParent;
        Load+=(_,_)=>LocalData.Remember(this,"CatalogWindow");
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MinimizeBox=MaximizeBox=false;
        ClientSize=new Size(600,520);
        var search=new TextBox {PlaceholderText="Search by name or base type"};
        var category=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
        var count=new Label {TextAlign=ContentAlignment.MiddleLeft};
        var lookup=new Button {Text="Search prices",Tag=true,DialogResult=DialogResult.OK};
        var close=new Button {Text="Close",DialogResult=DialogResult.Cancel};
        search.SetBounds(16,16,382,30);
        category.SetBounds(408,16,176,30);
        list.SetBounds(16,58,568,398);
        count.SetBounds(16,468,300,36);
        lookup.SetBounds(325,468,148,36);
        close.SetBounds(483,468,101,36);
        Controls.AddRange([search,category,list,count,lookup,close]);
        AcceptButton=lookup;
        CancelButton=close;
        Skin.Apply(this);
        TradeWindow.ThemeScroll(list);
        var all=TradeCatalog.Items.OrderBy(x=>x.Label,StringComparer.OrdinalIgnoreCase).ToArray();
        var fragments=TradeCatalog.Fragments.Order().Select(name=>
            all.FirstOrDefault(x=>x.Type==name && x.Name==null && x.Disc==null) ?? new CatalogItem("map",name)).ToArray();
        category.Items.AddRange(["All","Fragments",..all.Select(x=>x.Category).Distinct().Order()]);
        void Filter()
        {
            var terms=search.Text.Replace('’',(char)39).Split(' ',StringSplitOptions.RemoveEmptyEntries);
            var rows=category.SelectedIndex switch {
                0=>all, 1=>fragments, _=>all.Where(x=>x.Category==category.Text).ToArray()
            };
            list.BeginUpdate();
            try {
                list.Items.Clear();
                list.Items.AddRange(rows.Where(x=>terms.All(t=>x.Label.Replace('’',(char)39)
                    .Contains(t,StringComparison.OrdinalIgnoreCase))).ToArray());
                lookup.Enabled=Count>0;
                if(Count>0) list.SelectedIndex=0;
                count.Text=$"{Count:N0} matches · No modifier filters";
            } finally { list.EndUpdate(); }
        }
        category.SelectedIndexChanged+=(_,_)=>Filter();
        search.TextChanged+=(_,_)=>Filter();
        list.MouseDoubleClick+=(_,e)=>{if(list.IndexFromPoint(e.Location)>=0) lookup.PerformClick();};
        category.SelectedIndex=0;
    }
}

internal sealed partial class BridgeWindow
{
    async void OpenCatalog()
    {
        using var chooser=new CatalogWindow();
        if(chooser.ShowDialog(this)!=DialogResult.OK || chooser.Selected is not {} choice) return;
        if(marketLeague.SelectedIndex<0) { notice.Text="Select a league first."; return; }
        var league=marketLeague.Text;
        var token=BeginSearch();
        var query=choice.Search();
        var panel=results=new TradeWindow(choice.Label,query,(_,_)=>{});
        panel.TradeLink=(_,_,_)=>Task.FromResult(Trade.FilterLink(league,query));
        panel.Restyle(preferences);
        panel.BindMarket(trade,token,canApply:false);
        panel.UpdateResults(query,null,"Looking up listings in "+league+"…");
        showResults.Enabled=true;
        OpenResults();
        try {
            var found=await trade.Search(league,query,token,seconds=>panel.MarketWait(seconds,trade.ServerLimited,trade.WaitSource));
            if(!token.IsCancellationRequested && !panel.IsDisposed)
                panel.UpdateResults(query,found,$"Catalog · {league} · {found.Total:N0} listings · No modifier filters");
        } catch(Exception ex) {
            if(!token.IsCancellationRequested && !panel.IsDisposed)
                panel.UpdateResults(query,null,ex.Message);
        }
    }
}
