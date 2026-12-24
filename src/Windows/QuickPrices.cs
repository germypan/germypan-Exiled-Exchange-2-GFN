using Gfn.Icons;
using Windows.Globalization;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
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
        return $"{origin} · {string.Join(" / ", entries.Select(x => x.Name).Take(3))}\n{price} per unità · {data.League}" +
            (data.Failed.Length == 0 ? "" : " · catalogo parziale");
    }
    internal async Task<string?> Exact(string name, string league, CancellationToken token)
    {
        var data = await Fetch(league, false, token);
        var matches = data.Lookup(name);
        return matches.Length == 0 || Market.Display(matches, "exalted") == "—" ? null : Format(data, matches, "poe.ninja");
    }

    internal async Task<string> ScreenPrice(Point cursor, string league, CancellationToken token)
    {
        var bounds = Screen.FromPoint(cursor).Bounds;
        var crop = Rectangle.Intersect(bounds, new Rectangle(cursor.X - 620, cursor.Y - 440, 1240, 880));
        using var frame = await Task.Run(() => IconWindow.Screenshot(bounds), token);
        token.ThrowIfCancellationRequested();
        string[] lines = [];
        var engine = OcrEngine.TryCreateFromLanguage(new Language("en-US"));
        if (engine != null)
        {
            using var region = new SKBitmap(crop.Width, crop.Height);
            using (var canvas = new SKCanvas(region)) canvas.DrawBitmap(frame, bounds.X - crop.X, bounds.Y - crop.Y);
            using var pixels = region.Copy(SKColorType.Bgra8888) ?? throw new InvalidDataException();
            using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(pixels.Bytes.AsBuffer(), BitmapPixelFormat.Bgra8,
                pixels.Width, pixels.Height, BitmapAlphaMode.Ignore);
            var result = await engine.RecognizeAsync(bitmap);
            token.ThrowIfCancellationRequested();
            lines = result.Lines.Select(x => x.Text).ToArray();
        }
        var data = await Fetch(league, false, token);
        var name = AutoLookup.MatchTooltip(lines, data.Entries.Select(q => q.Name));
        if (name != null && Market.Display(data.Lookup(name), "exalted") != "—")
            return Format(data, data.Lookup(name), "GFN · nome OCR");
        var icons = await Fetch(league, true, token);
        var scan = await Task.Run(() => Scanner.Scan(frame, icons.Icons, token), token);
        var hits = scan.Hits.Where(h => new Rectangle(h.X + bounds.X, h.Y + bounds.Y, h.Size, h.Size).Contains(cursor))
            .SelectMany(h => h.Quotes).DistinctBy(x => x.Name).ToArray();
        if (hits.Length > 0 && Market.Display(hits, "exalted") != "—")
            return Format(icons, hits, "GFN · stima da icona");
        return "Nessun prezzo affidabile. Per gli affissi usa Sessione Steam e incolla il testo.";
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
