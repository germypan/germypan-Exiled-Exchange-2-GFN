using System.Diagnostics;

namespace Gfn;

sealed class TradeWindow : Form
{
    readonly bool itemOverlay;
    OverlayInput? outside;
    ContextMenuStrip? openMenu;
    bool overlay,placementLoaded;
    IntPtr overlayGame;
    internal bool Dismissed {get;private set;}
    internal bool InsideOverlay(Point point) => Bounds.Contains(point) ||
        openMenu is {Visible:true} menu && (menu.Bounds.Contains(point) || menu.Items.OfType<ToolStripMenuItem>().Any(i=>i.HasDropDownItems && i.DropDown.Visible && i.DropDown.Bounds.Contains(point)));
    bool retiring;
    internal string ItemText="";
    Advisor.Sample[] observations=[];
    readonly Button priceChart=new(){Text="Chart",Dock=DockStyle.Right,Width=100,Visible=false};
    internal void EnableChart(Action<string?> open,string? name=null)
    {
        priceChart.Visible=true;
        priceChart.Click+=(_,_)=>open(name??(offers.SelectedItems.Count>0?offers.SelectedItems[0].Text:offers.Items.Count>0?offers.Items[0].Text:null));
    }
    bool Inactive => retiring || IsDisposed || Disposing || filters is {IsDisposed:true} or {Disposing:true};
    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if(Inactive) return;
        ages.Enabled=Visible && offers.Parent!=null && !offers.IsDisposed && offers.Columns.Count==5;
        if(ages.Enabled) RefreshAges();
        outside?.Dispose();
        outside=null;
        if(!overlay) return;
        Dismissed=!Visible;
        if(Visible) outside=OverlayInput.Outside(this,overlayGame);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing && !retiring)
        {
            retiring=true;
            revision++;
            outside?.Dispose();
            outside=null;
            ages.Dispose();
            pacing.Dispose();
            openMenu?.Dispose();
            filters.Retire();
            if(offers.Parent==null) offers.Dispose();
        }
        base.Dispose(disposing);
    }
    internal event Action<ItemPanelSize>? PanelResized;
    ItemPanelSize? preferred;
    Size beforeResize;
    Rectangle overlayBar;
    bool arranging;
    int Px(int units) => (int)Math.Round(units*DeviceDpi/96d);

    int FixedHeight => layout.Padding.Vertical+(int)Math.Ceiling(
        layout.RowStyles[0].Height+layout.RowStyles[1].Height+layout.RowStyles[3].Height);
    int GridHeight => filters.Rows.Count==0 ? 0 :
        filters.ColumnHeadersHeight + filters.Margin.Vertical + 4 + filters.Rows.Count*(filters.Font.Height+16);

    void ArrangeRows()
    {
        if (Inactive || !itemOverlay || arranging || WindowState==FormWindowState.Minimized) return;
        arranging=true;
        try
        {
            // Reserve room for the listings header and several prices. Only compact
            // the rows when the natural row height would require scrolling.
            int available=Math.Max(0,ClientSize.Height-FixedHeight-Px(146));
            int grid=Math.Min(GridHeight,available);
            if (filters.Rows.Count>0)
            {
                int rowHeight=Math.Clamp((grid-filters.ColumnHeadersHeight-filters.Margin.Vertical-4)/filters.Rows.Count,
                    filters.Font.Height+6,filters.Font.Height+16);
                if (filters.Rows[0].Height!=rowHeight)
                    foreach(DataGridViewRow row in filters.Rows) row.Height=rowHeight;
            }
            var rowStyle=layout.RowStyles[2];
            rowStyle.SizeType=SizeType.Absolute;
            if (rowStyle.Height!=grid) rowStyle.Height=grid;
        }
        finally { arranging=false; }
    }

    void FitItems(Rectangle area)
    {
        if (Inactive || !itemOverlay || WindowState!=FormWindowState.Normal) return;
        int fixedWidth=layout.Padding.Horizontal+filters.Margin.Horizontal+Px(20)+
            filters.Columns.Cast<DataGridViewColumn>().Where(c=>c.Index!=1).Sum(c=>c.Width);
        int longest=current.Mods.Select(m=>TextRenderer.MeasureText(m.Name.Trim(),filters.Font).Width).DefaultIfEmpty().Max();
        int width=preferred is { Width: >0 and <32768 } p ? Px(p.Width) :
            Math.Clamp(fixedWidth+longest,Px(825),Px(1080));
        int h=preferred is { Height: >0 and <32768 } s ? s.Height : 700;
        int maxWidth=Math.Max(1,area.Width-24), maxHeight=Math.Max(1,area.Height-24);
        MinimumSize=new Size(Math.Min(Px(690),maxWidth),Math.Min(Px(405),maxHeight));
        int listings=preferred.HasValue ? 146 : 265;
        var target=SizeFromClientSize(new Size(width,Math.Max(Px(h),FixedHeight+GridHeight+Px(listings))));
        target=new Size(Math.Min(target.Width,maxWidth),Math.Min(target.Height,maxHeight));
        var x=Math.Clamp(Left,area.Left,area.Right-target.Width);
        var y=Math.Clamp(Top,area.Top,area.Bottom-target.Height);
        Bounds=BarPosition.Avoid(new Rectangle(x,y,target.Width,target.Height),area,overlayBar);
        ArrangeRows();
    }
    readonly FilterGrid filters;
    readonly TableLayoutPanel layout;
    readonly PriceLabel estimate = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
        AutoEllipsis = true, Tag = "gold", Visible = false };
    readonly FlowLayoutPanel buttons;
    readonly Button dismiss = new() { Text="Hide", AutoSize=true };
    internal string EstimateText => estimate.Text;
    readonly ListView offers = new() { Scrollable=true,ShowItemToolTips=true,Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
    readonly PriceLabel summary = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    readonly Button more = new() { Text="+10",AutoSize=true,Visible=false };
    readonly System.Windows.Forms.Timer pacing=new() { Interval=500 };
    Trade? marketClient;
    CancellationToken lookup;
    Listings? displayedPage;
    bool loadingPage;
    internal void BindMarket(Trade client,CancellationToken token,bool canApply=true)
    {
        itemSearch=canApply;
        marketClient=client;
        lookup=token;
        pacing.Start();
        RefreshPacing();
    }
    void RefreshPacing()
    {
        if(Inactive || marketClient==null || !Visible) return;
        var wait=marketClient.WaitSeconds();
        apply.Text=wait>0 ? $"Apply ({wait}s)" : "Apply filters";
        apply.Enabled=wait==0 && !loadingPage && itemSearch;
        var delay=marketClient.WaitSeconds(true);
        more.Text=delay>0 ? $"+10 ({delay}s)" : "+10";
        more.Enabled=!loadingPage && delay==0;
    }
    bool itemSearch=true;
    async void NextPage(object? sender,EventArgs e)
    {
        if(Inactive || loadingPage || dirty || marketClient==null || displayedPage is not {HasMore:true} page) return;
        var version=revision;
        var token=lookup;
        loadingPage=true;
        RefreshPacing();
        try
        {
            var next=await marketClient.More(page,token);
            if(Inactive || token.IsCancellationRequested || version!=revision) return;
            UpdateResults(current,next,$"{next.Offers.Length} priced listings out of {next.Total} results in {next.League}.");
            if(offers.Items.Count>page.Offers.Length) offers.EnsureVisible(page.Offers.Length);
        }
        catch(Exception ex)
        {
            if(!Inactive && !token.IsCancellationRequested && version==revision)
                summary.Text=ex is TradeError ? ex.Message : "Could not load additional listings.";
        }
        finally { loadingPage=false; RefreshPacing(); }
    }
    readonly Button apply = new() { Text = "Apply filters", AutoSize = true };
    readonly Button site = new() { Text = "Open trade", AutoSize = true };
    readonly Button reset = new() { Text = "Reset", AutoSize = true };
    string? link;
    internal Func<Query,FilterEdit[]?,SearchOptions,Task<string>>? TradeLink;
    readonly System.Windows.Forms.Timer ages=new() { Interval=15000 };
    void RefreshAges()
    {
        if(Inactive || offers.IsDisposed) return;
        var now=DateTimeOffset.UtcNow;
        foreach(ListViewItem row in offers.Items)
            if(row.Tag is Offer offer) row.SubItems[2].Text=offer.Listed(now);
    }
    int revision;
    bool opening;
    bool updating, dirty;
    LinkLabel? toggleMods;
    IEnumerable<DataGridViewCell> ModChecks() => filters.Rows.Cast<DataGridViewRow>()
        .Where(r=>r.Visible && !r.Cells[0].ReadOnly).Select(r=>r.Cells[0]);

    void RefreshModLink()
    {
        if(toggleMods==null || Inactive) return;
        toggleMods.Visible=ModChecks().Any();
        toggleMods.Text=ModChecks().All(c=>c.Value is true)?"Deselect all mods":"Select all mods";
        toggleMods.LinkColor=Skin.Gold;
        toggleMods.ActiveLinkColor=Skin.Text;
    }

    internal void ToggleMods()
    {
        if(Inactive || updating || !filters.EndEdit()) return;
        var checks=ModChecks().ToArray();
        if(checks.Length==0) return;
        bool enable=checks.Any(c=>c.Value is not true);
        updating=true;
        try { foreach(var cell in checks) cell.Value=enable; }
        finally { updating=false; }
        FiltersChanged();
    }

    void FiltersChanged()
    {
        if(Inactive || updating) return;
        RefreshModLink();
        revision++;
        dirty=true;
        more.Visible=false;
        link=null;
        summary.Text="Filters changed. Click Apply filters to refresh.";
        site.Enabled=TradeLink!=null;
    }
    internal bool CanBroaden=>!Inactive && !dirty && !Dismissed && !filters.IsCurrentCellInEditMode;
    internal void ProgressiveStatus(string message) { if(CanBroaden) summary.Text=message; }
    internal SearchOptions Options { get; private set; } = new();
    readonly Button ee2 = new() { Text="EE2 ▾", AutoSize=true };
    readonly Mod[] unread;
    Query current = null!;
    void SearchMenu(Action<FilterEdit[]?,bool> search)
    {
        var menu = new ContextMenuStrip { BackColor=Skin.Panel, ForeColor=Skin.Gold, ShowImageMargin=false, ShowCheckMargin=true };
        menu.Closed += (_,_) => { if (!Inactive && IsHandleCreated) BeginInvoke(new Action(menu.Dispose)); };
        void Choice(string name, bool chosen, SearchOptions next, bool preserve=false)
        {
            var entry = new ToolStripMenuItem(name) { Checked=chosen, Enabled=!chosen };
            entry.Click += (_,_) =>
            {
                FilterEdit[]? edits=null;
                if (preserve && current.Mods.Length>0)
                {
                    edits=filters.Read(out var error);
                    if (edits==null) { summary.Text=error; return; }
                }
                Options=next;
                search(edits,false);
            };
            menu.Items.Add(entry);
        }
        if(current.Switches is {Count:>0} switches)
        {
            var parameters=new ToolStripMenuItem("Item filters");
            menu.Items.Add(parameters);
            foreach(var (id,on) in switches)
            {
                var label=id switch {
                    "searchRelaxed"=>"Search by category", "rarity"=>"Match rarity",
                    "corrupted"=>"Corrupted", "uncorrupted"=>"Not corrupted",
                    "notFractured"=>"Not fractured","foil"=>"Foil","unidentified"=>"Unidentified",
                    "veiled"=>"Unrevealed modifiers","ultimatumHint"=>"Trial reward",
                    "mirrored"=>"Include mirrored","sanctified"=>"Include sanctified",
                    "awardedAscendancyPoints"=>"Ascendancy points", _=>id };
                var option=new ToolStripMenuItem(label) {Checked=on};
                option.Click+=(_,_)=>{
                    var edits=filters.Read(out var error);
                    if(edits==null){summary.Text=error;return;}
                    var updated=new Dictionary<string,bool>(Options.Switches??new());
                    updated[id]=!on;
                    Options=Options with {Switches=updated};
                    search(edits,false);
                };
                parameters.DropDownItems.Add(option);
            }
        }
        foreach(var id in current.Presets ?? [])
        {
            var name=id switch { "filters.preset_pseudo"=>"Pseudo", "filters.preset_base_item"=>"Base Item",
                "filters.preset_exact"=>"Exact", _=>id };
            Choice(name,current.Active==id,Options with { Preset=id });
        }
        menu.Items.Add(new ToolStripSeparator());
        Choice("No modifiers",Options.None,Options with { All=false,None=true });
        Choice("EE2 default mods",!Options.All && !Options.None,Options with { All=false,None=false });
        Choice("All visible mods",Options.All,Options with { All=true,None=false });
        menu.Items.Add(new ToolStripSeparator());
        foreach(var n in new[]{0,5,10,20})
            Choice($"Stat range · {n}%",Options.Range==n,Options with { Range=n });
        menu.Items.Add(new ToolStripSeparator());
        foreach(var (id,name) in new[]{("securable","Instant"),("available","Available"),("online","Online"),("any","Any")})
            Choice(name,current.Listing==id,Options with { Listing=id },true);
        menu.Items.Add(new ToolStripSeparator());
        Choice(Options.Collapse ? "Show all sellers' listings" : "Group by seller",false,Options with { Collapse=!Options.Collapse },true);
        openMenu=menu;
        menu.Closed+=(_,_)=>openMenu=null;
        menu.Show(ee2,new Point(0,ee2.Height));
    }

    internal TradeWindow(string label, Query query, Action<FilterEdit[]?,bool> search, bool itemOverlay=false, SearchOptions? defaults=null)
    {
        Options=defaults??new();
        this.itemOverlay = itemOverlay;
        Load+=(_,_)=>{ if(!overlay) LocalData.Remember(this,itemOverlay?"item-dialog":"results-dialog"); };
        unread=(query.Unread??[]).Select(line=>new Mod(-1,line,false,null,null,Tag:"unread")).ToArray();
        filters = new FilterGrid(query.Mods) { ListingsView=offers };
        foreach (var scroll in filters.Controls.OfType<ScrollBar>()) ThemeScroll(scroll);
        ThemeScroll(offers);
        Text = "OrbScope · " + (query.Ocr==null?"":query.Ocr+" · "+ScanReview.Status(query)+" · ") + label;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(825, 700);
        MinimumSize = new Size(690, 405);
        layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1, Padding = new Padding(12) };
        layout.RowStyles.Add(new(SizeType.Absolute, 55));
        layout.RowStyles.Add(new(SizeType.Absolute, itemOverlay?72:44));
        layout.RowStyles.Add(new(SizeType.Percent, 55));
        layout.RowStyles.Add(new(SizeType.Absolute, 48));
        layout.RowStyles.Add(new(SizeType.Percent, 45));
        buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        var tribute=query.TributeCost;
        current=query;
        ee2.Visible=query.Presets is { Length: >0 };
        ee2.Click += (_,_) => SearchMenu(search);
        buttons.Controls.AddRange([ee2, apply, reset, site, dismiss, more]);
        more.Click+=NextPage;
        pacing.Tick+=(_,_)=>RefreshPacing();
        Shown+=(_,_)=>RefreshPacing();
        if(query.ScreenText is string captured) {
            var details=new Button {Text="OCR",AutoSize=true};
            details.Click+=(_,_)=> {
                using var dialog=new Form {Text="OrbScope · "+query.Ocr+" · "+ScanReview.Status(query),StartPosition=FormStartPosition.CenterParent,
                    Width=680,Height=550,ShowInTaskbar=false};
                dialog.Controls.Add(new TextBox {Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,
                    Dock=DockStyle.Fill,BackColor=Skin.Panel,ForeColor=Skin.Text,Font=Font,
                    Text=(captured+(unread.Length==0?"":"\nUnconfirmed · excluded from trade\n"+
                        string.Join("\n",unread.Select(m=>m.Name)))).ReplaceLineEndings()});
                dialog.ShowDialog(this);
            };
            buttons.Controls.Add(details);
        }
        dismiss.Click += (_,_)=> Hide();
        apply.Tag = true;
        summary.Tag = "muted";
        var header = new Panel { Dock=DockStyle.Fill, Margin=Padding.Empty };
        header.Controls.Add(priceChart);
        if(query.Body.ValueKind==System.Text.Json.JsonValueKind.Object || query.Mods.Length>0)
        {
            var advice=new Button {Text="Advisor",Dock=DockStyle.Right,Width=100};
            advice.Click+=(_,_)=>Advisor.Show(this,current with {TributeCost=tribute},dirty?null:displayedPage,dirty?[]:observations,ItemText,marketClient,lookup);
            header.Controls.Add(advice);
        }
        var heading=query.TotalDps is >0 ? $"{label}   ·   {query.TotalDps:0.##} DPS" : label;
        header.Paint += (_,e) => Skin.Banner(e.Graphics,new Rectangle(0,0,Math.Max(1,header.Width-header.Controls.Cast<Control>().Count(c=>c.Visible)*102),header.Height),heading);
        offers.GridLines = false;
        offers.OwnerDraw = true;
        offers.DrawColumnHeader += (_,e) =>
        {
            using var brush = new SolidBrush(Skin.Button);
            e.Graphics.FillRectangle(brush,e.Bounds);
            if (e.Header!.Text.StartsWith("Value (") &&
                CurrencyArt.Draw(e.Graphics,e.Header.Text,Font,Skin.Gold,e.Bounds,false,true)) return;
            TextRenderer.DrawText(e.Graphics,e.Header!.Text,Font,e.Bounds,Skin.Gold,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        };
        offers.DrawItem += (_,e) => { if (offers.View != View.Details) e.DrawDefault=true; };
        offers.DrawSubItem += (_,e) =>
        {
            using var brush = new SolidBrush(e.Item!.Selected ? Skin.Highlight : e.ItemIndex%2==0 ? Skin.Panel : Skin.Ink);
            e.Graphics.FillRectangle(brush,e.Bounds);
            if ((e.ColumnIndex==1 && offers.Columns[1].Text=="Currency" || e.ColumnIndex==2 && offers.Columns[2].Text=="Per unit") &&
                CurrencyArt.Draw(e.Graphics,e.SubItem!.Text ?? "",Font,Skin.Gold,e.Bounds,false,true)) return;
            TextRenderer.DrawText(e.Graphics,e.SubItem!.Text,Font,e.Bounds,e.ColumnIndex<2 ? Skin.Gold : Skin.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        };
        ages.Tick+=(_,_)=>RefreshAges();
        offers.Columns.Add("Price", 72);
        offers.Columns.Add("Currency", 96);
        offers.Columns.Add("Listed", 106);
        offers.Columns.Add("Item", 218);
        offers.Columns.Add("Seller", 185);
        offers.ClientSizeChanged += (_,_)=>FitLastColumn();
        offers.ColumnWidthChanged += (_,e)=> { if(e.ColumnIndex<3) FitLastColumn(); };
        Shown += (_,_)=>FitLastColumn();
        layout.Controls.Add(header,0,0);
        var info=new Panel {Dock=DockStyle.Fill,Margin=Padding.Empty};
        info.Controls.Add(summary);
        if(itemOverlay)
        {
            var legend=new Panel {Dock=DockStyle.Bottom,Height=24};
            toggleMods=new LinkLabel {Dock=DockStyle.Right,Width=125,TextAlign=ContentAlignment.MiddleRight,
                LinkBehavior=LinkBehavior.AlwaysUnderline,UseCompatibleTextRendering=false};
            toggleMods.LinkClicked+=(_,_)=>ToggleMods();
            legend.Controls.Add(toggleMods);
            RefreshModLink();
            legend.Paint+=(_,e)=>{
                var labels=new (string,Color)[]{("Roll",Skin.Muted),("● <50%",Color.PeachPuff),
                    ("● 50–79%",Color.LightSkyBlue),("● 80–99%",Color.LightGreen),("★ 100%",Color.Gold),
                    ("  |   Tier",Skin.Muted),("T1",Color.Gold),("T2",Color.LightSkyBlue),("T3+",Skin.Text),("— unknown",Skin.Muted)};
                var x=4;
                foreach(var (text,ink) in labels)
                {
                    var w=TextRenderer.MeasureText(text,Font).Width+(legend.Width<Px(720)?1:5);
                    TextRenderer.DrawText(e.Graphics,text,Font,new Rectangle(x,0,w,legend.Height),ink,TextFormatFlags.VerticalCenter);
                    x+=w;
                }
            };
            info.Controls.Add(legend);
        }
        layout.Controls.Add(info,0,1);
        layout.Controls.Add(filters,0,2);
        layout.Controls.Add(buttons,0,3);
        layout.Controls.Add(offers,0,4);
        Controls.Add(layout);
        if (query.Mods.Length == 0)
        {
            layout.RowStyles[2].Height = 0;
            filters.Visible = false;
        }
        Skin.Apply(this);
        apply.Enabled = reset.Enabled = query.Mods.Length != 0;
        site.Enabled = false;
        KeyPreview = true;
        KeyDown += (_,e)=> { if (e.KeyCode == Keys.Escape && !filters.IsCurrentCellInEditMode) Hide(); };
        apply.Click += (_,_) =>
        {
            var changes = filters.Read(out var error);
            if (changes == null) { summary.Text = error; return; }
            search(changes,true);
        };
        reset.Click += (_,_) => { Options=defaults??new(); search(null,false); };
        site.Click += async (_,_) =>
        {
            if(opening || (filters.IsCurrentCellInEditMode && !filters.EndEdit())) return;
            var copyOnly=ModifierKeys.HasFlag(Keys.Shift);
            opening=true;
            try
            {
                var url=link;
                if(url==null && TradeLink!=null)
                {
                    FilterEdit[]? changes=null;
                    if(dirty)
                    {
                        changes=filters.Read(out var error);
                        if(changes==null) {summary.Text=error;return;}
                    }
                    var version=revision;
                    url=await TradeLink(current,changes,Options);
                    if(IsDisposed || !Visible || version!=revision) return;
                }
                if(url==null) return;
                if(!Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme!="https" ||
                    uri.Host!="www.pathofexile.com" || !uri.AbsolutePath.StartsWith("/trade2/search/poe2/"))
                    throw new TradeError("Invalid trade URL.");
                if(copyOnly)
                {
                    Clipboard.SetText(url);
                    summary.Text="Trade link copied.";
                    return;
                }
                bool launched=false;
                try { launched=await Windows.System.Launcher.LaunchUriAsync(uri); }
                catch(Exception) { /* Fall back to the default desktop URL handler. */ }
                if(!launched) Process.Start(new ProcessStartInfo(url) { UseShellExecute=true,Verb="open" });
                if(!IsDisposed && overlay) Hide();
            }
            catch(Exception ex)
            {
                if(!IsDisposed) summary.Text=ex is TradeError ? ex.Message : "Could not open the browser. Shift + Open trade copies the link.";
            }
            finally {opening=false;}
        };
        filters.CellValueChanged += (_,_) => FiltersChanged();
        filters.CellBeginEdit += (_,_) => summary.Text = "Min and Max are optional. Leave a field blank for no limit.";
        filters.Restyle();
        if (itemOverlay)
        {
            ClientSizeChanged+=(_,_)=>ArrangeRows();
            Shown+=(_,_)=>FitItems(Screen.FromControl(this).WorkingArea);
            ResizeBegin+=(_,_)=>beforeResize=ClientSize;
            ResizeEnd+=(_,_)=>
            {
                if (WindowState!=FormWindowState.Normal || ClientSize==beforeResize) return;
                preferred=new ItemPanelSize((int)Math.Round(ClientSize.Width*96d/DeviceDpi),
                    (int)Math.Round(ClientSize.Height*96d/DeviceDpi));
                PanelResized?.Invoke(preferred.Value);
            };
        }
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode, ExactSpelling=true)]
    static extern int SetWindowTheme(IntPtr hwnd, string? app, string? classes);

    internal static void ThemeScroll(Control control)
    {
        void Apply()
        {
            if (control.IsHandleCreated && OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))
                SetWindowTheme(control.Handle,SystemInformation.HighContrast ? null : "DarkMode_Explorer",null);
        }
        control.HandleCreated += (_,_) => Apply();
        Apply();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyCaption();
    }

    void ApplyCaption() => ApplyCaption(this);
    internal static void ApplyCaption(Form form)
    {
        if (!form.IsHandleCreated || !OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)) return;
        // DWM expects COLORREF. Keep the system caption controls and resize frame.
        void Set(int attribute, int value) =>
            DwmSetWindowAttribute(form.Handle,attribute,ref value,sizeof(int));
        bool contrast = SystemInformation.HighContrast;
        Set(20,contrast ? 0 : 1); // immersive dark mode
        Set(34,contrast ? -1 : ColorTranslator.ToWin32(Skin.Edge));
        Set(35,contrast ? -1 : ColorTranslator.ToWin32(Skin.Ink));
        Set(36,contrast ? -1 : ColorTranslator.ToWin32(Skin.Gold));
    }

    internal void Restyle(Preferences p)
    {
        if(Inactive) return;
        Skin.Apply(this);
        filters.Restyle();
        RefreshModLink();
        preferred=p.ItemPanel;
        if (itemOverlay && Visible) FitItems(Screen.FromControl(this).WorkingArea);
        Opacity = (itemOverlay ? p.ItemOpacity : p.Opacity) / 100d;
        ApplyCaption();
    }

    internal void ShowOverlay(Point cursor, Rectangle bar,IntPtr game=default)
    {
        if(Inactive) return;
        var area = Screen.FromPoint(cursor).WorkingArea;
        StartPosition = FormStartPosition.Manual;
        overlay=true;
        overlayGame=game;
        overlayBar=bar;
        if (itemOverlay) FitItems(area);
        else Size = new Size(Math.Min(Width,area.Width-24),Math.Min(Height,area.Height-40));
        TopMost = BridgeWindow.OverlayPinned;
        ShowInTaskbar = false;
        int left = cursor.X < area.Left + area.Width / 2 ? area.Right - Width - 12 : area.Left + 12;
        Bounds = BarPosition.Avoid(new Rectangle(Math.Max(area.Left,left), area.Top+20, Width, Height),area,bar);
        if(!Visible && !placementLoaded)
        {
            LocalData.Remember(this,itemOverlay?"item":"results",itemOverlay);
            if(!area.Contains(Bounds) || Bounds.IntersectsWith(bar))
                Bounds=BarPosition.Avoid(new Rectangle(Math.Max(area.Left,left),area.Top+20,Width,Height),area,bar);
            placementLoaded=true;
        }
        Show();
        OverlayInput.FocusPanel(this,overlayGame);
    }

    protected override bool ShowWithoutActivation => !overlay || overlayGame==IntPtr.Zero || GameInput.Active!=overlayGame;
    // A unit estimate is not a listing: do not create a seller or a fake trade link.
    // The native list header paints its unused right edge in the system colour.
    void FitLastColumn()
    {
        if (offers.IsDisposed || !offers.IsHandleCreated || offers.Columns.Count is not (4 or 5)) return;
        int last=offers.Columns.Count-1;
        int available=offers.ClientSize.Width;
        for(int i=0;i<last;i++) available-=offers.Columns[i].Width;
        int width=Math.Max(85*DeviceDpi/96,available);
        if(offers.Columns[last].Width!=width) offers.Columns[last].Width=width;
    }

    internal void ShowCurrencies(string message, string[][] rows, string unit)
    {
        offers.Items.Clear();
        summary.Text = message;
        apply.Visible = reset.Visible = site.Visible = false;
        offers.Columns.Clear();
        offers.Columns.Add("Currency", 250);
        offers.Columns.Add("Stack", 75);
        offers.Columns.Add("Per unit", 140);
        offers.Columns.Add("Value (" + Icons.Market.Label(unit) + ")", 170);
        foreach (var row in rows) offers.Items.Add(new ListViewItem(row));
        FitLastColumn();
    }

    internal string MarketWait(int seconds,bool limited,string source="Trade")
    {
        var duration=seconds>=60 ? $"{seconds/60}m {seconds%60:00}s" : $"{seconds}s";
        var message=seconds<=0 ? "Looking up listings…" : limited
            ? $"{source} · server pause {duration}"
            : $"Local pacing · next request in {duration}";
        if(!Inactive) summary.Text=message;
        return message;
    }

    internal void UpdateEstimate(string message)
    {
        if(Inactive) return;
        if (estimate.Parent != null)
        {
            estimate.Text = message;
            return;
        }
        layout.SuspendLayout();
        layout.Controls.Remove(offers);
        filters.ListingsView=null;
        layout.Controls.Add(estimate,0,4);
        link = null;
        site.Enabled = false;
        apply.Visible = reset.Visible = site.Visible = false;
        filters.Visible = offers.Visible = false;
        layout.RowStyles[2].Height = 0;
        summary.Text = "Unit estimate";
        estimate.Text = message;
        estimate.Visible = true;
        estimate.BringToFront();
        MinimumSize = new Size(390,230);
        ClientSize = new Size(460*DeviceDpi/96,240*DeviceDpi/96);
        layout.ResumeLayout(true);
    }

    internal void UpdateResults(Query query, Listings? results, string message)
    {
        if(Inactive) return;
        updating = true;
        if (results == null || (!dirty && results.Relaxed!=null && current!=query))
        {
            revision++;
            current=query;
            filters.Visible=query.Mods.Length>0;
            if (!itemOverlay) layout.RowStyles[2].Height=query.Mods.Length>0 ? 55 : 0;
            apply.Enabled=TradeLink!=null || query.Mods.Length>0;
            reset.Enabled=query.Mods.Length>0 || query.Presets!=null;
            filters.Fill(query.Mods);
            if (itemOverlay && Visible) FitItems(Screen.FromControl(this).WorkingArea);
            dirty = false;
        }
        updating = false;
        RefreshModLink();
        displayedPage=results;
        observations=dirty?[]:Advisor.Observe(query,results);
        more.Visible=!dirty && results is {HasMore:true} && marketClient!=null;
        RefreshPacing();
        summary.Text = dirty ? "Filters changed. Click Apply filters to refresh." : message;
        link = dirty ? null : results?.PageUrl ?? results?.Link;
        site.Enabled = link != null || TradeLink!=null;
        offers.Items.Clear();
        if (results == null) { FitLastColumn(); return; }
        if(!dirty && results.FromCache) summary.Text="Cached · "+message;
        var basis=results.Offers.Select(o=>o.Currency).Distinct().ToDictionary(c=>c,c=>results.Reference(c));
        bool Outlier(Offer o)=>basis[o.Currency] is decimal median && (o.Amount<median/3 || o.Amount/3>median);
        int excluded=results.Offers.Count(Outlier);
        if (!dirty && results.Offers.Length>0)
        {
            string detail=results.Relaxed==null?summary.Text:"Similar · "+results.Relaxed;
            summary.Text=(results.Relaxed==null?"":"≈ ")+results.PricingText(Icons.Market.Label)+"\n"+
                (excluded==0?"":$"{excluded} outliers hidden · ")+detail;
        }
        var now=DateTimeOffset.UtcNow;
        for(int i=0;i<results.Offers.Length;i++)
        {
            var offer=results.Offers[i];
            if(Outlier(offer)) continue;
            var listed=results.RelativeDates?.ElementAtOrDefault(i)??offer.Listed(now);
            offers.Items.Add(new ListViewItem(new[]{offer.Amount.ToString("0.########"),Icons.Market.Label(offer.Currency),listed,offer.Name,offer.Seller}) {
                Tag=offer
            });
        }
        FitLastColumn();
    }
}
