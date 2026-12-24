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
            if (displayed is { } receipt)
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
                : "Ctrl+D occupato. Usa Ctrl+C in locale o libera la scorciatoia.";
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

    readonly Trade trade = new();
    readonly Engine engine = new();
    TradeWindow? results;
    void OpenResults()
    {
        if (results == null || results.IsDisposed) return;
        if (!results.Visible) results.Show(this);
        results.WindowState = FormWindowState.Normal;
        results.Activate();
    }

    void CancelSearch(bool keepWindow = false)
    {
        activeSearch?.Cancel();
        activeSearch?.Dispose();
        activeSearch = null;
        toast?.Close(); toast = null;
        if (!keepWindow)
        {
            results?.Dispose();
            results = null;
            showResults.Enabled = false;
        }
    }
    CancellationToken BeginSearch(bool keepWindow = false)
    {
        CancelSearch(keepWindow);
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

    async void Search(Receipt receipt, int[]? enabled = null, bool refine = false)
    {
        var token = BeginSearch(refine);
        var inbox = Current;
        var cursor = Cursor.Position;
        var item = receipt.Item;
        var league = marketLeague.Text;
        bool Fresh() => !closing && AutoLookup.Current(receipt, inbox, token);
        if (!Fresh()) return;
        if (marketLeague.SelectedIndex < 0)
        {
            Present("Scegli una lega in OrbScope per avviare la ricerca.", cursor);
            return;
        }
        notice.Text = $"Ricerca: {item.Label}…";
        Query? query = null;
        try
        {
            if (!refine && AutoLookup.Route(item) == LookupKind.Market)
            {
                string? price = null;
                try { price = await prices.Exact(item.Name, league, token); }
                catch (Exception) when (!token.IsCancellationRequested) { }
                if (!Fresh()) return;
                if (price != null) { Present(price,cursor); return; }
            }
            query = await engine.Parse(item,league,enabled,token);
            if (!Fresh()) return;
            if (query.Error != null) throw new TradeError(query.Error);
            if (results == null || results.IsDisposed)
                results = new TradeWindow(item.Label, query, selected => Search(receipt, selected, true));
            showResults.Enabled = true;
            results.UpdateResults(query,null,"Cerco gli annunci in " + league + "…");
            if (ContainsFocus || relay != null && mode == GameClient.None) OpenResults();
            var found = await trade.Search(league,query,token);
            if (!Fresh()) return;
            var warning = query.Unknown == 0 ? "" : $" · {query.Unknown} modificatori non riconosciuti";
            var description = found.Offers.Length == 0
                ? (found.Total == 0 ? "Nessun annuncio. Prova a ridurre i filtri." : "Nessun prezzo disponibile nei primi annunci.")
                : $"{found.Offers.Length} annunci con prezzo su {found.Total} risultati in {league}.";
            if (!results.IsDisposed) results.UpdateResults(query,found,description + warning);
            string message = found.Offers.FirstOrDefault() is { } first
                ? $"Primo annuncio: {first.Amount:0.########} {first.Currency} · {found.Total} risultati\n{item.Name} · {league}"
                : description;
            Present(message + warning, cursor);
        }
        catch (Exception ex)
        {
            if (!Fresh()) return;
            var message = ex is TradeError error ? error.Message :
                "Ricerca non disponibile. Controlla rete e lega, poi riprova.";
            if (query != null && results is { IsDisposed:false }) results.UpdateResults(query,null,message);
            Present(message,cursor);
        }
    }

    void StopAutomatic()
    {
        gameTimer.Stop();
        UnregisterShortcut();
        CancelSearch();
        gameTimer.Dispose();
        prices.Dispose();
        trade.Dispose();
        engine.Dispose();
    }
}
