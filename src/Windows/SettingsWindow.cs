namespace Gfn;

sealed class SettingsWindow : Form
{
    readonly ComboBox key = Choose(Preferences.Keys.Select(c=>"Ctrl+Alt+"+c).ToArray());
    readonly ComboBox palette = Choose(["Obsidian · Gold", "Ember · Copper", "Slate · Silver"]);
    readonly ComboBox unit = Choose(["Divine Orb","Exalted Orb","Chaos Orb"]);
    readonly ComboBox results = Choose(["Filters and listings","Price notification only"]);
    readonly CheckBox browser = new() { Text = "Allow OCR in browsers (no clipboard)" };
    readonly CheckBox extra = new() { Text = "Allow OCR shortcut in other windows (no clipboard)" };
    readonly CheckBox hot = new() { Text = "Enable in-game shortcut" };
    readonly CheckBox bar = new() { Text = "Show floating status bar" };
    readonly CheckBox top = new() { Text = "Keep main window on top" };
    readonly CheckBox icons = new() { Text = "Try icon matching if OCR fails" };
    readonly NumericUpDown opacity = new() { Minimum=65, Maximum=100, Increment=5 };
    readonly NumericUpDown seconds = new() { Minimum=2, Maximum=20 };
    readonly Label error = new() { Tag="accent", TextAlign=ContentAlignment.MiddleLeft };
    readonly string league;
    BarPosition? barLocation;
    internal Preferences Value => new()
    {
        Key = Preferences.Keys[key.SelectedIndex].ToString(), Shortcut = hot.Checked, Pin = top.Checked,
        BrowserOcr = browser.Checked, ExtraOcrWindows = extra.Checked, FloatingBar = bar.Checked, BarLocation = barLocation,
        Theme = palette.SelectedIndex switch { 1 => "Ember", 2 => "Slate", _ => "Obsidian" },
        FullResults = results.SelectedIndex == 0, IconFallback = icons.Checked,
        Opacity = (int)opacity.Value, Seconds = (int)seconds.Value, Unit = unit.SelectedIndex, League = league
    };

    static ComboBox Choose(string[] options)
    {
        var box = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, MaxDropDownItems=10 };
        box.Items.AddRange(options);
        return box;
    }

    void Fill(Preferences p)
    {
        key.SelectedIndex = Preferences.Keys.IndexOf(p.Key, StringComparison.Ordinal);
        palette.SelectedIndex = p.Theme switch { "Ember"=>1, "Slate"=>2, _=>0 };
        unit.SelectedIndex = p.Unit;
        results.SelectedIndex = p.FullResults ? 0 : 1;
        browser.Checked = p.BrowserOcr;
        extra.Checked = p.ExtraOcrWindows;
        bar.Checked = p.FloatingBar; barLocation = p.BarLocation;
        top.Checked = p.Pin; hot.Checked = p.Shortcut; icons.Checked = p.IconFallback;
        opacity.Value = p.Opacity; seconds.Value = p.Seconds;
    }

    internal SettingsWindow(Preferences original, Func<Preferences,bool> save)
    {
        league = original.League;
        Text = "OrbScope · Settings";
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(520,644);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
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
        At(hot,22,78,476);
        Row("Shortcut",key,115);
        At(icons,22,155,476);
        Row("Results in game",results,203);
        Row("Overlay opacity (%)",opacity,242);
        Row("Notification duration (s)",seconds,281);
        Row("Price estimates",unit,320);
        Row("Theme",palette,369);
        At(top,22,407,476);
        At(bar,22,440,476);
        At(browser,22,473,476);
        At(extra,22,506,476);
        At(error,22,543,476,34);
        var reset = new Button {Text="Restore defaults"};
        var cancel = new Button {Text="Cancel", DialogResult=DialogResult.Cancel};
        var apply = new Button {Text="Save", Tag=true};
        At(reset,22,587,174,38); At(cancel,252,587,112,38); At(apply,376,587,122,38);
        AcceptButton = apply; CancelButton = cancel;
        hot.CheckedChanged += (_,_) => browser.Enabled = extra.Enabled = key.Enabled = hot.Checked;
        reset.Click += (_,_)=>Fill(new());
        apply.Click += (_,_) =>
        {
            if (save(Value)) DialogResult = DialogResult.OK;
            else error.Text = "Cannot save settings. Check the local folder permissions.";
        };
        Fill(original);
        Skin.Apply(this);
        Paint += (_,e) =>
        {
            int y(int n) => n*DeviceDpi/96;
            Skin.Banner(e.Graphics,new Rectangle(0,0,ClientSize.Width,y(62)),"Settings");
            Skin.Rule(e.Graphics,y(22),y(193),ClientSize.Width-y(44));
            Skin.Rule(e.Graphics,y(22),y(359),ClientSize.Width-y(44));
        };
    }
}
