using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Gfn;
internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args is ["--self-test"])
        {
            using var form = new BridgeWindow();
            form.SelfTest();
            return;
        }
        Application.Run(new BridgeWindow());
    }
}

internal sealed partial class BridgeWindow : Form
{
    readonly Label state = new() { Text = "Nessuna sessione attiva. Puoi incollare il testo direttamente qui." };
    readonly Label received = new() { Text = "Nessun oggetto in attesa." };
    readonly Label notice = new() { Text = "La ricerca parte all’incolla. Per gli affissi apri Price check in EE2." };
    readonly TextBox url = new() { ReadOnly = true, ShortcutsEnabled = false };
    readonly TextBox preview = new()
    {
        ReadOnly = true,
        Multiline = true,
        WordWrap = true,
        ScrollBars = ScrollBars.Vertical,
        ShortcutsEnabled = false,
        BackColor = Color.FromArgb(31, 44, 52),
        ForeColor = Color.White
    };
    readonly Button local = new() { Text = "Prova locale" };
    readonly Button steam = new() { Text = "Sessione Steam" };
    readonly Button stop = new() { Text = "Chiudi sessione", Enabled = false };
    readonly Button copyLink = new() { Text = "Copia indirizzo", Enabled = false };
    readonly Button copy = new() { Text = "Copia per EE2", Enabled = false };
    readonly Button title = new() { Text = "Titolo GFN" };
    readonly Button icons = new() { Text = "Icone e prezzi" };
    readonly Button paste = new() { Text = "Incolla oggetto" };
    readonly Button quote = new() { Text = "Stima per nome", Enabled = false };
    readonly Button map = new() { Text = "Waystone", Enabled = false };
    readonly Button clear = new() { Text = "Rimuovi", Enabled = false };
    readonly Button launch = new() { Text = "Avvia EE2" };
    readonly CheckBox pin = new() { Text = "In primo piano" };
    readonly System.Windows.Forms.Timer timer = new() { Interval = 300 };
    readonly CancellationTokenSource cancel = new();
    readonly Inbox manual = new();
    Inbox Current => relay?.Items ?? manual;
    Receipt? displayed;
    IconWindow? iconWindow;
    Relay? relay;
    Tunnel? tunnel;
    bool working, closing, done, checking;
    DateTime nextCheck;
    int failures;
    readonly HttpClient health = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    { Timeout = TimeSpan.FromSeconds(6) };

    public BridgeWindow()
    {
        var version = typeof(Program).Assembly.GetName().Version!.ToString(3);
        Text = $"OrbScope · Prezzi PoE2   {version}";
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(660, 765);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        BackColor = Color.FromArgb(22, 32, 39);
        ForeColor = Color.FromArgb(232, 241, 238);
        void Place(Control c, int x, int y, int w, int h)
        {
            c.SetBounds(x, y, w, h);
            if (c is Button b)
            {
                b.FlatStyle = FlatStyle.Flat;
                b.BackColor = Color.FromArgb(42, 63, 73);
                b.FlatAppearance.BorderColor = Color.FromArgb(90, 119, 124);
            }
            Controls.Add(c);
        }
        void Note(string text, int y, int h, bool emphasis = false)
        {
            var l = new Label { Text = text };
            if (emphasis) l.ForeColor = Color.FromArgb(255, 202, 130);
            Place(l, 18, y, 624, h);
        }
        Note("Ricevi il testo dell’oggetto", 13, 26, true);
        Place(paste, 18, 42, 152, 37);
        Place(local, 179, 42, 135, 37);
        Place(steam, 323, 42, 157, 37);
        Place(stop, 489, 42, 153, 37);
        Place(state, 18, 88, 624, 42);
        Place(url, 18, 137, 451, 30);
        Place(copyLink, 479, 131, 163, 37);
        Note("Steam: apri l’indirizzo nel browser di Maiusc+Tab. Copia l’oggetto in PoE2 con Ctrl+C e incollalo nella pagina con Ctrl+V.", 175, 49);
        Place(received, 18, 229, 624, 46);
        Place(preview, 18, 277, 624, 137);
        Place(copy, 18, 423, 166, 37);
        Place(quote, 192, 423, 165, 37);
        Place(map, 365, 423, 134, 37);
        Place(clear, 507, 423, 135, 37);
        Note("Affissi: tieni aperto Price check di EE2 in inglese (Maiusc+Spazio). Copia per EE2 è la modalità manuale di riserva.", 474, 52);
        Place(launch, 18, 530, 135, 37);
        Place(title, 161, 530, 141, 37);
        Place(icons, 310, 530, 153, 37);
        Place(pin, 482, 530, 160, 37);
        Place(notice, 18, 575, 624, 48);
        var updates = new Button { Text = "Aggiornamenti su GitHub" };
        Place(updates, 18, 623, 235, 34);
        Place(automatic, 18, 667, 248, 36);
        Place(marketLeague, 285, 669, 357, 32);
        Place(shortcutStatus, 18, 709, 624, 48);
        shortcutStatus.Text = "Scegli la lega. Attiva la casella per cercare dalla copia in gioco.";
        InitAutomatic();
        updates.Click += (_, _) => OpenUpdates();
        received.ForeColor = Color.FromArgb(255, 202, 130);
        notice.ForeColor = Color.FromArgb(156, 224, 214);
        local.Click += async (_, _) => await Start(null);
        steam.Click += async (_, _) => await SelectTunnel();
        stop.Click += async (_, _) => await Stop();
        copyLink.Click += (_, _) => Write(url.Text, "Indirizzo copiato. Non condividerlo.");
        title.Click += (_, _) => FindTitle();
        launch.Click += (_, _) => LaunchEE2();
        pin.CheckedChanged += (_, _) => TopMost = pin.Checked;
        paste.Click += (_, _) => PasteLocal();
        clear.Click += (_, _) => { Current.Clear(); RefreshItem(); notice.Text = "Oggetto rimosso."; };
        copy.Click += (_, _) => CopyItem();
        map.Click += (_, _) => { if (displayed?.Item is { } item) { using var dialog = new MapWindow(item); dialog.ShowDialog(this); } };
        icons.Click += (_, _) => OpenPrices(null);
        quote.Click += (_, _) => { if (displayed?.Item is { IsCommodity: true } item) OpenPrices(item.Name); };
        timer.Tick += async (_, _) => { RefreshItem(); await CheckTunnel(); };
        timer.Start();
        FormClosing += OnClosing;
    }
    async Task SelectTunnel()
    {
        if (MessageBox.Show(this, "La pagina sarà raggiungibile da Internet tramite Cloudflare. Chi ha l’indirizzo può inviare oggetti. Non condividerlo. Il testo incollato passa per Cloudflare. Vuoi avviare il tunnel?",
            "Sessione Steam", MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        using var picker = new OpenFileDialog { Filter = "Cloudflared|cloudflared*.exe", Title = "Seleziona cloudflared.exe di Cloudflare" };
        if (picker.ShowDialog(this) == DialogResult.OK) await Start(picker.FileName);
    }

    async Task Start(string? binary)
    {
        if (working || relay != null || closing) return;
        CancelSearch();
        working = true;
        local.Enabled = steam.Enabled = paste.Enabled = false;
        manual.Clear(); RefreshItem();
        state.Text = "Avvio in corso…";
        try
        {
            relay = await Relay.Start();
            cancel.Token.ThrowIfCancellationRequested();
            string origin = relay.Address;
            if (binary != null)
            {
                tunnel = new Tunnel(binary, relay.Address);
                origin = await tunnel.Start(cancel.Token);
            }
            url.Text = origin + relay.Path;
            state.Text = binary == null ? "Prova locale: apri l’indirizzo nel browser di questo PC." :
                "Sessione Steam attiva. Usa l’indirizzo solo nel browser di Steam.";
            notice.Text = "Copia l’indirizzo per aprire la pagina.";
            stop.Enabled = copyLink.Enabled = true;
            nextCheck = DateTime.UtcNow.AddSeconds(15); failures = 0; paste.Enabled = true;
            timer.Start();
        }
        catch (Exception ex)
        {
            await Cleanup();
            state.Text = ex is TimeoutException ? "Tunnel non pronto entro 45 secondi." : "Avvio non riuscito. Controlla cloudflared e la connessione.";
            notice.Text = "Puoi riprovare o usare la prova locale.";
        }
        finally { working = false; }
    }

    async Task Cleanup()
    {
        timer.Stop(); CancelSearch(); manual.Clear();
        stop.Enabled = copyLink.Enabled = copy.Enabled = false;
        url.Clear();
        received.Text = "Nessun oggetto in attesa.";
        displayed = null; preview.Clear(); map.Enabled = quote.Enabled = clear.Enabled = false;
        try { tunnel?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { notice.Text = "Verifica che cloudflared sia terminato."; }
        tunnel = null;
        try { if (relay != null) await relay.DisposeAsync(); }
        catch (OperationCanceledException) { state.Text = "Arresto del server locale scaduto."; }
        relay = null;
        local.Enabled = steam.Enabled = paste.Enabled = !closing;
        if (!closing) timer.Start();
    }
    async Task Stop()
    {
        if (working) return;
        working = true;
        state.Text = "Sessione chiusa.";
        notice.Text = "Il link non è più attivo. Gli appunti non vengono cancellati.";
        try { await Cleanup(); }
        finally { working = false; }
    }

    async void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (done) return;
        e.Cancel = true;
        if (closing) return;
        closing = true;
        cancel.Cancel();
        StopAutomatic();
        while (working) await Task.Delay(50);
        await Stop();
        timer.Dispose(); health.Dispose();
        cancel.Dispose();
        done = true;
        Close();
    }

    async Task CheckTunnel()
    {
        if (working || closing || checking || tunnel is not { } current) return;
        if (!current.Active)
        {
            await Stop(); state.Text = "Tunnel terminato. Avvia un’altra sessione.";
            return;
        }
        if (DateTime.UtcNow < nextCheck) return;
        checking = true;
        bool ok = false;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, url.Text);
            using var response = await health.SendAsync(request, cancel.Token);
            ok = response.StatusCode == System.Net.HttpStatusCode.NoContent;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or ObjectDisposedException) { }
        finally { checking = false; }
        if (closing || current != tunnel || working) return;
        nextCheck = DateTime.UtcNow.AddSeconds(15);
        failures = ok ? 0 : failures + 1;
        state.Text = ok ? "Sessione Steam attiva. Usa il link solo nel browser di Steam." :
            $"Link non raggiungibile ({failures}/3). Nuova verifica tra 15 s.";
        if (failures >= 3)
        {
            await Stop();
            state.Text = "Connessione persa. Sessione chiusa: crea un nuovo link.";
        }
    }

    void RefreshItem()
    {
        var next = Current.Snapshot();
        if (ReferenceEquals(next, displayed)) return;
        displayed = next;
        copy.Enabled = clear.Enabled = next != null;
        quote.Enabled = next?.Item.IsCommodity == true;
        map.Enabled = next?.Item.IsWaystone == true;
        if (next == null)
        {
            CancelSearch();
            received.Text = "Nessun oggetto in attesa.";
            preview.Clear();
            notice.Text = "Il testo in attesa è stato rimosso o è scaduto.";
            return;
        }
        var item = next.Item;
        received.Text = $"#{next.Id} · {item.Language} · {item.Rarity} · {item.Label}";
        preview.Text = item.Text.ReplaceLineEndings("\r\n");
        preview.SelectionStart = 0; preview.ScrollToCaret();
        if (!selfTest) Search(next);
    }

    void PasteLocal()
    {
        try
        {
            var item = Item.Parse(Clipboard.GetText(TextDataFormat.UnicodeText));
            if (item == null) { notice.Text = "Gli appunti non contengono un oggetto PoE2 valido."; return; }
            Current.Add(item); RefreshItem();
        }
        catch (ExternalException) { notice.Text = "Appunti occupati. Riprova."; }
    }
    void CopyItem()
    {
        if (displayed is not { } current) return;
        bool attempted = false;
        bool copied = Current.Consume(current, item =>
        {
            attempted = true;
            return Write(item.Text.ReplaceLineEndings("\r\n"), "Copiato.");
        });
        RefreshItem();
        if (copied) notice.Text = "Copiato. Incolla il testo nel campo Price check di EE2.";
        else if (!attempted) notice.Text = "Oggetto cambiato o scaduto. Verifica prima di copiare.";
    }

    void OpenPrices(string? name)
    {
        if (iconWindow == null || iconWindow.IsDisposed)
        {
            iconWindow = new IconWindow();
            iconWindow.Show(this);
        }
        iconWindow.WindowState = FormWindowState.Normal;
        iconWindow.Activate();
        if (name != null) iconWindow.Lookup(name);
    }

    void OpenUpdates()
    {
        try { Process.Start(new ProcessStartInfo("https://github.com/germypan/germypan-Exiled-Exchange-2-GFN/releases/latest") { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { notice.Text = "Impossibile aprire il browser."; }
    }

    void LaunchEE2()
    {
        using var picker = new OpenFileDialog
        {
            Filter = "Exiled Exchange 2|Exiled Exchange 2.exe",
            Title = "Scegli l’eseguibile di EE2 originale già installato"
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        if (!string.Equals(Path.GetFileName(picker.FileName), "Exiled Exchange 2.exe", StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(picker.FileName) { UseShellExecute = false, Arguments = "--force-renderer-accessibility" });
            notice.Text = "Avvio richiesto. Verifica la lingua, la lega e il titolo della finestra in EE2.";
        }
        catch (System.ComponentModel.Win32Exception) { notice.Text = "Impossibile avviare EE2. Verifica l’installazione."; }
    }
    bool selfTest;
    public void SelfTest()
    {
        selfTest = true;
        timer.Stop();
        if (!Text.StartsWith("OrbScope · Prezzi PoE2", StringComparison.Ordinal) || Application.ProductName != "OrbScope")
            throw new InvalidOperationException("Identità del prodotto non valida.");
        manual.Add(Item.Parse("Item Class: Currency\nRarity: Currency\nExalted Orb\n--------\nStack Size: 1/20\n")!);
        RefreshItem();
        if (!quote.Enabled || map.Enabled || !preview.Text.Contains("Exalted Orb") || !copy.Enabled)
            throw new InvalidOperationException("Anteprima non valida.");
        using var icon = new IconWindow();
        using var ocr = new OcrWindow(icon.Lookup);
        _ = ocr.Handle;
        using var tile = new SkiaSharp.SKBitmap(16, 16);
        if (tile.Width != 16) throw new InvalidOperationException("SkiaSharp non disponibile.");
        using var maps = new MapWindow(Item.Parse("Item Class: Waystones\nRarity: Rare\nWaystone (Tier 14)\n--------\nMonster Level: 78")!);
        _ = Handle; _ = icon.Handle; _ = maps.Handle;
        manual.Clear(); RefreshItem();
        if (copy.Enabled || preview.Text.Length != 0) throw new InvalidOperationException("Anteprima non azzerata.");
        StopAutomatic(); health.Dispose(); timer.Dispose(); cancel.Dispose();
    }
    bool Write(string text, string message)
    {
        if (text.Length == 0) return false;
        try { Clipboard.SetText(text, TextDataFormat.UnicodeText); sequence = GameInput.GetClipboardSequenceNumber(); notice.Text = message; return true; }
        catch (ExternalException) { notice.Text = "Appunti occupati. Riprova."; return false; }
    }

    void FindTitle()
    {
        var titles = new HashSet<string>();
        foreach (var proc in Process.GetProcessesByName("GeForceNOW"))
        {
            using (proc)
            {
                try { if (!string.IsNullOrWhiteSpace(proc.MainWindowTitle)) titles.Add(proc.MainWindowTitle); }
                catch (InvalidOperationException) { }
            }
        }
        if (titles.Count == 1) Write(titles.Single(), "Titolo copiato. Incollalo in EE2 → Settings → General → Window title.");
        else notice.Text = "Nessun titolo univoco. Controlla che il client GFN sia aperto.";
    }
}
