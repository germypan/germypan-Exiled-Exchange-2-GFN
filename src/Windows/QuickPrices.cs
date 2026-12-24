using Gfn.Icons;
using SkiaSharp;

namespace Gfn;
sealed class QuickPrices : IDisposable
{
    readonly Source source = new();
    readonly SemaphoreSlim gate = new(1, 1);
    Catalog? catalog;
    internal Task<string[]> Leagues(CancellationToken token) => source.GetLeagues(token);

    async Task<Catalog> Fetch(string league, bool icons, CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            if (catalog is { } data && data.League == league && DateTimeOffset.Now - data.Updated < TimeSpan.FromMinutes(10)
                && (!icons || data.Icons.Length > 0)) return data;
            var fresh = await source.Fetch(league, new Progress<string>(), token, icons);
            token.ThrowIfCancellationRequested();
            return catalog = fresh;
        }
        finally { gate.Release(); }
    }

    static string Format(Catalog data, Quote[] entries, string origin)
    {
        var price = Market.Display(entries, "exalted");
        return $"{origin} · {string.Join(" / ", entries.Select(x => x.Name).Take(3))}\n{price} per unit · {data.League}" +
            (data.Failed.Length == 0 ? "" : " · partial catalogue");
    }
    internal async Task<string?> Exact(string name, string league, CancellationToken token)
    {
        var data = await Fetch(league, false, token);
        var matches = data.Lookup(name);
        return matches.Length == 0 || Market.Display(matches, "exalted") == "—" ? null : Format(data, matches, "poe.ninja");
    }

    internal async Task<string?> IconPrice(SKBitmap frame, Rectangle bounds, Point cursor, string league, CancellationToken token)
    {
        var icons = await Fetch(league, true, token);
        var scan = await Task.Run(() => Scanner.Scan(frame, icons.Icons, token), token);
        var hits = scan.Hits.Where(h => new Rectangle(h.X + bounds.X, h.Y + bounds.Y, h.Size, h.Size).Contains(cursor))
            .SelectMany(h => h.Quotes).DistinctBy(x => x.Name).ToArray();
        if (hits.Length == 1 && Market.Display(hits, "exalted") != "—")
            return Format(icons, hits, "GFN · icon only");
        return null;
    }

    public void Dispose() => source.Dispose();
}

sealed class PriceToast : Form
{
    readonly System.Windows.Forms.Timer expiry = new() { Interval = 5500 };
    internal PriceToast(string text, Point cursor)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(22, 32, 39);
        ForeColor = Color.FromArgb(255, 216, 155);
        Font = new Font("Segoe UI", 11);
        Controls.Add(new Label { Text = text, Dock = DockStyle.Fill, Padding = new Padding(12), TextAlign = ContentAlignment.MiddleLeft });
        var area = Screen.FromPoint(cursor).WorkingArea;
        Size = new Size(Math.Min(470, area.Width), 96);
        Location = new Point(cursor.X > area.Left + area.Width / 2 ? area.Left + 12 : area.Right - Width - 12, area.Top + 35);
        expiry.Tick += (_, _) => Close();
        expiry.Start();
    }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x20 | 0x80 | 0x80000; return p; }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) expiry.Dispose();
        base.Dispose(disposing);
    }
}
