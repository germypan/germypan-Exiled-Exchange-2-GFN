using System.Runtime.InteropServices;

namespace Gfn;

internal sealed partial class BridgeWindow
{
    readonly CheckBox automatic = new();
    readonly ComboBox marketLeague = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly QuickPrices prices = new();
    readonly System.Windows.Forms.Timer gameTimer = new() { Interval = 45 };
    readonly Label shortcutStatus = new() {TextAlign=ContentAlignment.MiddleLeft};
    CancellationTokenSource? activeSearch;
    PriceToast? toast;
    IntPtr game;
    GameClient mode;
    uint sequence;
    bool itemsRegistered, currencyRegistered, copying, itemsDown, currencyDown, scanning;
    ScanTarget copyTarget;
    long lastItemTrigger, lastCurrencyTrigger;
    long copyTime;
    long lastAttempt, lastDetection;
    bool loadingLeagues;

    void InitAutomatic()
    {
        automatic.CheckedChanged += (_, _) =>
        {
            if (!applying && !SavePreferences(preferences with {Shortcut=automatic.Checked}))
            {
                applying=true;
                automatic.Checked=preferences.Shortcut;
                applying=false;
                notice.Text="Could not save your preference.";
                return;
            }
            if (automatic.Checked)
            {
                gameTimer.Start();
                shortcutStatus.Text = ShortcutHint();
            }
            else
            {
                gameTimer.Stop();
                copying = false;
                copyTime++;
                UnregisterShortcut();
                game = IntPtr.Zero;
                mode = GameClient.None;
                CancelSearch();
                shortcutStatus.Text = "In-game shortcut disabled.";
            }
        };
        gameTimer.Tick += (_, _) => MonitorGame();
        marketLeague.SelectedIndexChanged += (_, _) =>
        {
            if (selfTest) return;
            if (marketLeague.SelectedIndex >= 0 && marketLeague.Text != preferences.League &&
                !SavePreferences(preferences with {League=marketLeague.Text}))
                notice.Text = "Could not save the selected league.";
            if (displayed is { } receipt)
                Search(receipt);
            else if (displayed == null) CancelSearch();
        };
        marketLeague.DropDown += async (_, _) => await LoadLeagues();
        Shown += async (_, _) => { if (!selfTest) await LoadLeagues(); };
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
            if (names.Length > 0)
            {
                var index = Array.IndexOf(names, preferences.League);
                if (index < 0) index = Array.FindIndex(names,n=>!n.Contains("Hardcore",StringComparison.OrdinalIgnoreCase) && !n.StartsWith("HC ",StringComparison.OrdinalIgnoreCase) && n!="Standard");
                marketLeague.SelectedIndex = Math.Max(0,index);
            }
            if (names.Length == 0) shortcutStatus.Text = "No leagues available. Reopen the league list to retry.";
        }
        catch (Exception) when (!closing) { shortcutStatus.Text = "Could not load leagues. Reopen the league list to retry."; }
        catch (Exception) when (closing) { }
        finally { loadingLeagues = false; }
    }

    string ShortcutHint() => $"Items: {preferences.Hotkey}   ·   Currency: {preferences.CurrencyHotkey}";
    string Hotkey(ScanTarget target) => target == ScanTarget.Currency ? preferences.CurrencyHotkey : preferences.Hotkey;
    bool Registered(ScanTarget target) => target == ScanTarget.Currency ? currencyRegistered : itemsRegistered;
    void WrongTarget(ScanTarget target, Point cursor)
    {
        var other = target == ScanTarget.Currency ? ScanTarget.Items : ScanTarget.Currency;
        var text = other == ScanTarget.Items ? "items" : "currency";
        SetOcrState("Use " + (other == ScanTarget.Items ? preferences.Key : preferences.CurrencyKey),Skin.Accent);
        Present($"Use {Hotkey(other)} for {text}.",cursor);
    }

    void UnregisterShortcut()
    {
        if (itemsRegistered && IsHandleCreated) GameInput.Release(Handle,GameInput.ItemShortcut);
        if (currencyRegistered && IsHandleCreated) GameInput.Release(Handle,GameInput.CurrencyShortcut);
        itemsRegistered = currencyRegistered = itemsDown = currencyDown = false;
    }

    void MonitorGame()
    {
        if (closing || !automatic.Checked) return;
        var active = GameInput.Active;
        var latest = copying ? GameInput.GetClipboardSequenceNumber() : 0;
        if (active != game || (mode == GameClient.None && Environment.TickCount64-lastDetection >= 1500))
        {
            if (active != game && copying) { copying = false; copyTime++; }
            lastDetection = Environment.TickCount64;
            if (results is {Visible:true} && active != results.Handle && active != Handle)
                results.Hide();
            UnregisterShortcut();
            game = active;
            mode = GameInput.Identify(active,preferences.BrowserOcr);
            if (mode == GameClient.None && preferences.ExtraOcrWindows && active!=IntPtr.Zero &&
                GameInput.Owner(active)!=(uint)Environment.ProcessId)
                mode = GameClient.Other;
            lastAttempt = 0;
            gameTimer.Interval = mode == GameClient.Cloud ? 45 : 180;
            UpdateBar();
        }
        if (mode == GameClient.None)
        {
            if (active!=Handle && !loadingLeagues && !scanning)
                shortcutStatus.Text = "No game detected. Use OCR · 3 s or enable OCR in other windows in Settings.";
            return;
        }
        if ((!itemsRegistered || !currencyRegistered) && Environment.TickCount64 - lastAttempt >= 1500)
        {
            lastAttempt = Environment.TickCount64;
            if (!itemsRegistered) itemsRegistered = GameInput.Register(Handle,GameInput.ItemShortcut,preferences.Key[0]);
            if (!currencyRegistered) currencyRegistered = GameInput.Register(Handle,GameInput.CurrencyShortcut,preferences.CurrencyKey[0]);
            UpdateBar();
            var client = mode switch { GameClient.Local => "PoE2", GameClient.Browser => "Browser OCR",
                GameClient.Cloud => "GeForce NOW", _ => "OCR" };
            shortcutStatus.Text = $"{client} · {ShortcutHint()}" +
                (itemsRegistered ? "" : " · Items busy") + (currencyRegistered ? "" : " · Currency busy");
        }
        if (mode==GameClient.Cloud && active==GameInput.Active)
        {
            // Some stream windows accept RegisterHotKey but do not deliver WM_HOTKEY.
            bool items = itemsRegistered && GameInput.CloudChord(preferences.Key[0]);
            bool currency = currencyRegistered && GameInput.CloudChord(preferences.CurrencyKey[0]);
            if (items && !itemsDown) Shortcut(ScanTarget.Items);
            if (currency && !currencyDown) Shortcut(ScanTarget.Currency);
            itemsDown = items;
            currencyDown = currency;
        }
        if (!copying || !AutoLookup.IsFresh(sequence, latest)) return;
        if (mode == GameClient.Local && GameInput.Active == active &&
            GameInput.Owner(GameInput.GetClipboardOwner()) == GameInput.Owner(active))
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
                    if (!AutoLookup.Matches(copyTarget,item))
                    {
                        WrongTarget(copyTarget,Cursor.Position);
                        return;
                    }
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
        if (m.Msg == 0x0312 && automatic.Checked && !closing)
        {
            var target = GameInput.Target(m.WParam.ToInt32(), (int)((m.LParam.ToInt64() >> 16) & 0xffff),
                preferences,itemsRegistered,currencyRegistered);
            if (target != ScanTarget.Any) Shortcut(target);
        }
        base.WndProc(ref m);
    }

    async void Shortcut(ScanTarget target)
    {
        if (!ocrButton.Enabled || copying || scanning) return;
        if (game != GameInput.Active) MonitorGame();
        if (!Registered(target) || game != GameInput.Active || mode == GameClient.None) return;
        var key = target == ScanTarget.Currency ? preferences.CurrencyKey[0] : preferences.Key[0];
        var window = game;
        var cursor = Cursor.Position;
        if (mode != GameClient.Local)
        {
            var last = target == ScanTarget.Items ? lastItemTrigger : lastCurrencyTrigger;
            if (last != 0 && Environment.TickCount64-last < 350) return;
            if (target == ScanTarget.Items) lastItemTrigger=Environment.TickCount64;
            else lastCurrencyTrigger=Environment.TickCount64;
            await ScanTooltip(window,target: target);
            return;
        }
        copyTarget = target;
        copying = true;
        var stamp = ++copyTime;
        try
        {
            for (int i = 0; i < 100 && !GameInput.Ready(key); i++) await Task.Delay(20);
            if (closing || !automatic.Checked || game != window || !copying || stamp != copyTime) return;
            CancelSearch();
            Current.Clear(); RefreshItem();
            sequence = GameInput.GetClipboardSequenceNumber();
            if (!GameInput.CopyOnce(window,key)) { Present($"Could not read the item. Try {Hotkey(target)} again.", cursor); return; }
            for (int i = 0; i < 32 && copying && !closing && automatic.Checked && stamp == copyTime; i++)
            {
                await Task.Delay(45);
                MonitorGame();
            }
            if (copying && !closing && automatic.Checked && stamp == copyTime)
                Present($"No match. Hover over the tooltip and press {Hotkey(target)} again.", cursor);
        }
        finally { if (stamp == copyTime) copying = false; }
    }

    async Task ScanTooltip(IntPtr? gameWindow, bool fromBar = false, ScanTarget target = ScanTarget.Any)
    {
        if (closing || copying || !ocrButton.Enabled || scanning) return;
        scanning=true;
        bool manualScan = gameWindow == null;
        var cursor = Cursor.Position;
        Current.Clear(); RefreshItem();
        var token = BeginSearch();
        var league = marketLeague.Text;
        bool Active() => !closing && !token.IsCancellationRequested && league == marketLeague.Text &&
            (manualScan || GameInput.Active == gameWindow);
        bool read = false;
        bool onPrimary = true;
        ocrButton.Enabled = false;
        // The main window can contain the previous item or price. Do not OCR it,
        // even when a shortcut is fired from the browser with the window pinned.
        bool minimize = Visible && WindowState != FormWindowState.Minimized &&
            (manualScan || Screen.PrimaryScreen is { } primary && Bounds.IntersectsWith(primary.Bounds));
        if (minimize) WindowState = FormWindowState.Minimized;
        notice.Text = "Reading tooltip on the primary monitor…";
        var reading = target == ScanTarget.Currency ? "Currency OCR" : target == ScanTarget.Items ? "Item OCR" : "Reading OCR";
        SetOcrState(manualScan ? "OCR in 3 s" : reading,Skin.Accent,true);
        try
        {
            await Task.Delay(manualScan ? 3000 : minimize ? 220 : 90,token);
            if (!Active()) return;
            var bounds = IconWindow.PrimaryBounds;
            if (manualScan) cursor = Cursor.Position;
            onPrimary = bounds.Contains(cursor);
            SetOcrState(reading,Skin.Accent,true);
            using var frame = await CaptureScreen(bounds,token);
            if (!Active()) return;
            if (await Task.Run(()=>Icons.ScreenReader.IsBlank(frame),token))
            {
                if (!Active()) return;
                SetOcrState("Blank capture",Color.OrangeRed);
                Present("Blank screen capture. Use borderless mode on the primary monitor.",bounds.Location);
                return;
            }
            var query = await engine.ReadPrimary(frame,cursor.X-bounds.X,cursor.Y-bounds.Y,league,token,target);
            if (!Active()) return;
            if (query.WrongTarget)
            {
                WrongTarget(target,cursor);
                return;
            }
            if (query.ScreenText != null && Item.Parse(query.ScreenText) is { } item)
            {
                if (!AutoLookup.Matches(target,item))
                {
                    WrongTarget(target,cursor);
                    return;
                }
                read = true;
                SetOcrState(query.Ocr ?? "OCR matched", Color.FromArgb(128,197,143));
                Current.Add(item with { FromScreen=true });
                RefreshItem(query);
                return;
            }
            if (query.Ambiguous)
            {
                SetOcrState("Multiple items",Skin.Accent);
                Present("Multiple items. Point at one tooltip and retry.",onPrimary ? cursor : bounds.Location);
                return;
            }
            SetOcrState("No OCR match",Skin.Accent);
            string? fallback=null;
            // Only the generic manual command can quote an icon of unknown class.
            if (target == ScanTarget.Any && preferences.IconFallback && onPrimary && league.Length>0)
            {
                try { fallback=await prices.IconPrice(frame,bounds,cursor,league,token); }
                catch (Exception) when (!token.IsCancellationRequested)
                {
                    if (Active()) notice.Text = "No text match. Icon prices unavailable.";
                }
            }
            if (!Active()) return;
            read = fallback != null;
            SetOcrState(read ? "Icon only" : "No OCR match", Skin.Accent);
            Present(fallback ?? (onPrimary ? "No tooltip detected. Hover over the name in English and retry." :
                "OCR only reads the primary monitor. Move PoE2 there and retry."),onPrimary ? cursor : bounds.Location);
        }
        catch (Exception) when (token.IsCancellationRequested || closing) { }
        catch (Exception)
        {
            if (Active())
            {
                SetOcrState("OCR failed", Color.OrangeRed);
                Present("OCR failed. Check the primary monitor and try borderless mode.",cursor);
            }
        }
        finally
        {
            scanning=false;
            if (!closing) ocrButton.Enabled = true;
            if (!closing && !token.IsCancellationRequested && stateUntil==long.MaxValue)
                SetOcrState("Scan interrupted",Skin.Accent);
            if (!closing && minimize && !fromBar && (!read || league.Length==0) && manualScan)
                WindowState = FormWindowState.Normal;
        }
    }

    readonly Trade trade = new();
    readonly Engine engine = new();
    TradeWindow? results;
    void OpenResults()
    {
        if (results == null || results.IsDisposed) return;
        if (!results.Visible) results.Show();
        results.WindowState = FormWindowState.Normal;
        results.Activate();
    }

    void CancelSearch(bool keepWindow = false)
    {
        if (stateUntil==long.MaxValue) SetOcrState(null,Color.Empty);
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
            toast = new PriceToast(message, cursor, preferences, BarBounds);
            toast.Show();
        }
    }

    async void Search(Receipt receipt, FilterEdit[]? edits = null, bool refine = false, Query? prepared = null)
    {
        var token = BeginSearch(refine);
        var inbox = Current;
        var cursor = Cursor.Position;
        var item = receipt.Item;
        if (item.FromScreen && Screen.PrimaryScreen is { } primary && !primary.Bounds.Contains(cursor))
            cursor = primary.Bounds.Location;
        var league = marketLeague.Text;
        bool Fresh() => !closing && AutoLookup.Current(receipt, inbox, token);
        if (!Fresh()) return;
        Query? query = prepared;
        var market = !refine && AutoLookup.Route(item) == LookupKind.Market;
        var automaticOverlay = item.FromScreen || (mode == GameClient.Local && !ContainsFocus);
        void ShowPanel()
        {
            showResults.Enabled = true;
            if (results is not {IsDisposed:false, Visible:false}) return;
            if (!automaticOverlay && (ContainsFocus || relay != null && mode == GameClient.None))
                OpenResults();
            else if (preferences.FullResults)
                results.ShowOverlay(cursor,BarBounds);
        }
        try
        {
            if (market)
            {
                // Show the item immediately, not just a transient toast after the network request.
                var estimateQuery = new Query(default,[],null,0);
                results = new TradeWindow(item.Label,estimateQuery,_=>{});
                results.Restyle(preferences);
                results.UpdateEstimate(marketLeague.SelectedIndex < 0 ? "Select a league in OrbScope." : "Looking up " + league + "…");
                ShowPanel();
            }
            if (marketLeague.SelectedIndex < 0)
            {
                Present("Select a league in OrbScope.", cursor, results is not {Visible:true});
                return;
            }
            notice.Text = $"Searching: {item.Label}…";
            if (market)
            {
                string? price = null;
                try { price = await prices.Exact(item.Name, league, token); }
                catch (Exception) when (!token.IsCancellationRequested) { }
                if (!Fresh()) return;
                if (price != null)
                {
                    if (results is {IsDisposed:false}) results.UpdateEstimate(price);
                    Present(price,cursor,results is not {Visible:true});
                    return;
                }
                // No exact estimate: use the normal trade search, not an empty estimate panel.
                results?.Dispose();
                results = null;
                showResults.Enabled = false;
            }
            query ??= await engine.Parse(item,league,edits,token);
            if (!Fresh()) return;
            if (query.Error != null) throw new TradeError(query.Error.Replace("Ctrl+Alt+D",preferences.Hotkey));
            if (results == null || results.IsDisposed)
                results = new TradeWindow(item.Label, query, selected => Search(receipt, selected, true));
            results.Restyle(preferences);
            results.UpdateResults(query,null,"Looking up listings in " + league + "…");
            ShowPanel();
            var found = await trade.Search(league,query,token);
            if (!Fresh()) return;
            var similar = AutoLookup.SimilarFor(query,found,refine,results.IsDisposed || results.HasEdits);
            if (similar != null)
            {
                query = similar;
                results.UpdateResults(query,null,"No exact matches. Searching similar items by total DPS…");
                found = await trade.Search(league,query,token);
                if (!Fresh()) return;
            }
            var warning = query.Unknown == 0 ? "" : $" · {query.Unknown} unrecognized lines";
            if (item.FromScreen) warning += query.ApsCorrected ? " · OCR: APS corrected" : " · OCR";
            var description = found.Offers.Length == 0
                ? (found.Total == 0 ? "No listings. Try fewer filters." : "No prices in the first listings.")
                : $"{found.Offers.Length} priced listings out of {found.Total} results in {league}.";
            if (similar != null) description = "Similar items · " + description;
            if (!results.IsDisposed) results.UpdateResults(query,found,description + warning);
            string message = found.Offers.FirstOrDefault() is { } first
                ? $"{(similar != null ? "Similar items · " : "")}First listing: {first.Amount:0.########} {first.Currency} · {found.Total} results\n{item.Name} · {league}"
                : description;
            Present(message + warning, cursor, results.IsDisposed || !results.Visible);
        }
        catch (Exception ex)
        {
            if (!Fresh()) return;
            var message = ex is TradeError error ? error.Message :
                "Search unavailable. Check your connection and league.";
            if (query != null && results is { IsDisposed:false }) results.UpdateResults(query,null,message);
            Present(message,cursor, results is not {Visible:true});
        }
    }

    void StopAutomatic()
    {
        bar?.Dispose();
        gameTimer.Stop();
        UnregisterShortcut();
        CancelSearch();
        gameTimer.Dispose();
        prices.Dispose();
        trade.Dispose();
        engine.Dispose();
    }
}
