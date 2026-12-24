using System.Runtime.InteropServices;

namespace Gfn;

internal sealed partial class BridgeWindow
{
    readonly CheckBox automatic = new() { Text = "Ctrl+D / Ctrl+C in gioco" };
    readonly ComboBox marketLeague = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly QuickPrices prices = new();
    readonly System.Windows.Forms.Timer gameTimer = new() { Interval = 180 };
    readonly Label shortcutStatus = new();
    CancellationTokenSource? activeSearch;
    PriceToast? toast;
    IntPtr game;
    GameClient mode;
    uint sequence;
    bool registered, copying;
    long copyTime;
    long lastAttempt;
    bool loadingLeagues;

    void InitAutomatic()
    {
        automatic.CheckedChanged += (_, _) =>
        {
            if (automatic.Checked)
            {
                sequence = GameInput.GetClipboardSequenceNumber();
                gameTimer.Start();
                shortcutStatus.Text = "In PoE2: Ctrl+D o Ctrl+C. In GFN: Ctrl+D legge lo schermo.";
            }
            else
            {
                gameTimer.Stop();
                UnregisterShortcut();
                game = IntPtr.Zero;
                mode = GameClient.None;
                CancelSearch();
                shortcutStatus.Text = "Copia e scorciatoia disattivate. L’incolla avvia sempre la ricerca.";
            }
        };
        gameTimer.Tick += (_, _) => MonitorGame();
        marketLeague.SelectedIndexChanged += (_, _) =>
        {
            if (displayed is { } receipt && AutoLookup.Route(receipt.Item) == LookupKind.Market)
                Search(receipt);
            else if (displayed == null) CancelSearch();
        };
        marketLeague.DropDown += async (_, _) => await LoadLeagues();
        Shown += async (_, _) => await LoadLeagues();
    }

    async Task LoadLeagues()
    {
        if (loadingLeagues || marketLeague.Items.Count != 0 || closing) return;
        loadingLeagues = true;
        try
        {
            var names = await prices.Leagues(cancel.Token);
            if (closing) return;
            marketLeague.Items.AddRange(names);
            if (names.Length == 1) marketLeague.SelectedIndex = 0;
            if (names.Length == 0) shortcutStatus.Text = "Nessuna lega disponibile. Riapri l’elenco per riprovare.";
        }
        catch (Exception) when (!closing) { shortcutStatus.Text = "Rete o leghe non disponibili. Riapri l’elenco per riprovare."; }
        catch (Exception) when (closing) { }
        finally { loadingLeagues = false; }
    }

    void UnregisterShortcut()
    {
        if (registered && IsHandleCreated) GameInput.Release(Handle);
        registered = false;
    }

    void MonitorGame()
    {
        if (closing || !automatic.Checked) return;
        var active = GameInput.Active;
        var latest = GameInput.GetClipboardSequenceNumber();
        if (active != game)
        {
            UnregisterShortcut();
            game = active;
            mode = GameInput.Identify(active);
            lastAttempt = 0;
        }
        if (mode == GameClient.None) { sequence = latest; return; }
        if (!registered && Environment.TickCount64 - lastAttempt >= 1500)
        {
            lastAttempt = Environment.TickCount64;
            registered = GameInput.Register(Handle);
            shortcutStatus.Text = registered
                ? (mode == GameClient.Local ? "PoE2: Ctrl+D o Ctrl+C cerca l’oggetto." : "GFN: Ctrl+D cerca dal tooltip o dall’icona.")
                : "Ctrl+D occupato. Usa Ctrl+C in locale o libera il tasto in EE2.";
        }
        if (!AutoLookup.IsFresh(sequence, latest)) return;
        if (mode == GameClient.Local && (GameInput.Owner(GameInput.GetClipboardOwner()) == GameInput.Owner(active)
            || (copying && GameInput.Active == active)))
        {
            try
            {
                if (GameInput.Active != active) return;
                var text = Clipboard.GetText(TextDataFormat.UnicodeText);
                if (latest != GameInput.GetClipboardSequenceNumber()) return;
                var item = Item.Parse(text);
                if (item != null)
                {
                    copying = false;
                    Current.Add(item);
                    RefreshItem();
                }
            }
            catch (ExternalException) { return; }
        }
        sequence = latest;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && m.WParam.ToInt32() == GameInput.Shortcut && registered && automatic.Checked && !closing)
            Shortcut();
        base.WndProc(ref m);
    }

    async void Shortcut()
    {
        if (copying || game != GameInput.Active || mode == GameClient.None) return;
        var window = game;
        var cursor = Cursor.Position;
        if (mode == GameClient.Cloud)
        {
            Current.Clear(); RefreshItem();
            var token = BeginSearch();
            if (marketLeague.SelectedIndex < 0) { Present("Scegli la lega in OrbScope prima di cercare.", cursor); return; }
            var league = marketLeague.Text;
            Present("GFN · ricerca in corso…", cursor, false);
            try
            {
                var result = await prices.ScreenPrice(cursor, league, token);
                if (!token.IsCancellationRequested && !closing) Present(result, cursor);
            }
            catch (Exception) when (!token.IsCancellationRequested && !closing)
            { Present("Cattura o prezzi non disponibili. Controlla rete e modalità finestra.", cursor); }
            catch (Exception) when (token.IsCancellationRequested || closing) { }
            return;
        }
        copying = true;
        var stamp = ++copyTime;
        try
        {
            for (int i = 0; i < 30 && !GameInput.Ready; i++) await Task.Delay(20);
            if (closing || !automatic.Checked || game != window || !copying || stamp != copyTime) return;
            CancelSearch();
            Current.Clear(); RefreshItem();
            sequence = GameInput.GetClipboardSequenceNumber();
            if (!GameInput.CopyOnce(window)) { Present("Copia non riuscita. Riprova con Ctrl+C.", cursor); return; }
            for (int i = 0; i < 16 && copying && !closing && automatic.Checked && stamp == copyTime; i++)
            {
                await Task.Delay(45);
                MonitorGame();
            }
            if (copying && !closing && automatic.Checked && stamp == copyTime)
                Present("Nessuna nuova copia di PoE2. Controlla il cursore e riprova.", cursor);
        }
        finally { if (stamp == copyTime) copying = false; }
    }

    void CancelSearch()
    {
        activeSearch?.Cancel();
        activeSearch?.Dispose();
        activeSearch = null;
        toast?.Close(); toast = null;
    }
    CancellationToken BeginSearch()
    {
        CancelSearch();
        activeSearch = CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);
        return activeSearch.Token;
    }
    void Present(string message, Point cursor, bool show = true)
    {
        notice.Text = message;
        toast?.Close();
        if (show && (WindowState == FormWindowState.Minimized || !ContainsFocus))
        {
            toast = new PriceToast(message, cursor);
            toast.Show();
        }
    }

    async void Search(Receipt receipt)
    {
        var token = BeginSearch();
        var inbox = Current;
        var cursor = Cursor.Position;
        var item = receipt.Item;
        var route = AutoLookup.Route(item);
        notice.Text = $"Ricerca: {item.Label}…";
        try
        {
            string? message = null;
            if (route == LookupKind.Market && marketLeague.SelectedIndex >= 0)
            {
                try { message = await prices.Exact(item.Name, marketLeague.Text, token); }
                catch (Exception) when (!token.IsCancellationRequested)
                { notice.Text = "Catalogo non disponibile. Provo con EE2…"; }
            }
            if (!AutoLookup.Current(receipt, inbox, token)) return;
            if (message == null)
                message = route == LookupKind.Unsupported ? "Formato non riconosciuto. Controlla il testo dell’oggetto." :
                    await Ee2Field.Search(receipt, inbox, token, message =>
                    {
                        if (AutoLookup.Current(receipt, inbox, token)) Present(message, cursor);
                    });
            if (AutoLookup.Current(receipt, inbox, token)) Present(message, cursor);
        }
        catch (Exception) when (!token.IsCancellationRequested && !closing)
        {
            if (AutoLookup.Current(receipt, inbox, token)) Present("Prezzi non disponibili. Controlla rete e lega, poi riprova.", cursor);
        }
        catch (Exception) when (token.IsCancellationRequested || closing) { }
    }

    void StopAutomatic()
    {
        gameTimer.Stop();
        UnregisterShortcut();
        CancelSearch();
        gameTimer.Dispose();
        prices.Dispose();
    }
}
