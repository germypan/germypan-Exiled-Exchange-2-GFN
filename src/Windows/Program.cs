using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Gfn;
internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new BridgeWindow());
    }
}

internal sealed class BridgeWindow : Form
{
    readonly Label state = new() { Text = "Nessuna sessione attiva." };
    readonly Label received = new() { Text = "Nessun oggetto in attesa." };
    readonly Label notice = new() { Text = "Per una prova, avvia una sessione locale." };
    readonly TextBox url = new() { ReadOnly = true, ShortcutsEnabled = false };
    readonly Button local = new() { Text = "Prova locale" };
    readonly Button steam = new() { Text = "Sessione Steam" };
    readonly Button stop = new() { Text = "Chiudi sessione", Enabled = false };
    readonly Button copyLink = new() { Text = "Copia indirizzo", Enabled = false };
    readonly Button copy = new() { Text = "Copia per EE2", Enabled = false };
    readonly Button title = new() { Text = "Titolo GFN" };
    readonly Button icons = new() { Text = "Icone e prezzi" };
    IconWindow? iconWindow;
    readonly System.Windows.Forms.Timer timer = new() { Interval = 300 };
    readonly CancellationTokenSource cancel = new();
    Relay? relay;
    Tunnel? tunnel;
    bool working;
    bool closing;
    bool done;
    long last;

    public BridgeWindow()
    {
        Text = "EE2 · GeForce NOW   0.0.2";
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(620, 510);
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
            Place(l, 22, y, 578, h);
        }
        Note("1   Scegli come ricevere l’oggetto", 18, 30, true);
        Place(local, 22, 51, 175, 37);
        Place(steam, 206, 51, 195, 37);
        Place(stop, 410, 51, 187, 37);
        Place(state, 22, 99, 575, 42);
        Place(url, 22, 145, 399, 30);
        Place(copyLink, 430, 140, 167, 36);
        Note("2   Incolla nella pagina di ricezione", 195, 28, true);
        Note("Steam: apri l’indirizzo nel browser di Shift+Tab. In PoE2 in inglese, punta l’oggetto e premi Ctrl+C. Torna nella pagina e premi Ctrl+V.", 225, 58);
        Place(received, 22, 289, 575, 42);
        Note("3   Incolla in EE2", 338, 27, true);
        Note("Copia l’oggetto, torna al gioco e apri EE2 con Maiusc+Spazio. Incolla nel campo Price check. Non usare Ctrl+D.", 365, 53);
        Place(copy, 22, 421, 200, 36);
        Place(title, 232, 421, 160, 36);
        Place(icons, 402, 421, 195, 36);
        icons.Click += (_, _) => {
            if (iconWindow == null || iconWindow.IsDisposed) { iconWindow = new IconWindow(); iconWindow.Show(this); }
            iconWindow.WindowState = FormWindowState.Normal;
            iconWindow.Activate();
        };
        Place(notice, 22, 463, 575, 44);
        notice.ForeColor = Color.FromArgb(156, 224, 214);
        local.Click += async (_, _) => await Start(null);
        steam.Click += async (_, _) => await SelectTunnel();
        stop.Click += async (_, _) => await Stop();
        copyLink.Click += (_, _) => Write(url.Text, "Indirizzo copiato. Non condividerlo.");
        title.Click += (_, _) => FindTitle();
        copy.Click += (_, _) => CopyItem();
        timer.Tick += (_, _) => RefreshItem();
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
        working = true;
        local.Enabled = steam.Enabled = false;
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
        timer.Stop();
        stop.Enabled = copyLink.Enabled = copy.Enabled = false;
        url.Clear();
        received.Text = "Nessun oggetto in attesa.";
        last = 0;
        try { tunnel?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { notice.Text = "Verifica che cloudflared sia terminato."; }
        tunnel = null;
        try { if (relay != null) await relay.DisposeAsync(); }
        catch (OperationCanceledException) { state.Text = "Arresto del server locale scaduto."; }
        relay = null;
        local.Enabled = steam.Enabled = !closing;
    }
    async Task Stop()
    {
        if (working) return;
        working = true;
        state.Text = "Sessione chiusa.";
        notice.Text = "Gli appunti di Windows non sono stati modificati.";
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
        while (working) await Task.Delay(50);
        await Stop();
        timer.Dispose();
        cancel.Dispose();
        done = true;
        Close();
    }

    void RefreshItem()
    {
        if (relay == null) return;
        if (tunnel is { Active: false })
        {
            timer.Stop();
            _ = Stop();
            state.Text = "Tunnel interrotto. Riapri la sessione.";
            return;
        }
        var item = relay.Items.Peek();
        copy.Enabled = item != null;
        if (item == null) received.Text = "Nessun oggetto in attesa.";
        else if (relay.Items.Revision != last)
        {
            last = relay.Items.Revision;
            received.Text = $"Oggetto {last}: {item.Name}";
            notice.Text = "Verifica il nome, poi premi Copia per EE2.";
        }
    }

    void CopyItem()
    {
        if (relay?.Items.Peek() is not { } item) { RefreshItem(); return; }
        if (!Write(item.Text.ReplaceLineEndings("\r\n"), "Copiato. Incolla nel campo Price check di EE2.")) return;
        relay.Items.RemoveIfCurrent(item);
        RefreshItem();
    }

    bool Write(string text, string message)
    {
        if (text.Length == 0) return false;
        try { Clipboard.SetText(text, TextDataFormat.UnicodeText); notice.Text = message; return true; }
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
