using System.Diagnostics;

namespace Gfn;

sealed class TradeWindow : Form
{
    readonly CheckedListBox filters = new() { Dock = DockStyle.Fill, CheckOnClick = true, HorizontalScrollbar = true };
    readonly ListView offers = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
    readonly Label summary = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    readonly Button apply = new() { Text = "Apply filters", AutoSize = true };
    readonly Button site = new() { Text = "Open trade", AutoSize = true };
    readonly Button reset = new() { Text = "Reset", AutoSize = true };
    string? link;
    bool updating;

    internal TradeWindow(string label, Query query, Action<int[]?> search)
    {
        Text = "OrbScope · " + label;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(840, 550);
        MinimumSize = new Size(570, 405);
        BackColor = Color.FromArgb(22,32,39);
        ForeColor = Color.White;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1, Padding = new Padding(12) };
        layout.RowStyles.Add(new(SizeType.Absolute, 55));
        layout.RowStyles.Add(new(SizeType.Percent, 46));
        layout.RowStyles.Add(new(SizeType.Absolute, 48));
        layout.RowStyles.Add(new(SizeType.Percent, 54));
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        buttons.Controls.AddRange([apply, reset, site]);
        foreach (Button button in buttons.Controls)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = Color.FromArgb(42,63,73);
        }
        foreach (var list in new Control[] { filters, offers })
        {
            list.BackColor = Color.FromArgb(31,44,52);
            list.ForeColor = Color.White;
        }
        offers.Columns.Add("Price", 100);
        offers.Columns.Add("Currency", 155);
        offers.Columns.Add("Item", 315);
        offers.Columns.Add("Seller", 205);
        layout.Controls.Add(summary,0,0);
        layout.Controls.Add(filters,0,1);
        layout.Controls.Add(buttons,0,2);
        layout.Controls.Add(offers,0,3);
        Controls.Add(layout);
        if (query.Mods.Length == 0) layout.RowStyles[1].Height = 0;
        foreach (var m in query.Mods)
        {
            var bounds = (string.IsNullOrEmpty(m.Min) ? "" : "    ≥ " + m.Min) +
                         (string.IsNullOrEmpty(m.Max) ? "" : "    ≤ " + m.Max);
            filters.Items.Add(m.Name.Trim() + bounds, m.Enabled);
        }
        apply.Enabled = reset.Enabled = filters.Items.Count != 0;
        KeyPreview = true;
        KeyDown += (_,e)=> { if (e.KeyCode == Keys.Escape) Hide(); };
        apply.Click += (_,_) => search(filters.CheckedIndices.Cast<int>().ToArray());
        reset.Click += (_,_) => search(null);
        site.Click += (_,_) =>
        {
            if (link == null) return;
            try { Process.Start(new ProcessStartInfo(link) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { summary.Text = "Could not open the browser."; }
        };
        filters.ItemCheck += (_,_) => { if (!updating) summary.Text = "Filters changed. Click Apply filters to refresh."; };
    }

    internal void ShowOverlay(Point cursor)
    {
        var area = Screen.FromPoint(cursor).WorkingArea;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        ShowInTaskbar = false;
        int left = cursor.X < area.Left + area.Width / 2 ? area.Right - Width - 12 : area.Left + 12;
        Location = new Point(Math.Max(area.Left,left),area.Top + 20);
        Show();
    }

    protected override bool ShowWithoutActivation => true;
    internal void UpdateResults(Query query, Listings? results, string message)
    {
        updating = true;
        foreach (var m in query.Mods) filters.SetItemChecked(m.Index,m.Enabled);
        updating = false;
        summary.Text = message;
        link = results?.Link;
        site.Enabled = link != null;
        offers.Items.Clear();
        if (results == null) return;
        foreach (var offer in results.Offers)
            offers.Items.Add(new ListViewItem(new[]{offer.Amount.ToString("0.########"),offer.Currency,offer.Name,offer.Seller}));
    }
}
