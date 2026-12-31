namespace Gfn;

sealed class SettingsWindow : Form
{
    readonly ComboBox localItems = Choose(Preferences.LocalKeys.Select(n=>Preferences.LocalLabel(n,false)).ToArray());
    readonly ComboBox localCurrency = Choose(Preferences.LocalKeys.Select(n=>Preferences.LocalLabel(n,true)).ToArray());
    readonly ComboBox key = Choose(Preferences.Keys.Select(c=>"Ctrl+Alt+"+c).ToArray());
    readonly ComboBox currencyKey = Choose(Preferences.Keys.Select(c=>"Ctrl+Alt+"+c).ToArray());
    readonly ComboBox palette = Choose(["Obsidian · Gold", "Ember · Copper", "Slate · Silver"]);
    readonly ComboBox pricesAs = Choose(["Abbreviations","Currency icons"]);
    readonly ComboBox unit = Choose(["Divine Orb","Exalted Orb","Chaos Orb"]);
    readonly ComboBox results = Choose(["Filters and listings","Price notification only"]);
    readonly ComboBox local = Choose(["Native · Ctrl+C", "Screen OCR"]);
    readonly CheckBox cloud = new() { Text = "GeForce NOW · OCR" };
    readonly CheckBox browser = new() { Text = "Browsers · OCR" };
    readonly CheckBox autoUpdate = new() { Text = "Auto-update from GitHub" };
    readonly CheckBox withoutMods = new() { Text = "Start with mods unchecked" };
    readonly CheckBox extra = new() { Text = "Allow OCR shortcut in other windows (no clipboard)" };
    readonly CheckBox hot = new() { Text = "Enable in-game shortcuts" };
    readonly CheckBox bar = new() { Text = "Show floating status bar" };
    readonly CheckBox overlayTop = new() { Text = "Keep overlays on top" };
    readonly CheckBox top = new() { Text = "Keep main window on top" };
    readonly CheckBox icons = new() { Text = "Icon fallback for OCR" };
    readonly NumericUpDown itemOpacity = new() { Minimum=65, Maximum=100, Increment=1 };
    readonly NumericUpDown opacity = new() { Minimum=65, Maximum=100, Increment=5 };
    readonly NumericUpDown seconds = new() { Minimum=2, Maximum=20 };
    readonly NumericUpDown barScale = new() { Minimum=60, Maximum=200, Increment=5 };
    readonly NumericUpDown barOpacity = new() { Minimum=20, Maximum=100, Increment=5 };
    readonly Label error = new() { Tag="accent", TextAlign=ContentAlignment.MiddleLeft };
    readonly string league;
    BarPosition? barLocation;
    ItemPanelSize? itemPanel;
    internal Preferences Value => new()
    {
        Key = Preferences.Keys[key.SelectedIndex].ToString(),
        CurrencyKey = Preferences.Keys[currencyKey.SelectedIndex].ToString(), Shortcut = hot.Checked, Pin = top.Checked, OverlayOnTop = overlayTop.Checked,
        LocalItemKey = Preferences.LocalKeys[localItems.SelectedIndex], LocalCurrencyKey = Preferences.LocalKeys[localCurrency.SelectedIndex],
        LocalOcr = local.SelectedIndex == 1, CloudOcr = cloud.Checked,
        BrowserOcr = browser.Checked, AutoUpdate = autoUpdate.Checked, StartWithoutMods = withoutMods.Checked, ExtraOcrWindows = extra.Checked, FloatingBar = bar.Checked, BarLocation = barLocation, ItemPanel = itemPanel,
        Theme = palette.SelectedIndex switch { 1 => "Ember", 2 => "Slate", _ => "Obsidian" },
        FullResults = results.SelectedIndex == 0, IconFallback = icons.Checked,
        BarScale = (int)barScale.Value, BarOpacity = (int)barOpacity.Value,
        ItemOpacity = (int)itemOpacity.Value, Opacity = (int)opacity.Value, Seconds = (int)seconds.Value, Unit = unit.SelectedIndex, CurrencyIcons = pricesAs.SelectedIndex==1, League = league
    };

    static ComboBox Choose(string[] options)
    {
        var box = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, MaxDropDownItems=10 };
        box.Items.AddRange(options);
        return box;
    }

    bool filling;
    void Fill(Preferences p)
    {
        filling=true;
        key.SelectedIndex = Preferences.Keys.IndexOf(p.Key, StringComparison.Ordinal);
        currencyKey.SelectedIndex = Preferences.Keys.IndexOf(p.CurrencyKey, StringComparison.Ordinal);
        palette.SelectedIndex = p.Theme switch { "Ember"=>1, "Slate"=>2, _=>0 };
        unit.SelectedIndex = p.Unit;
        pricesAs.SelectedIndex=p.CurrencyIcons?1:0;
        results.SelectedIndex = p.FullResults ? 0 : 1;
        localItems.SelectedIndex = Array.IndexOf(Preferences.LocalKeys,p.LocalItemKey);
        localCurrency.SelectedIndex = Array.IndexOf(Preferences.LocalKeys,p.LocalCurrencyKey);
        local.SelectedIndex = p.LocalOcr ? 1 : 0;
        cloud.Checked = p.CloudOcr;
        browser.Checked = p.BrowserOcr;
        autoUpdate.Checked = p.AutoUpdate;
        withoutMods.Checked = p.StartWithoutMods;
        extra.Checked = p.ExtraOcrWindows;
        bar.Checked = p.FloatingBar; barLocation = p.BarLocation; itemPanel = p.ItemPanel;
        top.Checked = p.Pin; overlayTop.Checked = p.OverlayOnTop; hot.Checked = p.Shortcut; icons.Checked = p.IconFallback;
        itemOpacity.Value = p.ItemOpacity;
        barScale.Value = p.BarScale;
        barOpacity.Value = p.BarOpacity ?? p.Opacity;
        opacity.Value = p.Opacity; seconds.Value = p.Seconds;
        filling=false;
    }

    internal SettingsWindow(Preferences original, Func<Preferences,bool> save)
    {
        var launch=new CheckBox {Text="Start with Windows · wait for PoE (local / GeForce NOW)",Checked=GameLaunch.Enabled};
        league = original.League;
        Text = "OrbScope · Settings";
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(520,715);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        Load+=(_,_)=>LocalData.Remember(this,"SettingsWindow");
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        void At(Control c, int x, int y, int w, int h=30)
        {
            c.SetBounds(x,y,w,h);
            Controls.Add(c);
        }
        void Row(string title, Control c, int y)
        {
            At(new Label {Text=title, TextAlign=ContentAlignment.MiddleLeft, Tag="muted"},22,y,224);
            At(c,258,y,240);
        }
        At(hot,22,78,242);
        var setup = new Button {Text="Play mode"};
        var guide = new Button {Text="Guide", Tag=true};
        At(setup,266,76,111,33);
        At(guide,386,76,112,33);
        setup.Click += (_,_)=>{
            using var dialog = new PlaySetup();
            if(dialog.ShowDialog(this)==DialogResult.OK) { Fill(dialog.Configure(Value)); Commit(); }
        };
        guide.Click += (_,_)=>{
            using var dialog = new UserGuide(Value);
            dialog.ShowDialog(this);
        };
        void KeysRow(string title, ComboBox items, ComboBox currency, int y)
        {
            At(new Label {Text=title,TextAlign=ContentAlignment.MiddleLeft,Tag="muted"},22,y,125);
            At(new Label {Text="Items",TextAlign=ContentAlignment.MiddleLeft},147,y,46);
            At(items,194,y,104);
            At(new Label {Text="Currency",TextAlign=ContentAlignment.MiddleLeft},312,y,77);
            At(currency,390,y,108);
        }
        KeysRow("Local / Steam",localItems,localCurrency,115);
        KeysRow("GFN / Browser",key,currencyKey,153);
        Row("PoE2 local / Steam",local,193);
        Row("Results in game",results,241);
        At(new Label { Text="Item opacity (%)", TextAlign=ContentAlignment.MiddleLeft, Tag="muted" },22,280,145);
        At(itemOpacity,169,280,75);
        At(new Label { Text="Other opacity (%)", TextAlign=ContentAlignment.MiddleLeft, Tag="muted" },258,280,155);
        At(opacity,423,280,75);
        At(new Label { Text="Notification (s)", TextAlign=ContentAlignment.MiddleLeft, Tag="muted" },22,319,145);
        At(seconds,169,319,75);
        At(new Label { Text="Status bar size (%)", TextAlign=ContentAlignment.MiddleLeft, Tag="muted" },258,319,162);
        At(barScale,423,319,75);
        At(new Label {Text="Currency · F6",TextAlign=ContentAlignment.MiddleLeft,Tag="muted"},22,358,108);
        At(unit,132,358,132);
        At(pricesAs,270,358,155);
        var preview=new Panel();
        At(preview,429,358,69);
        preview.Paint += (_,e)=>{
            if(unit.SelectedIndex<0) return;
            var sample="12 "+Icons.Market.Label(Icons.Market.Units[unit.SelectedIndex]);
            if(!CurrencyArt.Draw(e.Graphics,sample,Font,Skin.Gold,preview.ClientRectangle,true,true,pricesAs.SelectedIndex==1))
                TextRenderer.DrawText(e.Graphics,sample,Font,preview.ClientRectangle,Skin.Gold,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        };
        unit.SelectedIndexChanged+=(_,_)=>preview.Invalidate();
        pricesAs.SelectedIndexChanged+=(_,_)=>preview.Invalidate();
        At(new Label {Text="Theme",TextAlign=ContentAlignment.MiddleLeft,Tag="muted"},22,407,58);
        At(palette,82,407,162);
        At(new Label {Text="Bar opacity (%)",TextAlign=ContentAlignment.MiddleLeft,Tag="muted"},258,407,162);
        At(barOpacity,423,407,75);
        At(top,22,445,239);
        At(bar,266,445,232);
        At(icons,22,478,242);
        At(autoUpdate,266,478,232);
        At(cloud,22,511,239);
        At(browser,266,511,232);
        At(extra,22,544,476);
        At(withoutMods,22,577,255); At(overlayTop,280,577,220);
        At(launch,22,609,476);
        At(error,22,637,476,26);
        var reset = new Button {Text="Restore defaults"};
        var apply = new Button {Text="Save"};
        var finish = new Button {Text="Save and close", Tag=true};
        At(reset,22,668,154,38); At(apply,222,668,108,38); At(finish,342,668,156,38);
        AcceptButton = apply;
        hot.CheckedChanged += (_,_) => localItems.Enabled = localCurrency.Enabled = local.Enabled = cloud.Enabled = browser.Enabled = extra.Enabled = key.Enabled = currencyKey.Enabled = hot.Checked;
        reset.Click += (_,_)=>{ Fill(new()); filling=true; launch.Checked=false; filling=false; if(Commit()) Skin.Apply(this); };
        bool Commit()
        {
            if ((localItems.SelectedIndex > 0 && localItems.SelectedIndex == localCurrency.SelectedIndex) || key.SelectedIndex == currencyKey.SelectedIndex)
            {
                error.Text = "Choose different shortcuts for Items and Currency.";
                return false;
            }
            if (!save(Value)) { error.Text = "Cannot save settings. Check the local folder permissions."; return false; }
            if(!GameLaunch.Configure(launch.Checked))
            {
                filling=true; launch.Checked=GameLaunch.Enabled; filling=false;
                error.Text="Windows could not change startup settings.";
                return false;
            }
            error.Text=launch.Checked?"Saved · waits in the system tray after sign-in or closing":"Saved";
            return true;
        }
        apply.Click += (_,_) => Commit();
        finish.Click += (_,_) => { if(Commit()) DialogResult=DialogResult.OK; };
        Fill(original);
        error.Text="Changes are saved automatically.";
        void Changed(object? sender,EventArgs args)
        {
            if(filling) return;
            if(Commit() && sender==palette) Skin.Apply(this);
        }
        foreach(var c in Controls.OfType<ComboBox>()) c.SelectedIndexChanged+=Changed;
        foreach(var c in Controls.OfType<CheckBox>()) c.CheckedChanged+=Changed;
        foreach(var c in Controls.OfType<NumericUpDown>()) c.ValueChanged+=Changed;
        Skin.Apply(this);
        Paint += (_,e) =>
        {
            int y(int n) => n*DeviceDpi/96;
            Skin.Banner(e.Graphics,new Rectangle(0,0,ClientSize.Width,y(62)),"Settings");
            Skin.Rule(e.Graphics,y(22),y(231),ClientSize.Width-y(44));
            Skin.Rule(e.Graphics,y(22),y(397),ClientSize.Width-y(44));
        };
    }
}
