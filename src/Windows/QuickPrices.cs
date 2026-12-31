using Gfn.Icons;
using SkiaSharp;

namespace Gfn;
sealed class QuickPrices : IDisposable
{
    readonly Source source = new();
    readonly SemaphoreSlim gate = new(1, 1);
    readonly Dictionary<string,Catalog> catalogs=new(StringComparer.Ordinal);
    internal Task<string[]> Leagues(CancellationToken token) => source.GetLeagues(token);

    internal static bool Reusable(Catalog data,string league,bool icons,DateTimeOffset now)
    {
        if(data.League!=league || (icons && data.Icons.Length==0)) return false;
        var partial=data.Failed.Length>0 || (icons && data.Missing>0);
        return now-data.Updated < (partial ? TimeSpan.FromSeconds(30) : TimeSpan.FromMinutes(10));
    }

    async Task<Catalog> Fetch(string league, bool icons, CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            if (catalogs.TryGetValue(league,out var data) && Reusable(data,league,icons,DateTimeOffset.UtcNow)) return data;
            var fresh = await source.Fetch(league, new Progress<string>(), token, icons);
            token.ThrowIfCancellationRequested();
            foreach(var key in catalogs.Where(p=>!Reusable(p.Value,p.Key,false,DateTimeOffset.UtcNow)).Select(p=>p.Key).ToList())
                catalogs.Remove(key);
            if(catalogs.Count>=3 && !catalogs.ContainsKey(league))
                catalogs.Remove(catalogs.MinBy(p=>p.Value.Updated).Key);
            return catalogs[league] = fresh;
        }
        finally { gate.Release(); }
    }

    internal string Unit { get; set; } = "exalted";
    string Format(Catalog data, Quote[] entries, string origin,string? unit=null)
    {
        var price = Market.Display(entries, unit??Unit);
        return $"{origin} · {string.Join(" / ", entries.Select(x => x.Name).Take(3))}\n{price} per unit · {data.League}" +
            (data.Failed.Length == 0 ? "" : " · partial catalogue");
    }
    internal async Task<Dictionary<string,(string Summary,string[][] Rows)>> Batch(CurrencyStack[] stacks, string league, CancellationToken token)
    {
        var data = await Fetch(league, false, token);
        return Market.Units.ToDictionary(unit=>unit,unit=>Calculate(data,stacks,unit));
    }

    internal static (string Summary, string[][] Rows) Calculate(Catalog data, CurrencyStack[] stacks, string unit)
    {
        decimal total = 0;
        int priced = 0;
        var rows = new List<string[]>();
        foreach (var stack in stacks)
        {
            var matches = data.Lookup(stack.Name);
            string value = "—";
            if (stack.Count is > 0 && matches.Length == 1 && matches[0].Prices.TryGetValue(unit, out var price))
            {
                var amount = price * stack.Count.Value;
                total += amount;
                priced++;
                value = amount.ToString("0.########");
            }
            rows.Add([stack.Name, stack.Count?.ToString() ?? "?", Market.Display(matches, unit), value]);
        }
        var label = priced == stacks.Length ? "Total" : $"Subtotal ({priced}/{stacks.Length})";
        var sum = priced == 0 ? "Unavailable" : $"{total:0.########} {Market.Label(unit)}";
        return ($"{label}: {sum} · poe.ninja · {data.League}", rows.ToArray());
    }

    Catalog? coins, fragments;
    internal async Task<Dictionary<string,string>> Native(Item item,string league,CancellationToken token)
    {
        // Most native copies need a single market, without downloading the icon grid.
        try
        {
            var feed=item.IsFragmentOrKey ? fragments : coins;
            if(feed==null || !Reusable(feed,league,false,DateTimeOffset.UtcNow))
            {
                feed=await source.CurrencyOnly(league,token,item.IsFragmentOrKey);
                token.ThrowIfCancellationRequested();
                if(item.IsFragmentOrKey) fragments=feed; else coins=feed;
            }
            var fast=StackPrices(feed,item);
            if (fast.Count==Market.Units.Length) return fast;
            if (fast.Count>0)
            {
                try
                {
                    foreach(var pair in StackPrices(await Fetch(league,false,token),item))
                        fast.TryAdd(pair.Key,pair.Value);
                }
                catch(Exception) when(!token.IsCancellationRequested) { /* retain available quotes */ }
                return fast;
            }
        }
        catch (Exception) when (!token.IsCancellationRequested) { }
        return StackPrices(await Fetch(league,false,token),item);
    }

    internal static Dictionary<string,string> StackPrices(Catalog data,Item item)
    {
        var values=new Dictionary<string,string>();
        var matches=data.Lookup(item.Name);
        var count=item.StackCount;
        foreach (var unit in Market.Units)
        {
            var prices=matches.Where(q=>q.Prices.TryGetValue(unit,out var p) && p>0)
                .DistinctBy(q=>q.Prices[unit]).ToArray();
            if (prices.Length==0) continue;
            var line=Market.Display(prices,unit)+" per unit";
            if (count is >0)
            {
                var totals=prices.Select(q=>q with { Prices=new() { [unit]=q.Prices[unit]*count.Value } });
                line+=$"   ·   ×{count} = {Market.Display(totals,unit)}";
            }
            values[unit]=$"{item.Name} · poe.ninja\n{line}\n{data.League}";
        }
        return values;
    }

    internal async Task<Dictionary<string,string>> Exact(string name, string league, CancellationToken token)
    {
        var data = await Fetch(league, false, token);
        var matches = data.Lookup(name);
        return Market.Units.Where(u=>matches.Length>0 && Market.Display(matches,u)!="—")
            .ToDictionary(u=>u,u=>Format(data,matches,"poe.ninja",u));
    }

    internal async Task<Hit[]> Listings(AskingPrice[] listings, string league, Size size, CancellationToken token)
    {
        var data = await Fetch(league,false,token);
        return listings.Select(l=>l.ConvertPrice(data.Entries,size.Width,size.Height)).OfType<Hit>().ToArray();
    }

    internal async Task<Hit[]> Inventory(SKBitmap frame, string league, CancellationToken token)
    {
        var data = await Fetch(league, true, token);
        return await Task.Run(() => Scanner.Scan(frame, data.Icons, token).Hits, token);
    }

    internal async Task<string?> IconPrice(SKBitmap frame, Rectangle bounds, Point cursor, string league, CancellationToken token)
    {
        var icons = await Fetch(league, true, token);
        var scan = await Task.Run(() => Scanner.Scan(frame, icons.Icons, token), token);
        var hits = scan.Hits.Where(h => new Rectangle(h.X + bounds.X, h.Y + bounds.Y, h.Size, h.Size).Contains(cursor))
            .SelectMany(h => h.Quotes).DistinctBy(x => x.Name).ToArray();
        if (hits.Length == 1 && Market.Display(hits, Unit) != "—")
            return Format(icons, hits, "GFN · icon only");
        return null;
    }

    public void Dispose() => source.Dispose();
}

sealed class PriceToast : Form
{
    internal IntPtr GameWindow { get; init; }
    OverlayInput? outside;
    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        outside?.Dispose();
        outside=Visible ? OverlayInput.Outside(this,p=>Bounds.Contains(p),Close,GameWindow) : null;
    }
    readonly System.Windows.Forms.Timer expiry = new() { Interval = 5500 };
    string message;
    internal void UpdatePrice(string value)
    {
        message=value;
        expiry.Stop();
        expiry.Start();
        Invalidate();
    }
    internal PriceToast(string text, Point cursor, Preferences prefs, Rectangle barBounds)
    {
        message=text;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = prefs.OverlayOnTop;
        StartPosition = FormStartPosition.Manual;
        expiry.Interval = prefs.Seconds*1000;
        Opacity = prefs.Opacity/100d;
        BackColor = Skin.Ink;
        ForeColor = Skin.Gold;
        Font = new Font("Segoe UI", 11);
        DoubleBuffered = true;
        Paint += (_,e) =>
        {
            using var outline = new Pen(Skin.Edge);
            using var bar = new SolidBrush(Skin.Accent);
            e.Graphics.DrawRectangle(outline,0,0,Width-1,Height-1);
            e.Graphics.FillRectangle(bar,0,0,4,Height);
            if (CurrencyArt.Draw(e.Graphics,message,Font,Skin.Gold,new Rectangle(16,6,Width-28,Height-12))) return;
            TextRenderer.DrawText(e.Graphics,message,Font,new Rectangle(16,6,Width-28,Height-12),Skin.Gold,
                TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        };
        var area = Screen.FromPoint(cursor).WorkingArea;
        int width=Math.Min(470*DeviceDpi/96, area.Width-24);
        var height=TextRenderer.MeasureText(text,Font,new Size(width-28,0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
        Size = new Size(width,Math.Clamp(height+28,78,Math.Max(110,area.Height/3)));
        var left = cursor.X > area.Left + area.Width / 2 ? area.Left + 12 : area.Right - Width - 12;
        Bounds = BarPosition.Avoid(new Rectangle(left,area.Top+35,Width,Height),area,barBounds);
        expiry.Tick += (_, _) => Close();
        expiry.Start();
    }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x80000; return p; }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { outside?.Dispose(); expiry.Dispose(); }
        base.Dispose(disposing);
    }
}
