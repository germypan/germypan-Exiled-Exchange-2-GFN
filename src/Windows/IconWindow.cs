using Gfn.Icons;
using SkiaSharp;
using System.Runtime.InteropServices;
using System.Drawing.Imaging;

namespace Gfn;
sealed class IconWindow : Form
{
    readonly Source source = new();
    readonly CancellationTokenSource life = new();
    readonly ComboBox league = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly ComboBox unit = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly Button load = new() { Text = "Carica prezzi" };
    readonly CheckBox images = new() { Text = "Scarica anche le icone", Checked = true };
    readonly TextBox name = new() { PlaceholderText = "Nome esatto in inglese", MaxLength = 120 };
    readonly Label price = new();
    readonly Button ocr = new() { Text = "Leggi testo (OCR)" };
    readonly Button scan = new() { Text = "Scansiona tra 3 s" };
    readonly Button file = new() { Text = "Apri immagine" };
    readonly CheckBox hot = new() { Text = "F7: scansione / chiudi    F6: cambia valuta" };
    readonly Label state = new();
    readonly Label market = new();
    readonly ListView list = new() { View = View.Details, FullRowSelect = true, GridLines = true, MultiSelect = false };
    Catalog? catalog;
    Hit[] hits = [];
    PriceLayer? layer;
    bool busy;
    bool registered;
    internal bool OwnsUnitKey => registered;
    internal Func<bool>? CycleInventoryUnit;
    internal Action? PriceUnitChanged;
    internal string? OverlayUnit => layer is {Visible:true,IsDisposed:false} ? Unit : null;

    readonly string preferredLeague;
    readonly Func<Rectangle,CancellationToken,Task<SKBitmap>> captureScreen;
    internal IconWindow(int defaultUnit=1, string preferredLeague="", Func<Rectangle,CancellationToken,Task<SKBitmap>>? captureScreen=null)
    {
        this.preferredLeague=preferredLeague;
        this.captureScreen = captureScreen ?? ((r,t)=>Task.Run(()=>Screenshot(r),t));
        Text = "OrbScope · Icone e prezzi — poe.ninja";
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(650, 557);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Load+=(_,_)=>LocalData.Remember(this,"IconWindow");
        void Place(Control c, int x, int y, int w, int h)
        {
            c.SetBounds(x, y, w, h);
            Controls.Add(c);
        }
        Place(league, 16, 19, 285, 32);
        Place(load, 310, 15, 155, 36);
        Place(unit, 475, 19, 159, 32);
        Place(market, 16, 62, 620, 53);
        Place(scan, 16, 118, 175, 36);
        Place(file, 202, 118, 154, 36);
        Place(hot, 16, 164, 612, 30);
        Place(state, 16, 200, 620, 52);
        Place(list, 16, 257, 618, 164);
        Place(images, 369, 118, 266, 36);
        Place(name, 16, 435, 373, 32);
        Place(ocr, 399, 430, 235, 37);
        Place(price, 16, 482, 618, 63);
        price.Tag="gold";
        name.TextChanged += (_, _) => ShowQuote();
        images.CheckedChanged += (_, _) => Clear();
        ocr.Click += (_, _) => { using var window = new OcrWindow(Lookup,this.captureScreen); window.ShowDialog(this); };
        state.Tag="muted";
        market.Tag="gold";
        load.Tag=true;
        Skin.Apply(this);
        list.Columns.Add("Oggetto / possibili corrispondenze", 345);
        list.Columns.Add("Stack · /u unità", 145);
        list.Columns.Add("Posizione", 95);
        unit.Items.AddRange(new[] { "Divine Orb", "Exalted Orb", "Chaos Orb" });
        unit.SelectedIndex = defaultUnit;
        unit.SelectedIndexChanged += (_, _) => { RefreshPrices(); PriceUnitChanged?.Invoke(); };
        league.SelectedIndexChanged += (_, _) => Clear();
        load.Click += async (_, _) => await LoadPrices();
        scan.Click += async (_, _) => await ScanScreen(true);
        file.Click += async (_, _) => await OpenFile();
        hot.CheckedChanged += (_, _) => Toggle();
        Shown += async (_, _) => await LoadPrices();
        SetBusy(false);
    }

    internal void Restyle(int index)
    {
        Skin.Apply(this);
        unit.SelectedIndex = index;
        layer?.Invalidate();
    }

    string Unit => Market.Units[unit.SelectedIndex];
    void SetBusy(bool value)
    {
        busy = value;
        league.Enabled = load.Enabled = !busy;
        images.Enabled = ocr.Enabled = !busy;
        scan.Enabled = file.Enabled = hot.Enabled = !busy && catalog?.Icons.Length > 0;
    }
    void Clear()
    {
        CloseLayer();
        catalog = null; hits = []; list.Items.Clear(); ShowQuote();
        market.Text = "Scegli la lega e carica il catalogo.";
        state.Text = "Le immagini sono analizzate solo sul PC.";
        if (hot.Checked) hot.Checked = false;
        if (!busy) SetBusy(false);
    }
    async Task LoadPrices()
    {
        if (busy) return;
        Clear(); SetBusy(true);
        var token = life.Token;
        try
        {
            if (league.Items.Count == 0)
            {
                state.Text = "Richiesta dell’elenco delle leghe…";
                var leagues = await source.GetLeagues(token);
                if (token.IsCancellationRequested) return;
                if (leagues.Length == 0) throw new InvalidDataException();
                league.Items.AddRange(leagues);
                league.SelectedIndex = Math.Max(0,Array.IndexOf(leagues,preferredLeague));
                if (string.IsNullOrWhiteSpace(name.Text)) return;
                images.Checked = false;
            }
            var progress = new Progress<string>(s => { if (!token.IsCancellationRequested && busy && catalog == null) state.Text = s; });
            catalog = await source.Fetch(league.Text, progress, token, images.Checked);
            if (token.IsCancellationRequested) return;
            market.Text = $"{catalog.League} · {catalog.Entries.Length} voci · {catalog.Icons.Length} icone · aggiornato {catalog.Updated:HH:mm} · {catalog.Missing} mancanti" +
                (catalog.Failed.Length == 0 ? "" : "\nCategorie non caricate: " + string.Join(", ", catalog.Failed));
            state.Text = images.Checked ? "Sposta il cursore fuori dalla griglia. La scansione usa il monitor sotto il puntatore." :
                "Consulta le quotazioni per nome senza catturare lo schermo.";
            ShowQuote();
        }
        catch (Exception) when (!token.IsCancellationRequested) { state.Text = "Dati non disponibili. Verifica rete e lega, poi riprova."; }
        catch (OperationCanceledException) { }
        finally { if (!token.IsCancellationRequested) SetBusy(false); }
    }

    async Task OpenFile()
    {
        if (busy || catalog == null) return;
        using var picker = new OpenFileDialog { Filter = "Screenshot|*.png;*.jpg;*.jpeg;*.webp" };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        await Analyze(picker.FileName, false);
    }

    async Task ScanScreen(bool delayed)
    {
        if (layer is { IsDisposed: false }) { CloseLayer(); if (!delayed) return; }
        if (busy || catalog == null) return;
        await Analyze(null, delayed);
    }
    async Task Analyze(string? path, bool delayed)
    {
        if (catalog is not { } data || busy) return;
        var token = life.Token;
        SetBusy(true);
        CloseLayer();
        hits = []; list.Items.Clear();
        bool restore = delayed && WindowState != FormWindowState.Minimized;
        try
        {
            if (delayed)
            {
                WindowState = FormWindowState.Minimized;
                await Task.Delay(3000, token);
            }
            state.Text = "Analisi in corso…";
            var bounds = Screen.FromPoint(Cursor.Position).Bounds;
            using var frame = path == null ? await captureScreen(bounds,token) : await Task.Run(()=>ReadFile(path),token);
            var result = await Task.Run(()=>Scanner.Scan(frame, data.Icons, token),token);
            if (token.IsCancellationRequested) return;
            hits = await Task.Run(()=>StackReader.Read(frame,result.Hits,token),token);
            if (token.IsCancellationRequested) return;
            state.Text = result.Grids == 0 ? "Griglia non trovata. Verifica monitor, risoluzione e inventario aperto." :
                hits.Length == 0 ? "Griglia trovata, nessuna icona sufficientemente simile." :
                $"{hits.Length} celle · /u = quantità non verificata · ? = più candidati · — = dato assente";
            if (path == null && hits.Length > 0)
            {
                layer = new PriceLayer(bounds, hits, Unit);
                layer.VisibleChanged += (_,_)=>PriceUnitChanged?.Invoke();
                layer.Show();
            }
            RefreshPrices();
        }
        catch (Exception) when (!token.IsCancellationRequested) { state.Text = "Impossibile acquisire o analizzare l’immagine."; }
        catch (OperationCanceledException) { }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                SetBusy(false);
                if (restore && layer == null) WindowState = FormWindowState.Normal;
            }
        }
    }

    internal static SKBitmap ReadFile(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length > 40_000_000) throw new InvalidDataException();
        using var decoder = SKCodec.Create(input) ?? throw new InvalidDataException();
        if (decoder.Info.Width > 10000 || decoder.Info.Height > 6000) throw new InvalidDataException();
        return SKBitmap.Decode(decoder) ?? throw new InvalidDataException();
    }

    internal static Rectangle PrimaryBounds => Screen.PrimaryScreen?.Bounds
        ?? throw new InvalidOperationException("No primary monitor.");

    internal static SKBitmap Screenshot(Rectangle r)
    {
        using var image = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(image))
            graphics.CopyFromScreen(r.Location, Point.Empty, r.Size, CopyPixelOperation.SourceCopy);
        using var memory = new MemoryStream();
        image.Save(memory, ImageFormat.Png);
        memory.Position = 0;
        return SKBitmap.Decode(memory) ?? throw new InvalidDataException();
    }

    public void Lookup(string text)
    {
        if (!busy && catalog == null) images.Checked = false;
        name.Text = text;
        ShowQuote();
        if (!busy && catalog == null && league.SelectedIndex >= 0) _ = LoadPrices();
    }

    void ShowQuote()
    {
        if (string.IsNullOrWhiteSpace(name.Text)) { price.Text = ""; return; }
        if (catalog == null) { price.Text = "Scegli la lega e premi Carica prezzi per cercare questo nome."; return; }
        var entries = catalog.Lookup(name.Text);
        price.Text = entries.Length == 0 ? "Nessuna corrispondenza esatta. Verifica nome, lingua e lega." :
            $"{entries[0].Name}: {Market.Display(entries, Unit)} per unità · {catalog.League}";
    }

    void RefreshPrices()
    {
        ShowQuote();
        list.BeginUpdate(); list.Items.Clear();
        foreach (var hit in hits)
            list.Items.Add(new ListViewItem(new[] { string.Join(" / ", hit.Quotes.Select(q => q.Name)), Market.Badge(hit, Unit), $"{hit.X}, {hit.Y}" }));
        list.EndUpdate();
        if (layer is { IsDisposed: false }) layer.UpdateUnit(Unit);
    }
    void CloseLayer()
    {
        layer?.Close(); layer = null;
    }

    const int ScanId = 723, UnitId = 724;
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    void Toggle()
    {
        if (registered)
        {
            UnregisterHotKey(Handle, ScanId);
            UnregisterHotKey(Handle, UnitId);
            registered = false;
        }
        if (!hot.Checked) return;
        if (RegisterHotKey(Handle, ScanId, 0x4000, (uint)Keys.F7))
        {
            if (RegisterHotKey(Handle, UnitId, 0x4000, (uint)Keys.F6))
            {
                registered = true;
                state.Text = "F7 legge il monitor sotto il puntatore. F6 cambia la valuta.";
                return;
            }
            UnregisterHotKey(Handle, ScanId);
        }
        hot.Checked = false;
        state.Text = "F7 o F6 già in uso. Puoi usare i pulsanti.";
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && registered && !busy)
        {
            if (m.WParam.ToInt32() == ScanId) _ = ScanScreen(false);
            if (m.WParam.ToInt32() == UnitId && CycleInventoryUnit?.Invoke() != true) unit.SelectedIndex = (unit.SelectedIndex + 1) % unit.Items.Count;
        }
        base.WndProc(ref m);
    }
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        life.Cancel();
        hot.Checked = false;
        CloseLayer();
        source.Dispose();
        life.Dispose();
        base.OnFormClosed(e);
    }
}

sealed class PriceLayer : Form
{
    internal IntPtr GameWindow { get; init; }
    OverlayInput? outside;
    // The form spans the screen. Only the painted badges and total are inside.
    readonly List<Rectangle> labels = new();
    internal bool InsideOverlay(Point screen)
    {
        var local=PointToClient(screen);
        foreach(var label in labels) if(label.Contains(local)) return true;
        return false;
    }
    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        outside?.Dispose();
        outside=Visible ? OverlayInput.Outside(this,InsideOverlay,Close,GameWindow) : null;
    }
    readonly Hit[] hits;
    string unit;
    readonly System.Windows.Forms.Timer expiry = new() { Interval = 30000 };
    readonly bool listings;
    public PriceLayer(Rectangle bounds, Hit[] hits, string unit, bool listings=false)
    {
        this.listings = listings;
        this.hits = hits;
        this.unit = unit;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = BridgeWindow.OverlayPinned;
        BackColor = TransparencyKey = Color.Magenta;
        Bounds = bounds;
        DoubleBuffered = true;
        expiry.Tick += (_, _) => Close();
        expiry.Start();
    }
    protected override bool ShowWithoutActivation => GameWindow==IntPtr.Zero || GameInput.Active!=GameWindow;
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80 | 0x80000;
            return p;
        }
    }
    public void UpdateUnit(string value)
    {
        unit = value;
        expiry.Stop();
        expiry.Start();
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        labels.Clear();
        using var bg = new SolidBrush(Skin.Ink);
        using var text = new SolidBrush(Skin.Gold);
        using var align = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        if (!listings)
        {
            var title=Market.Summary(hits,unit);
            using var heading=new Font("Segoe UI",18,FontStyle.Bold,GraphicsUnit.Pixel);
            int width=(int)Math.Ceiling(e.Graphics.MeasureString(title,heading).Width)+32;
            var panel=new Rectangle((ClientSize.Width-width)/2,ClientSize.Height-52,width,36);
            if (hits.Any(h=>panel.IntersectsWith(new Rectangle(h.X,h.Y,h.Size,h.Size)))) panel.Y=48;
            labels.Add(panel);
            e.Graphics.FillRectangle(bg,panel);
            e.Graphics.DrawRectangle(Pens.DarkGoldenrod,panel);
            if (!CurrencyArt.Draw(e.Graphics,title,heading,text.Color,panel,true)) e.Graphics.DrawString(title,heading,text,panel,align);
        }
        foreach (var hit in hits)
        {
            var price = listings ? Market.Display(hit.Quotes,unit) : Market.Badge(hit,unit);
            using var font = new Font("Segoe UI", Math.Clamp(hit.Size*.28f,11,30),FontStyle.Bold,GraphicsUnit.Pixel);
            int h = Math.Max(16, (int)Math.Ceiling(hit.Size*.39));
            var r = listings ? new Rectangle(hit.X,hit.Y,hit.Size*2,hit.Size/2)
                : new Rectangle(hit.X, hit.Y + hit.Size - h, hit.Size, h);
            if (listings) price = price == "—" ? "No rate" : "≈ " + price;
            // Put the amount above its unit instead of shrinking both into one tiny line.
            void Line(string value,Rectangle bounds,Font face)
            {
                labels.Add(bounds);
                e.Graphics.FillRectangle(bg,bounds);
                if(CurrencyArt.Draw(e.Graphics,value,face,text.Color,bounds,true,true)) return;
                var width=e.Graphics.MeasureString(value,face,int.MaxValue,StringFormat.GenericTypographic).Width;
                var scale=Math.Min(1,Math.Max(1,bounds.Width-3)/Math.Max(1,width));
                using var fitted=new Font(face.FontFamily,face.Size*scale,FontStyle.Bold,GraphicsUnit.Pixel);
                e.Graphics.DrawString(value,fitted,text,bounds,align);
            }
            int split=price.IndexOf(' ');
            if(!listings && split>0 && e.Graphics.MeasureString(price,font).Width>r.Width)
            {
                int footer=Math.Max(12,(int)(hit.Size*.28));
                using var small=new Font(font.FontFamily,font.Size*.78f,FontStyle.Bold,GraphicsUnit.Pixel);
                Line(price[..split],new Rectangle(r.X,r.Y-footer,r.Width,h),font);
                Line(price[(split+1)..],new Rectangle(r.X,r.Bottom-footer,r.Width,footer),small);
            }
            else Line(price,r,font);
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { outside?.Dispose(); expiry.Dispose(); }
        base.Dispose(disposing);
    }
}
