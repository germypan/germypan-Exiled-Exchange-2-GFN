using System.Runtime.InteropServices;

namespace Gfn;

internal sealed partial class BridgeWindow
{
    readonly CheckBox automatic = new();
    readonly ComboBox marketLeague = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly QuickPrices prices = new();
    readonly System.Windows.Forms.Timer gameTimer = new() { Interval = 45 };
    readonly System.Windows.Forms.Timer unitTimer = new() { Interval = 35 };
    readonly Label shortcutStatus = new() {TextAlign=ContentAlignment.MiddleLeft};
    CancellationTokenSource? activeSearch;
    PriceToast? toast;
    IntPtr game;
    GameClient mode;
    uint sequence;
    string copyStatus = "No copy";
    bool itemsRegistered, currencyRegistered, copying, itemsDown, currencyDown, scanning;
    ScanTarget copyTarget;
    long lastItemTrigger, lastCurrencyTrigger;
    long copyTime;
    long lastAttempt, lastDetection;
    bool loadingLeagues;

    void RefreshCurrencyArt()
    {
        if (closing || selfTest) return;
        CurrencyArt.Configure(preferences.CurrencyIcons);
        foreach(Form f in Application.OpenForms) f.Invalidate(true);
    }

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
                unitDown=GameInput.UnitPressed();
                unitTimer.Start();
                shortcutStatus.Text = ShortcutHint();
            }
            else
            {
                gameTimer.Stop();
                unitTimer.Stop();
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
        unitTimer.Tick+=(_,_)=>{
            bool down=GameInput.UnitPressed();
            if(down && !unitDown && chart==null && !closing && automatic.Checked)
                CycleInventoryUnit();
            unitDown=down;
        };
        marketLeague.SelectedIndexChanged += (_, _) =>
        {
            if (selfTest) return;
            if (marketLeague.SelectedIndex >= 0 && marketLeague.Text != preferences.League &&
                !SavePreferences(preferences with {League=marketLeague.Text}))
                notice.Text = "Could not save the selected league.";
            RefreshCurrencyArt();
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

    bool localClient;
    Keys Binding(ScanTarget target) => GameInput.Binding(preferences,target,localClient);
    string ShortcutHint() => $"Items: {Hotkey(ScanTarget.Items)}   ·   Currency: {Hotkey(ScanTarget.Currency)}";
    string Hotkey(ScanTarget target) => localClient ? Preferences.LocalLabel(target==ScanTarget.Currency ? preferences.LocalCurrencyKey : preferences.LocalItemKey,target==ScanTarget.Currency) : target == ScanTarget.Currency ? preferences.CurrencyHotkey : preferences.Hotkey;
    bool Registered(ScanTarget target) => target == ScanTarget.Currency ? currencyRegistered : itemsRegistered;
    void WrongTarget(ScanTarget target, Point cursor)
    {
        var other = target == ScanTarget.Currency ? ScanTarget.Items : ScanTarget.Currency;
        var text = other == ScanTarget.Items ? "items" : "currency";
        SetOcrState("Use " + Binding(other).ToString(),Skin.Accent);
        Present($"Use {Hotkey(other)} for {text}.",cursor);
    }

    const int UnitKey = 857;
    [DllImport("user32.dll", EntryPoint="RegisterHotKey")]
    static extern bool RegisterUnitKey(IntPtr hwnd, int id, uint modifiers, uint key);
    PriceLayer? inventory;
    bool unitRegistered, unitDown, probingInventory;
    long lastUnitTrigger;

    static string NextUnit(string current)
    {
        var units = Icons.Market.Units;
        return units[(Array.IndexOf(units,current)+1) % units.Length];
    }

    Dictionary<string,string>? nativePrices;
    Action<string>? renderQuote;
    bool QuoteVisible => nativePrices!=null && (results is {Visible:true,IsDisposed:false} || toast is {Visible:true,IsDisposed:false});
    void BindQuotes(Dictionary<string,string> values,Action<string> render)
    {
        nativePrices=values;
        renderQuote=render;
        void Sync()
        {
            if(nativePrices!=values) return;
            if(!closing && automatic.Checked && QuoteVisible && values.Count>1 &&
                (game==GameInput.Active || OverlayActive(GameInput.Active))) BindUnit();
            else ReleaseUnit();
        }
        if(results!=null) results.VisibleChanged+=(_,_)=>Sync();
        if(toast is {IsDisposed:false}) toast.VisibleChanged+=(_,_)=>Sync();
        Sync();
    }

    static string NextQuote(string current,IReadOnlyDictionary<string,string> values)
    {
        var next=current;
        foreach(var _ in Icons.Market.Units)
        {
            next=NextUnit(next);
            if(values.ContainsKey(next)) return next;
        }
        return current;
    }
    void ReleaseUnit()
    {
        if (unitRegistered && IsHandleCreated) GameInput.Release(Handle,UnitKey);
        unitRegistered=false;
    }

    void BindUnit()
    {
        bool shared=iconWindow is { IsDisposed:false, OwnsUnitKey:true };
        if (!unitRegistered && !shared) unitRegistered=RegisterUnitKey(Handle,UnitKey,0x4000,(uint)Keys.F6);
        SetOcrState(shared || unitRegistered ? "Currency prices" : "F6 busy",Skin.Gold,true);
    }

    bool OverlayActive(IntPtr active) => active!=IntPtr.Zero &&
        (results is {IsDisposed:false,Visible:true,IsHandleCreated:true} && active==results.Handle ||
         inventory is {IsDisposed:false,Visible:true,IsHandleCreated:true} && active==inventory.Handle);

    bool CycleInventoryUnit()
    {
        bool stack=QuoteVisible && inventory is not {Visible:true};
        if (closing || !automatic.Checked) return false;
        if (chart!=null) return true;
        // GFN can deliver both the registered hotkey and the polled key.
        if (Environment.TickCount64-lastUnitTrigger < 220) return true;
        lastUnitTrigger = Environment.TickCount64;
        prices.Unit = stack ? NextQuote(prices.Unit,nativePrices!) : NextUnit(prices.Unit);
        if (stack)
        {
            if(!nativePrices!.TryGetValue(prices.Unit,out var line)) return false;
            renderQuote?.Invoke(prices.Unit);
            notice.Text=line;
            if(toast is {Visible:true,IsDisposed:false}) toast.UpdatePrice(line);
        }
        else if(inventory is {Visible:true,IsDisposed:false}) inventory.UpdateUnit(prices.Unit);
        var saved = selfTest || SavePreferences(preferences with {Unit=Array.IndexOf(Icons.Market.Units,prices.Unit)});
        if(iconWindow is {IsDisposed:false}) iconWindow.Restyle(preferences.Unit);
        if(!saved) SetOcrState("Not saved",Skin.Gold);
        else if(stack || inventory is {Visible:true}) SetOcrState("Currency prices",Skin.Gold,true);
        else
        {
            if(!scanning && !probingInventory && !copying) notice.Text="Currency · "+Icons.Market.Label(prices.Unit);
            UpdateBar();
        }
        return true;
    }

    void ShowInventory(Rectangle bounds, Icons.Hit[] hits, bool listings=false)
    {
        inventory = new PriceLayer(bounds,hits,prices.Unit,listings) { GameWindow=OverlayGame };
        inventory.FormClosed += (_,_) =>
        {
            inventory = null;
            ReleaseUnit();
            SetOcrState(null,Color.Empty);
        };
        inventory.Show();
        OverlayInput.FocusPanel(inventory,OverlayGame);
        BindUnit();
    }

    static bool IsKeyTitle(string name) =>
        name.EndsWith(" Fragment",StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith(" Key",StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Reliquary Key:",StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith(" Fate",StringComparison.OrdinalIgnoreCase);

    async Task<bool> TryInventory(IntPtr window,bool native=false)
    {
        if (marketLeague.SelectedIndex < 0) return false;
        var league = marketLeague.Text;
        var token = BeginSearch();
        bool Active() => !closing && !token.IsCancellationRequested && automatic.Checked &&
            game == window && GameInput.Active == window && marketLeague.Text == league;
        probingInventory = scanning = true;
        ocrButton.Enabled = false;
        try
        {
            SetOcrState("Scanning grid",Skin.Gold,true);
            var bounds = IconWindow.PrimaryBounds;
            using var frame = await CaptureScreen(bounds,token);
            if (!Active()) return true;
            // The native recipe panel may not provide clipboard text either.
            {
                ScreenLine[] rows;
                try { rows = await Task.Run(()=>MaxOverlayOcr.Read(frame,token),token); }
                catch (Exception) when (!token.IsCancellationRequested) { rows = []; }
                if (!Active()) return true;
                // Prefer a named key or fragment tooltip to an ambiguous grid icon.
                if (rows.Any(r=>r.Text.Trim().Equals("Rune",StringComparison.OrdinalIgnoreCase) ||
                    (!native && (IsKeyTitle(r.Text) || TradeCatalog.Commodities.Contains(r.Text.Trim())))))
                {
                    var exact=await engine.ReadPositions(rows,league,token,Cursor.Position.X-bounds.X,
                        Cursor.Position.Y-bounds.Y,ScanTarget.Currency);
                    if (!Active()) return true;
                    if (exact.ScreenText!=null && Item.Parse(exact.ScreenText) is {IsCommodity:true} key && (!native || TradeCatalog.Runes.Contains(key.Name)))
                    {
                        Current.Clear();
                        Current.Add(key with {FromScreen=true});
                        SetOcrState("Tooltip matched",Skin.Gold);
                        RefreshItem(exact);
                        return true;
                    }
                }
                var offers = mode == GameClient.Browser ? AskingPrice.Read(rows) : Array.Empty<AskingPrice>();
                if (offers.Length > 0)
                {
                    SetOcrState("Converting",Skin.Gold,true);
                    Icons.Hit[] labels;
                    try { labels = await prices.Listings(offers,league,bounds.Size,token); }
                    catch (Exception) when (!token.IsCancellationRequested) { labels = []; }
                    if (!Active()) return true;
                    if (labels.Length > 0) ShowInventory(bounds,labels,true);
                    else
                    {
                        SetOcrState("No rates",Skin.Accent);
                        Present("No exchange rates for these listings. Check the league.",Cursor.Position);
                    }
                    return true;
                }
            }
            if ((await Task.Run(()=>Icons.Scanner.Scan(frame,[],token),token)).Grids == 0)
                return !Active();
            if (!Active()) return true;
            SetOcrState("Loading icons",Skin.Gold,true);
            var hits = await prices.Inventory(frame,league,token);
            if (!Active()) return true;
            if (hits.Length == 0) return false;
            SetOcrState("Reading stacks",Skin.Gold,true);
            hits=await Task.Run(()=>StackReader.Read(frame,hits,token),token);
            if (!Active()) return true;
            ShowInventory(bounds,hits);
            return true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return true; }
        catch (Exception)
        {
            if (!native && Active()) Present("Icon prices unavailable. Trying the tooltip.",Cursor.Position);
            return !Active();
        }
        finally
        {
            probingInventory = scanning = false;
            if (!closing) ocrButton.Enabled = true;
            if (!closing && inventory == null && stateUntil == long.MaxValue) SetOcrState(null,Color.Empty);
        }
    }

    OverlayInput? nativeInput;
    void UnregisterShortcut()
    {
        nativeInput?.Dispose();
        nativeInput=null;
        inventory?.Close();
        if (nativePrices!=null) ReleaseUnit();
        if (probingInventory) activeSearch?.Cancel();
        if (itemsRegistered && IsHandleCreated) GameInput.Release(Handle,GameInput.ItemShortcut);
        if (currencyRegistered && IsHandleCreated) GameInput.Release(Handle,GameInput.CurrencyShortcut);
        localClient = false;
        itemsRegistered = currencyRegistered = itemsDown = currencyDown = false;
    }

    void MonitorGame()
    {
        if (closing || !automatic.Checked || chart!=null) return;
        var active = GameInput.Active;
        // Keep the game association and F6 while our own overlay owns input.
        if(OverlayActive(active)) return;
        var latest = copying ? GameInput.GetClipboardSequenceNumber() : 0;
        if (active != game || (mode == GameClient.None && Environment.TickCount64-lastDetection >= 1500))
        {
            if (active != game && copying) { copying = false; copyTime++; }
            lastDetection = Environment.TickCount64;
            if (results is {Visible:true,Enabled:true} && active != results.Handle && active != Handle && GameInput.Owner(active)!=(uint)Environment.ProcessId)
                results.Hide();
            UnregisterShortcut();
            game = active;
            var detected = GameInput.Identify(active,true);
            localClient = detected == GameClient.Local;
            mode = detected switch
            {
                GameClient.Cloud when !preferences.CloudOcr => GameClient.None,
                GameClient.Browser when !preferences.BrowserOcr => GameClient.None,
                GameClient.Local when preferences.LocalOcr => GameClient.Other,
                _ => detected
            };
            if (detected == GameClient.None && preferences.ExtraOcrWindows && active!=IntPtr.Zero &&
                GameInput.Owner(active)!=(uint)Environment.ProcessId)
                mode = GameClient.Other;
            lastAttempt = 0;
            gameTimer.Interval = localClient || mode == GameClient.Cloud ? 45 : 180;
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
            if(localClient && nativeInput==null &&
                (Binding(ScanTarget.Items)==Keys.D || Binding(ScanTarget.Currency)==Keys.S))
            {
                nativeInput=OverlayInput.Native(this,game,Binding(ScanTarget.Items),Binding(ScanTarget.Currency),Shortcut);
                if(nativeInput.Installed)
                {
                    itemsRegistered |= Binding(ScanTarget.Items)==Keys.D;
                    currencyRegistered |= Binding(ScanTarget.Currency)==Keys.S;
                }
            }
            if (!itemsRegistered) itemsRegistered = GameInput.Register(Handle,GameInput.ItemShortcut,Binding(ScanTarget.Items),localClient);
            if (!currencyRegistered) currencyRegistered = GameInput.Register(Handle,GameInput.CurrencyShortcut,Binding(ScanTarget.Currency),localClient);
            UpdateBar();
            var client = mode switch { GameClient.Local => "PoE2", GameClient.Browser => "Browser OCR",
                GameClient.Cloud => "GeForce NOW", _ => "OCR" };
            shortcutStatus.Text = $"{client} · {ShortcutHint()}" +
                (itemsRegistered ? "" : " · Items busy") + (currencyRegistered ? "" : " · Currency busy");
        }
        if ((localClient || mode==GameClient.Cloud) && active==GameInput.Active)
        {
            bool items = itemsRegistered && !(nativeInput?.Installed==true && Binding(ScanTarget.Items)==Keys.D) && (localClient ? GameInput.Pressed(Binding(ScanTarget.Items)) : GameInput.CloudChord(preferences.Key[0]));
            bool currency = currencyRegistered && !(nativeInput?.Installed==true && Binding(ScanTarget.Currency)==Keys.S) && (localClient ? GameInput.Pressed(Binding(ScanTarget.Currency)) : GameInput.CloudChord(preferences.CurrencyKey[0]));
            if (items && !itemsDown) Shortcut(ScanTarget.Items);
            if (currency && !currencyDown) Shortcut(ScanTarget.Currency);
            itemsDown = items;
            currencyDown = currency;
        }
        if (!copying || mode!=GameClient.Local || !AutoLookup.IsFresh(sequence,latest) ||
            GameInput.Active!=active) return;

        // Keep the original sequence until a complete item arrives. A busy clipboard
        // or a format rendered on demand may become readable without another write.
        var owner=GameInput.GetClipboardOwner();
        uint? ownerPid=owner==IntPtr.Zero ? null : GameInput.Owner(owner);
        if (!AutoLookup.CanReadCopy(sequence,latest,GameInput.Owner(active),ownerPid))
        {
            copyStatus="Other clipboard";
            return;
        }
        try
        {
            if (GameInput.Active!=active || latest!=GameInput.GetClipboardSequenceNumber()) return;
            var text=Clipboard.GetText(TextDataFormat.UnicodeText);
            if (latest!=GameInput.GetClipboardSequenceNumber() || GameInput.Active!=active ||
                GameInput.GetClipboardOwner()!=owner) return;
            if (string.IsNullOrWhiteSpace(text)) { copyStatus="Empty copy"; return; }
            var item=Item.Parse(text);
            if (item==null) { copyStatus="Invalid item"; return; }
            if (!AutoLookup.Matches(copyTarget,item))
            {
                if(copyTarget==ScanTarget.Currency) { copyStatus="Other item"; return; }
                copying=false;
                WrongTarget(copyTarget,Cursor.Position);
                return;
            }
            copying=false;
            SetOcrState("Item received",Skin.Gold);
            Current.Add(item);
            RefreshItem();
        }
        catch (ExternalException) { copyStatus="Clipboard busy"; }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && automatic.Checked && !closing)
        {
            if (m.WParam.ToInt32() == UnitKey && unitRegistered)
            {
                if(chart is {ContainsFocus:true}) chart.Cycle();
                else if(chart==null) CycleInventoryUnit();
                return;
            }
            var target = GameInput.Target(m.WParam.ToInt32(), (int)((m.LParam.ToInt64() >> 16) & 0xffff),
                preferences,itemsRegistered,currencyRegistered,localClient);
            if (target != ScanTarget.Any) Shortcut(target);
        }
        base.WndProc(ref m);
    }

    async void Shortcut(ScanTarget target)
    {
        if (!ocrButton.Enabled || copying || scanning) return;
        if(OverlayActive(GameInput.Active))
        {
            if(inventory is {Visible:true}) inventory.Close();
            else results?.Hide();
            return;
        }
        if (game != GameInput.Active) { MonitorGame(); return; }
        if (!Registered(target) || game != GameInput.Active || mode == GameClient.None) return;
        var key = Binding(target);
        var window = game;
        var cursor = Cursor.Position;
        {
            var last = target == ScanTarget.Items ? lastItemTrigger : lastCurrencyTrigger;
            if (last != 0 && Environment.TickCount64-last < 350) return;
            if (target == ScanTarget.Items) lastItemTrigger=Environment.TickCount64;
            else lastCurrencyTrigger=Environment.TickCount64;
        }
        if (inventory != null)
        {
            inventory.Close();
            if (target == ScanTarget.Currency) return;
        }
        if (target == ScanTarget.Currency && mode!=GameClient.Local)
        {
            if (await TryInventory(window)) return;
            if (closing || !automatic.Checked || game!=window || GameInput.Active!=window) return;
        }
        if (mode != GameClient.Local)
        {
            await ScanTooltip(window,target: target);
            return;
        }
        copyTarget = target;
        copying = true;
        var stamp = ++copyTime;
        // A visible stash icon must never take precedence over a fresh native copy.
        bool StillActive() => !closing && automatic.Checked && stamp==copyTime &&
            game==window && GameInput.Active==window && mode==GameClient.Local;
        async Task<bool> GridFallback()
        {
            if(target!=ScanTarget.Currency) return false;
            if(closing || !automatic.Checked || stamp!=copyTime || game!=window ||
               GameInput.Active!=window || mode!=GameClient.Local) return true;
            copying=false;
            return await TryInventory(window,native:true) || closing || stamp!=copyTime ||
                   GameInput.Active!=window || game!=window || !automatic.Checked;
        }
        try
        {
            if (closing || !automatic.Checked || game != window || !copying || stamp != copyTime) return;
            sequence = GameInput.GetClipboardSequenceNumber();
            copyStatus = "No copy";
            if(sequence==0)
            {
                // No reliable baseline: never accept stale clipboard text.
                copying=false;
                CancelSearch();
                if(await GridFallback() || !StillActive()) return;
                await ScanTooltip(window,target:target);
                return;
            }
            if (!GameInput.CopyOnce(window,key))
            {
                if(await GridFallback()) return;
                SetOcrState("Input blocked",Color.OrangeRed);
                Present("Could not send Ctrl+C. Release other keys and run both apps at the same privilege level.",cursor);
                return;
            }
            CancelSearch();
            Current.Clear(); RefreshItem();
            SetOcrState(target==ScanTarget.Currency ? "Reading currency" : "Reading item",Skin.Gold);
            for (int i = 0; i < 32 && copying && !closing && automatic.Checked && stamp == copyTime; i++)
            {
                await Task.Delay(45);
                MonitorGame();
                if(copyStatus=="Other item" || (i>=5 && copyStatus=="Clipboard busy")) break;
            }
            if (copying && !closing && automatic.Checked && stamp == copyTime)
            {
                if(await GridFallback()) return;
                if(copyStatus=="Other item") { WrongTarget(target,cursor); return; }
                if(!StillActive()) return;
                if(AutoLookup.NeedsNativeOcr(target,copyStatus))
                {
                    copying=false;
                    await ScanTooltip(window,target:target);
                    return;
                }
                SetOcrState(copyStatus,Color.OrangeRed);
                var reason=copyStatus switch
                {
                    "Other clipboard"=>"Another process owns the clipboard. Check other overlays.",
                    "Invalid item"=>"The copied text was not a supported PoE2 item.",
                    "Clipboard busy"=>"Windows could not read the clipboard.",
                    "Empty copy"=>"The game returned no item text.",
                    _=>"No new clipboard data after Ctrl+C. Hover over an item and check the game copy shortcut."
                };
                Present(reason,cursor);
            }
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
            // Sample the inspect view before waiting for modifier release.
            // Keep the clean second frame as the authoritative item.
            var bounds = IconWindow.PrimaryBounds;
            bool inspect=!manualScan && target!=ScanTarget.Currency;
            if(inspect) await Task.Delay(minimize ? 160 : 50,token);
            if(!Active()) return;
            using var early=inspect ? await CaptureScreen(bounds,token) : null;
            if (!Active()) return;
            if (inspect)
            {
                var until=Environment.TickCount64+400;
                while (GameInput.InspectPressed() && Environment.TickCount64<until)
                {
                    if (!Active()) return;
                    await Task.Delay(20,token);
                }
                await Task.Delay(240,token);
            }
            else await Task.Delay(manualScan ? 3000 : minimize ? 220 : 90,token);
            if (!Active()) return;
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
            var scanStarted=Environment.TickCount64;
            var query = await engine.ReadPrimary(frame,cursor.X-bounds.X,cursor.Y-bounds.Y,league,token,target,early);
            if (!Active()) return;
            if(target!=ScanTarget.Currency && query.ScreenText!=null && ScanReview.NeedsCheck(query) &&
                !query.Ambiguous && !query.WrongTarget && Cursor.Position==cursor)
            {
                SetOcrState("Checking OCR",Skin.Accent,true);
                try
                {
                    using var budget=CancellationTokenSource.CreateLinkedTokenSource(token);
                    budget.CancelAfter(5500);
                    using var retry=await CaptureScreen(bounds,budget.Token);
                    if(!Active()) return;
                    var second=await engine.ReadPrimary(retry,cursor.X-bounds.X,cursor.Y-bounds.Y,league,budget.Token,target,early,
                        verify:true,streamed:mode==GameClient.Cloud);
                    if(ScanReview.Better(query,second)) query=second with { Ocr=second.Ocr+" · 2nd pass" };
                }
                catch(Exception) when(!token.IsCancellationRequested) { /* retain first reading */ }
                if(!Active()) return;
            }
            if (target == ScanTarget.Currency && query.Currencies is {Length: > 0} stacks)
            {
                if (marketLeague.SelectedIndex < 0) { Present("Select a league in OrbScope.",cursor); return; }
                SetOcrState("Pricing currency",Skin.Accent,true);
                Dictionary<string,(string Summary,string[][] Rows)> batches;
                try { batches = await prices.Batch(stacks,league,token); }
                catch (Exception) when (!token.IsCancellationRequested)
                {
                    if (Active()) {
                        SetOcrState("Prices unavailable",Skin.Accent);
                        Present("Currency prices unavailable. Try again.",cursor);
                    }
                    return;
                }
                if (!Active()) return;
                read = true;
                results?.Dispose();
                results = new TradeWindow($"Currency · {stacks.Length} stacks", new Query(default,[],null,0), (_,_)=>{});
                results.Restyle(preferences);
                var batch=batches[prices.Unit];
                results.ShowCurrencies(batch.Summary,batch.Rows,prices.Unit);
                showResults.Enabled = true;
                SetOcrState("Currency matched",Color.FromArgb(128,197,143));
                if (preferences.FullResults) results.ShowOverlay(cursor,BarBounds,OverlayGame);
                else Present(batch.Summary,cursor);
                var batchPanel=results;
                batchPanel.EnableChart(name=>OpenChart(batchPanel,league,name));
                BindQuotes(batches.ToDictionary(p=>p.Key,p=>p.Value.Summary),u=>{
                    if(!batchPanel.IsDisposed) batchPanel.ShowCurrencies(batches[u].Summary,batches[u].Rows,u);
                });
                return;
            }
            if(query.Remnant is { } remnant)
            {
                read=true;
                SetOcrState("Expedition",Skin.Gold);
                Present(ScanReview.Expedition(remnant),cursor);
                return;
            }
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
                query=query with { Ocr=$"{query.Ocr} · {Environment.TickCount64-scanStarted} ms" };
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
        inventory?.Close();
        if (nativePrices!=null) { nativePrices=null; renderQuote=null; ReleaseUnit(); }
        if (stateUntil==long.MaxValue) SetOcrState(null,Color.Empty);
        activeSearch?.Cancel();
        activeSearch?.Dispose();
        activeSearch = null;
        toast?.Close(); toast = null;
        if (!keepWindow)
        {
            var old=results;
            results=null;
            showResults.Enabled=false;
            old?.Dispose();
        }
    }
    CancellationToken BeginSearch(bool keepWindow = false)
    {
        CancelSearch(keepWindow);
        activeSearch = CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);
        return activeSearch.Token;
    }
    IntPtr OverlayGame => localClient || mode is GameClient.Cloud or GameClient.Browser ? game : IntPtr.Zero;
    void Present(string message, Point cursor, bool show = true)
    {
        notice.Text = message;
        toast?.Close();
        if (show && (WindowState == FormWindowState.Minimized || !ContainsFocus))
        {
            toast = new PriceToast(message, cursor, preferences, BarBounds) { GameWindow=OverlayGame };
            toast.Show();
        }
    }

    async void Search(Receipt receipt, FilterEdit[]? edits = null, bool refine = false, Query? prepared = null, SearchOptions? options = null, bool submit=false)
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
                results.ShowOverlay(cursor,BarBounds,OverlayGame);
        }
        try
        {
            if (market)
            {
                // Show the item immediately, not just a transient toast after the network request.
                var estimateQuery = new Query(default,[],null,0);
                results = new TradeWindow(item.Label,estimateQuery,(_,_)=>{});
                results.Restyle(preferences);
                results.UpdateEstimate(marketLeague.SelectedIndex < 0 ? "Select a league in OrbScope." : "Looking up " + league + "…");
                ShowPanel();
            }
            if (marketLeague.SelectedIndex < 0)
            {
                Present("Select a league in OrbScope.", cursor, results is not {Visible:true});
                return;
            }
            notice.Text = market || submit ? $"Searching: {item.Label}…" : $"Preparing filters: {item.Label}…";
            if (market)
            {
                Dictionary<string,string>? values=null;
                try
                {
                    if (mode==GameClient.Local && !item.FromScreen && item.IsCommodity)
                    {
                        using var estimateTimeout=CancellationTokenSource.CreateLinkedTokenSource(token);
                        estimateTimeout.CancelAfter(TimeSpan.FromSeconds(12));
                        values=await prices.Native(item,league,estimateTimeout.Token);
                    }
                    else values=await prices.Exact(item.Name,league,token);
                }
                catch (Exception) when (!token.IsCancellationRequested) { }
                if (!Fresh()) return;
                if (values!=null && values.TryGetValue(prices.Unit,out var price) && results is {IsDisposed:false} panel)
                {
                    panel.UpdateEstimate(price);
                    panel.EnableChart(name=>OpenChart(panel,league,name),item.Name);
                    Present(price,cursor,!panel.Visible);
                    BindQuotes(values,u=>{ if(!panel.IsDisposed) panel.UpdateEstimate(values[u]); });
                    return;
                }
                // No exact estimate: use the normal trade search, not an empty estimate panel.
                results?.Dispose();
                results = null;
                showResults.Enabled = false;
            }
            query ??= await engine.Parse(item,league,edits,token,options);
            if (!Fresh()) return;
            if (query.Error != null) throw new TradeError(query.Error.Replace("Ctrl+Alt+D",Hotkey(ScanTarget.Items)));
            if (results == null || results.IsDisposed)
            {
                results = new TradeWindow(item.Label, query, (selected,apply) => Search(receipt, selected, true, options:results?.Options,submit:apply),
                    itemOverlay: AutoLookup.Route(item) != LookupKind.Market, defaults:engine.Defaults);
                results.ItemText=item.Text;
                results.TradeLink = async (snapshot,changes,options) =>
                {
                    var selected=changes==null ? snapshot : await engine.Parse(item,league,changes,cancel.Token,options);
                    var fallback=Trade.FilterLink(league,selected);
                    try { return (await engine.BuildTradeView(league,selected,null,cancel.Token)).Url; }
                    catch(Exception) when(!closing) { return fallback; }
                };
                results.PanelResized += size =>
                {
                    if (!SavePreferences(preferences with { ItemPanel=size }))
                        notice.Text="Could not save the item window size.";
                };
            }
            results.Restyle(preferences);
            results.BindMarket(trade,token);
            // Parsing, changing presets and resetting filters must never submit a Trade query.
            const string previewHint="Review the item and press Apply filters to search.";
            results.UpdateResults(query,null,submit ? "Looking up listings in " + league + "…" : previewHint);
            ShowPanel();
            if (!submit)
            {
                Present(results.Visible ? previewHint : "Open Results and press Apply filters to search.",cursor,!results.Visible);
                return;
            }
            var panelForSearch=results;
            var found = await trade.Search(league,query,token,seconds=>{
                if(Fresh() && panelForSearch==results) notice.Text=panelForSearch.MarketWait(seconds,trade.ServerLimited,trade.WaitSource);
            });
            if (!Fresh()) return;
            if(found.Total==0 && !market && !query.CatalogOnly)
            {
                var tried=0;
                foreach(var step in PriceSearch.Broaden(query))
                {
                    if(!Fresh() || !panelForSearch.CanBroaden || trade.WaitSeconds()>0) break;
                    panelForSearch.ProgressiveStatus($"No exact listings · checking similar items ({++tried}/2)");
                    await Task.Delay(750,token);
                    if(!Fresh() || !panelForSearch.CanBroaden || trade.WaitSeconds()>0) break;
                    var wider=await trade.Search(league,step.Query,token);
                    if(!Fresh()) return;
                    if(!panelForSearch.CanBroaden) break;
                    if(wider.Total==0) continue;
                    query=step.Query;
                    found=wider with {Relaxed=step.Reason};
                    break;
                }
            }
            try
            {
                var view=await engine.BuildTradeView(league,query,found,token);
                found=found with {PageUrl=view.Url,RelativeDates=view.Listed};
            }
            catch(Exception) when(!token.IsCancellationRequested) { /* Keep the original API listing on engine failure. */ }
            if (!Fresh()) return;
            var warning = query.Unknown == 0 ? "" : $" · {query.Unknown} unrecognized lines";
            if (item.FromScreen) warning += query.ApsCorrected ? " · OCR: APS corrected" : " · OCR";
            if (query.CatalogOnly) warning += " · Catalog title only";
            var description = found.Offers.Length == 0
                ? (found.Total == 0 ? "No listings. Try fewer filters." : "No prices in the first listings.")
                : $"{found.Offers.Length} priced listings out of {found.Total} results in {league}.";
            if (query.Listing == "securable") description = "Instant · " + description;
            if (!results.IsDisposed) results.UpdateResults(query,found,description + warning);
            string message = found.Offers.Length>0
                ? (found.Relaxed==null?"":"Similar · ")+$"{found.PricingText(Icons.Market.Label)} · {found.Total} results\n{item.Name} · {league}"
                : description;
            Present(message + warning, cursor, !results.Dismissed && (results.IsDisposed || !results.Visible));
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
        unitTimer.Dispose();
        prices.Dispose();
        trade.Dispose();
        engine.Dispose();
    }
}
