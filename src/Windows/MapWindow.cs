namespace Gfn;
sealed class MapWindow : Form
{
    readonly TextBox terms = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, MaxLength = 3000 };
    readonly TextBox output = new() { ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, WordWrap = true };
    readonly Label summary = new();
    readonly Item item;
    public MapWindow(Item item)
    {
        this.item = item;
        Text = "OrbScope · Waystone · controllo del testo";
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(650, 485);
        StartPosition = FormStartPosition.CenterParent;
        Load+=(_,_)=>LocalData.Remember(this,"MapWindow");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        void Place(Control c, int y, int h)
        {
            c.SetBounds(18, y, 614, h);
            Controls.Add(c);
        }
        Place(summary, 14, 54);
        Place(new Label { Text = "Parti di testo da segnalare, una per riga (massimo 30)." }, 72, 32);
        Place(terms, 110, 81);
        Place(new Label { Text = "Righe trovate e testo originale. Nessuna valutazione automatica della difficoltà." }, 204, 49);
        Place(output, 256, 212);
        summary.Tag = "gold";
        Skin.Apply(this);
        terms.TextChanged += (_, _) => Check();
        Check();
    }

    void Check()
    {
        var result = Waystone.Read(item, terms.Lines)!;
        summary.Text = $"{item.Label} · livello {result.Tier?.ToString() ?? "?"} · {result.Matches.Length} righe segnalate";
        output.Text = string.Join("\r\n", result.Matches.Select(x => "! " + x)
            .Concat(["", "Testo della mappa:"]).Concat(result.Lines));
    }
}
