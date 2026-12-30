namespace Gfn;

sealed class PlaySetup : Form
{
    bool cloud;
    internal Preferences Configure(Preferences current) => current with
    {
        Shortcut=true, LocalOcr=false, CloudOcr=cloud, BrowserOcr=true
    };

    internal PlaySetup()
    {
        Text="OrbScope · Play mode";
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;
        Font=new Font("Segoe UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(520,312);
        var header=new Panel {Dock=DockStyle.Top,Height=64};
        header.Paint+=(_,e)=>Skin.Banner(e.Graphics,header.ClientRectangle,"Where do you play?");
        Controls.Add(header);
        void Choice(int y,string title,string hint,bool stream)
        {
            var button=new Button {Text=title,Tag=true};
            button.SetBounds(22,y,476,40);
            button.Click+=(_,_)=>{cloud=stream;DialogResult=DialogResult.OK;};
            var label=new Label {Text=hint,Tag="muted"};
            label.SetBounds(24,y+46,474,42);
            Controls.AddRange([button,label]);
        }
        Choice(80,"Native app / Steam","Use Ctrl+C automatically on the item under your pointer. GeForce NOW shortcuts are off.",false);
        Choice(173,"GeForce NOW","Read the primary screen using OCR and icon matching. No clipboard access in the stream.",true);
        var note=new Label {Text="Browser OCR is enabled in both modes. Edit this in Settings."};
        note.SetBounds(24,269,478,30);
        Controls.Add(note);
        Skin.Apply(this);
    }
}

sealed class UserGuide : Form
{
    internal UserGuide(Preferences p)
    {
        Text="OrbScope · Guide";
        StartPosition=FormStartPosition.CenterParent;
        Font=new Font("Segoe UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(618,552);
        MinimumSize=new Size(530,390);
        var header=new Panel {Dock=DockStyle.Top,Height=64};
        header.Paint+=(_,e)=>Skin.Banner(e.Graphics,header.ClientRectangle,"OrbScope guide");
        var footer=new Panel {Dock=DockStyle.Bottom,Height=54};
        var close=new Button {Text="Close",Tag=true,DialogResult=DialogResult.OK};
        footer.Controls.Add(close);
        close.SetBounds(0,8,105,36);
        footer.Resize+=(_,_)=>close.Left=footer.Width-close.Width-20;
        CancelButton=close;
        var body=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,
            Padding=new Padding(18,6,16,12),AutoScroll=true};
        TradeWindow.ThemeScroll(body);
        void Section(string title,string text)
        {
            body.Controls.Add(new Label {Text=title,Tag="gold",AutoSize=true,Margin=new Padding(4,12,4,4),
                Font=new Font(Font,FontStyle.Bold)});
            body.Controls.Add(new Label {Text=text,AutoSize=true,Margin=new Padding(4,0,4,4)});
        }
        Section("Before you start","Select the same league as your character and enable in-game shortcuts. Keep PoE2 in English. Save changes in Settings before testing them.");
        Section("Local / Steam   ·   "+Preferences.LocalLabel(p.LocalItemKey,false)+" items   ·   "+Preferences.LocalLabel(p.LocalCurrencyKey,true)+" currency","Hover over the item and tap the shortcut. Native mode releases the shortcut before copying the item. If the character moves, choose F2 and F3 under Local / Steam. The next two shortcuts apply to GeForce NOW and browsers.");
        Section(p.Hotkey+"   ·   Items","Hover over equipment, a gem, a card or a Waystone. Keep its tooltip visible while OrbScope reads it. EE2 selects the starting modifiers. Press Apply filters to search, including for unique items and items without modifiers. Changing presets and Reset only update the preview. During a Trade pause, retry after the displayed local time. Prices are listed offers. The Source column separates Augment, Variant and Corrupted modifiers. EE2 lets you switch presets and listing types. All visible mods selects every visible modifier. Changing preset, selection or range resets individual edits.");
        Load+=(_,_)=>LocalData.Remember(this,"guide");
        Section("OCR review","Keep the pointer still for a second capture if some lines are unclear. OCR shows flagged lines. The title reports processing time. No flagged lines does not guarantee a correct scan. Hold Inspect to expose tier and roll ranges.");
        Section("Currency chart","Open Chart from the main window or a currency estimate. Choose a category, asset and reference orb. F6 changes the reference inside the chart only. Hover over the seven intervals to inspect estimated prices per unit. Missing observations leave gaps. Refresh can reuse data for one minute.");
        Section("Advisor and history","Apply filters first. Advisor uses the largest comparable currency group. Each seller contributes one lowest ask. With at least five sellers, prices below a third or above three times the median are excluded. At least four must remain. Quick uses the lower quartile. Recommended is the highest retained ask at or below the median. Prices reflect loaded listings, not completed sales. Prices are local snapshots of matching searches, at least five minutes apart. Vendor uses the same currency. Check the auto-detected Ritual cost when present. Enter Tribute or Artifact cost to compare rewards per 1,000 units. Compare only the same resource.");
        Section("Similar listings and comparisons","Only zero results can trigger up to two broader searches within the Trade quota. Check the revised filters before pricing. In Advisor choose an active modifier and Compare without mod to request a broader sample. The median difference is an association, not a guaranteed sale premium.");
        Section("Reading rolls","Gold stars mark the numeric maximum. Higher is not always better. Inspect T1 affixes before crafting. Expedition warnings flag some dangerous effects, not every build-specific risk.");
        Section("Catalog updates","OrbScope checks the project catalog on GitHub daily. Use Updates to refresh it manually. Reopen Catalog to see new entries. Parser rules and icons ship with app updates.");
        Section("Filters and listings","Check Use to include a modifier. Enter Min and Max, or drag the bar when only one limit is set. Choose Apply filters. Reset restores the original values. Open trade opens the current search. Shift + click copies the link. Listed shows the age of each listing.");
        Section(p.CurrencyHotkey+"   ·   Currency, fragments and keys","In screen mode, open your stash on the primary monitor. Move the pointer off the icons and keep the grid still. The first scan downloads icons. Icons identify the currency. OCR reads stack quantities. Badges show stack prices. /u means unit price only and is excluded from the subtotal. A ? marks several possible matches. A dash means no price is available.");
        Section("Similar keys and fragments","If an icon is missing or several keys share a price range, hover over the item until its English name is visible. Close the previous overlay and press "+p.CurrencyHotkey+" again to check that name.");
        Section("F6   ·   Change currency instantly","With shortcuts enabled, press F6 any time OrbScope is running, even before a scan. The bar shows the saved currency. F6 cycles Exalted → Chaos → Divine and updates visible prices without a new scan. Press "+p.CurrencyHotkey+" again to hide the badges. They expire after 30 seconds. Rescan after moving or scrolling.");
        Section("Single items and stacks","In native mode, hover over one stack and press "+Preferences.LocalLabel(p.LocalCurrencyKey,true)+". F6 changes the unit while the stack price is visible. To scan the whole grid, move the pointer off the items and use the same shortcut. Keep the grid still while OrbScope reads it. The browser converts Asking Price separately from fees.");
        Section("Play mode and troubleshooting","Native uses a single automatic copy in the local client. GeForce NOW and browsers use the primary screen without the clipboard. Use borderless mode, enlarge small tooltips and check the floating bar for busy shortcuts. Right-click the bar for a delayed OCR scan.");
        void Fit()
        {
            int width=Math.Max(180,body.ClientSize.Width-body.Padding.Horizontal-16);
            foreach(Control c in body.Controls) c.MaximumSize=new Size(width,0);
        }
        body.ClientSizeChanged+=(_,_)=>Fit();
        Controls.AddRange([body,footer,header]);
        Skin.Apply(this);
        Fit();
    }
}
