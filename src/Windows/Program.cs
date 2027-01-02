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
            try
            {
                using var form = new BridgeWindow();
                form.SelfTest();
            }
            catch (Exception ex)
            {
                if (Environment.GetEnvironmentVariable("ORB_PREVIEWS") is { } path)
                    File.WriteAllText(Path.Combine(path,"test-error.txt"),ex.ToString());
                throw;
            }
            return;
        }
        bool waiting=args is ["--wait-game"] or ["--wait-next"] or ["--resume-watch"];
        using var session=new Mutex(false,@"Local\OrbScope.Desktop",out var first);
        if (!first)
        {
            if(waiting || GameLaunch.Wake()) return;
            MessageBox.Show("OrbScope is already running. Close it before opening another copy.", "OrbScope");
            return;
        }
        bool detected=false;
        if(waiting && !GameLaunch.Wait(args[0]=="--wait-next",args[0]=="--resume-watch",out detected,out var restart))
        {
            if(restart)
            {
                session.Dispose();
                try { using var replacement=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--resume-watch"){UseShellExecute=false}); }
                catch(System.ComponentModel.Win32Exception e) { MessageBox.Show(e.Message,"OrbScope"); }
            }
            return;
        }
        if (!BridgeWindow.FirstRun()) return;
        using var window=new BridgeWindow();
        window.SessionSeen=detected;
        LocalData.Remember(window,"main");
        Application.Run(window);
        if(window.RestartTarget is not { } target)
        {
            if(!window.SystemClosing && (window.SessionEnded || GameLaunch.Enabled))
            {
                session.Dispose();
                var mode=window.SessionEnded?"--resume-watch":"--wait-next";
                try { using var watcher=Process.Start(new ProcessStartInfo(Application.ExecutablePath,mode){UseShellExecute=false}); }
                catch(System.ComponentModel.Win32Exception e) { MessageBox.Show(e.Message,"OrbScope"); }
            }
            return;
        }
        // The replacement checks this named mutex immediately at startup.
        session.Dispose();
        try
        {
            using var child=Process.Start(new ProcessStartInfo(target) {
                UseShellExecute=false, WorkingDirectory=Path.GetDirectoryName(target)!
            }) ?? throw new InvalidOperationException("The process did not start.");
        }
        catch(Exception ex)
        {
            MessageBox.Show($"Update installed. Open OrbScope manually from:\n{target}\n\n{ex.Message}","OrbScope");
        }
    }
}

internal sealed partial class BridgeWindow : Form
{
    readonly Label state = new() { Text = "No active relay." };
    readonly Label received = new() { Text = "No item yet." };
    readonly Label notice = new() { Text = "Set the game language to English." };
    readonly TextBox url = new() { ReadOnly = true, ShortcutsEnabled = false };
    readonly TextBox preview = new()
    {
        ReadOnly = true,
        Multiline = true,
        WordWrap = true,
        ScrollBars = ScrollBars.Vertical,
        ShortcutsEnabled = false
    };
    readonly Button local = new() { Text = "Local relay" };
    readonly Button steam = new() { Text = "Steam relay" };
    readonly Button stop = new() { Text = "Stop relay", Enabled = false };
    readonly Button copyLink = new() { Text = "Copy URL", Enabled = false };
    readonly Button copy = new() { Text = "Copy text", Enabled = false };
    readonly Button retry = new() { Text = "Retry", Enabled = false };
    readonly Button ocrButton = new() { Text = "OCR · 3 s", Tag=true };
    readonly Button icons = new() { Text = "Icon prices" };
    readonly Button paste = new() { Text = "Paste item" };
    readonly Button quote = new() { Text = "By name", Enabled = false };
    readonly Button map = new() { Text = "Waystone", Enabled = false };
    readonly Button clear = new() { Text = "Clear", Enabled = false };
    readonly Button showResults = new() { Text = "Results", Enabled = false };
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
        var installed=typeof(Program).Assembly.GetName().Version!;
        var version=installed.ToString(installed.Revision>0?4:3);
        Text = $"OrbScope · PoE2 Prices   {version}";
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(660, 716);
        AutoScroll = true;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        DoubleBuffered = true;
        void Place(Control c, int x, int y, int width, int height)
        {
            c.SetBounds(x, y, width, height);
            Controls.Add(c);
        }
        var settings = new Button {Text="Settings", Tag=true};
        var relayButton = new Button {Text="Relay tools"};
        Place(settings, 502, 17, 138, 38);
        var chartButton=new Button {Text="Chart"};
        Place(chartButton,268,17,98,38);
        chartButton.Click+=(_,_)=>OpenChart(this,marketLeague.Text);
        var catalogButton=new Button {Text="Catalog"};
        Place(catalogButton,376,17,116,38);
        catalogButton.Click+=(_,_)=>OpenCatalog();
        Place(new Label {Text="League",Tag="muted",TextAlign=ContentAlignment.MiddleLeft},20,89,72,32);
        Place(marketLeague, 95, 90, 275, 32);
        Place(automatic, 391, 87, 249, 35);
        Place(shortcutStatus, 20, 130, 620, 35);
        Place(received, 20, 177, 620, 42);
        Place(preview, 20, 225, 620, 145);
        Place(showResults, 20, 381, 126, 36);
        Place(retry, 156, 381, 100, 36);
        Place(copy, 266, 381, 117, 36);
        Place(quote, 393, 381, 108, 36);
        Place(map, 393, 381, 108, 36);
        Place(notice, 20, 424, 620, 52);
        Place(ocrButton, 20, 485, 104, 36);
        Place(paste, 132, 485, 108, 36);
        Place(icons, 248, 485, 112, 36);
        Place(relayButton, 368, 485, 118, 36);
        Place(updates, 494, 485, 146, 36);
        feedback=new FeedbackPanel(version);
        Place(feedback,20,540,620,162);
        Shown+=(_,_)=>{
            var area=Screen.FromControl(this).WorkingArea;
            if(Height>area.Height)
            {
                Height=area.Height;
                Width+=SystemInformation.VerticalScrollBarWidth;
                Top=area.Top;
            }
        };
        Place(local, 20, 554, 200, 36);
        Place(steam, 230, 554, 200, 36);
        Place(stop, 440, 554, 200, 36);
        Place(clear, 511, 381, 129, 36);
        Place(state, 20, 600, 620, 43);
        Place(url, 20, 656, 453, 32);
        Place(copyLink, 485, 650, 155, 36);
        var relayControls = new Control[] {local,steam,stop,state,url,copyLink};
        // Keep Clear available regardless of the visibility of the optional relay.
        map.Visible = quote.Visible = false;
        clear.SetBounds(393,381,247,36);
        var expanded = false;
        foreach (var control in relayControls) control.Visible = false;
        relayButton.Click += (_,_) =>
        {
            expanded = !expanded;
            feedback.Visible=!expanded;
            relayButton.Text = expanded ? "Hide relay" : "Relay tools";
            foreach (var control in relayControls) control.Visible = expanded;
            Invalidate();
        };
        Paint += (_,e) =>
        {
            int y(int n) => n*DeviceDpi/96;
            Skin.Banner(e.Graphics,new Rectangle(0,AutoScrollPosition.Y,ClientSize.Width,y(73)),"OrbScope","Path of Exile 2   /   "+version);
            Skin.Rule(e.Graphics,y(20),y(170)+AutoScrollPosition.Y,ClientSize.Width-y(40));
            Skin.Rule(e.Graphics,y(20),y(530)+AutoScrollPosition.Y,ClientSize.Width-y(40));
        };
        received.Tag = "gold";
        received.Font = new Font("Georgia",13);
        received.TextAlign = ContentAlignment.MiddleLeft;
        received.AutoEllipsis = true;
        shortcutStatus.Tag = "muted";
        notice.Tag = "accent";
        notice.TextAlign = ContentAlignment.MiddleLeft;
        showResults.Tag = true;
        TradeWindow.ThemeScroll(preview);
        InitAutomatic();
        ApplyPreferences();
        settings.Click += (_,_) =>
        {
            using var dialog = new SettingsWindow(preferences, next =>
            {
                var previous=preferences;
                if(!SavePreferences(next)) return false;
                if(previous!=next) ApplyPreferences(previous);
                if(previous.AutoUpdate!=next.AutoUpdate) ChangeUpdates();
                return true;
            });
            dialog.ShowDialog(this);
        };
        InitUpdates();
        local.Click += async (_, _) => await Start(null);
        steam.Click += async (_, _) => await SelectTunnel();
        stop.Click += async (_, _) => await Stop();
        copyLink.Click += (_, _) => Write(url.Text, "Indirizzo copiato. Non condividerlo.");
        retry.Click += (_, _) => { if (displayed is { } item) Search(item,submit:true); };
        showResults.Click += (_, _) => OpenResults();
        ocrButton.Click += async (_, _) => await ScanTooltip(null);
        paste.Click += (_, _) => PasteLocal();
        clear.Click += (_, _) => { Current.Clear(); RefreshItem(); notice.Text = "Oggetto rimosso."; };
        copy.Click += (_, _) => CopyItem();
        map.Click += (_, _) => { if (displayed?.Item is { } item) { using var dialog = new MapWindow(item); dialog.ShowDialog(this); } };
        icons.Click += (_, _) => OpenPrices(null);
        quote.Click += (_, _) => { if (displayed?.Item is { IsCommodity: true } item) OpenPrices(item.Name); };
        Shown += (_,_)=>UpdateBar();
        timer.Tick += async (_, _) =>
        {
            if(closing || selfTest) return;
            long now=Environment.TickCount64;
            if(SessionHasEnded(now,BarSessionActive(now,GameLaunch.Playing)) && !feedback.HasDraft)
            {
                SessionEnded=true;
                Close();
                return;
            }
            RefreshItem(); UpdateBar(); await CheckTunnel();
        };
        timer.Start();
        FormClosing += OnClosing;
    }
    async Task SelectTunnel()
    {
        if (MessageBox.Show(this, "La pagina sarà raggiungibile da Internet tramite Cloudflare. Chi ha l’indirizzo può inviare oggetti. Non condividerlo. Il testo incollato passa per Cloudflare. Vuoi avviare il tunnel?",
            "Steam relay", MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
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
            state.Text = binary == null ? "Local relay: apri l’indirizzo nel browser di questo PC." :
                "Steam relay attiva. Usa l’indirizzo solo nel browser di Steam.";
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
        received.Text = "No item yet.";
        clear.SetBounds(copy.Right+10*DeviceDpi/96,clear.Top,preview.Right-copy.Right-10*DeviceDpi/96,clear.Height);
        displayed = null; preview.Clear(); map.Visible = quote.Visible = map.Enabled = quote.Enabled = clear.Enabled = retry.Enabled = false;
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

    readonly FeedbackPanel feedback;
    internal bool SystemClosing {get;private set;}
    internal bool SessionSeen {get;set;}
    internal bool SessionEnded {get;private set;}
    long? missingSince;
    bool SessionHasEnded(long now,bool playing)
    {
        if(playing)
        {
            SessionSeen=true;
            missingSince=null;
        }
        // A stream can briefly lose its title while changing display mode.
        if(!SessionSeen || playing) return false;
        missingSince??=now;
        return now-missingSince.Value>=2000;
    }
    async void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if(e.CloseReason is CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing) SystemClosing=true;
        if (done) return;
        e.Cancel = true;
        if (closing) return;
        if(!SystemClosing && !selfTest && !feedback.ConfirmDiscard()) return;
        closing = true;
        cancel.Cancel();
        StopAutomatic();
        while (working) await Task.Delay(50);
        await Stop();
        await FinishUpdates();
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
        state.Text = ok ? "Steam relay attiva. Usa il link solo nel browser di Steam." :
            $"Link non raggiungibile ({failures}/3). Nuova verifica tra 15 s.";
        if (failures >= 3)
        {
            await Stop();
            state.Text = "Connessione persa. Sessione chiusa: crea un nuovo link.";
        }
    }

    void RefreshItem(Query? prepared = null)
    {
        var next = Current.Snapshot();
        if (ReferenceEquals(next, displayed)) return;
        displayed = next;
        copy.Enabled = clear.Enabled = retry.Enabled = next != null;
        quote.Visible = quote.Enabled = next?.Item.IsCommodity == true;
        map.Visible = map.Enabled = next?.Item.IsWaystone == true;
        int left = (quote.Enabled || map.Enabled ? 511 : 393) * DeviceDpi / 96;
        clear.SetBounds(left, clear.Top, preview.Right-left, clear.Height);
        if (next == null)
        {
            CancelSearch();
            received.Text = "No item yet.";
            preview.Clear();
            notice.Text = "Item cleared or expired.";
            return;
        }
        var item = next.Item;
        received.Text = $"{(item.FromScreen ? prepared?.Ocr ?? "OCR" : "PoE2")} · {item.Rarity} · {item.Label}";
        preview.Text = item.Text.ReplaceLineEndings("\r\n");
        preview.SelectionStart = 0; preview.ScrollToCaret();
        if (!selfTest) Search(next, prepared: prepared);
    }

    void PasteLocal()
    {
        try
        {
            var item = Item.Parse(Clipboard.GetText(TextDataFormat.UnicodeText));
            if (item == null) { notice.Text = "Gli appunti non contengono un oggetto PoE2 valido."; return; }
            Current.Add(item); RefreshItem();
        }
        catch (ExternalException) { notice.Text = "Appunti occupati. Retry."; }
    }
    void CopyItem()
    {
        if (displayed is { } current && ReferenceEquals(Current.Snapshot(), current))
            Write(current.Item.Text.ReplaceLineEndings("\r\n"), "Testo copiato negli appunti.");
    }

    void OpenPrices(string? name)
    {
        if (iconWindow == null || iconWindow.IsDisposed)
        {
            iconWindow = new IconWindow(preferences.Unit,marketLeague.Text,CaptureScreen) { CycleInventoryUnit = CycleInventoryUnit };
            iconWindow.PriceUnitChanged = UpdateBar;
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

    bool selfTest;
    public void SelfTest()
    {
        selfTest = true;
        using(var draft=new MemoryStream())
        using(var feedbackImage=new Bitmap(24,16))
        {
            FeedbackPanel.WriteZip(draft,"Suggestion · prova",[feedbackImage,feedbackImage]);
            draft.Position=0;
            using var zip=new System.IO.Compression.ZipArchive(draft);
            using var reader=new StreamReader(zip.GetEntry("report.txt")!.Open());
            using var png=zip.GetEntry("screenshot-2.png")!.Open();
            using var decoded=new Bitmap(png);
            if(zip.Entries.Count!=3 || reader.ReadToEnd()!="Suggestion · prova" || decoded.Size!=feedbackImage.Size)
                throw new InvalidOperationException("Feedback ZIP failed.");
        }
        if(SessionHasEnded(0,false) || SessionHasEnded(3000,false) ||
           SessionHasEnded(4000,true) || SessionHasEnded(4500,false) ||
           SessionHasEnded(5500,true) || SessionHasEnded(7000,false) ||
           SessionHasEnded(8999,false) || !SessionHasEnded(9000,false))
            throw new InvalidOperationException("Game session exit detection failed.");
        if(BarSessionActive(0,()=>false) || !BarSessionActive(500,()=>true) ||
           !BarSessionActive(550,()=>false) || BarSessionActive(1000,()=>false) ||
           !BarSessionActive(1500,()=>true))
            throw new InvalidOperationException("Status bar did not follow game session changes.");
        if(!GameLaunch.Matches(GameClient.Local,"Path of Exile") ||
           !GameLaunch.Matches(GameClient.Cloud,"Path of Exile 2 - GeForce NOW") ||
           GameLaunch.Matches(GameClient.Cloud,"GeForce NOW") ||
           GameLaunch.Matches(GameClient.Cloud,"Diablo IV - GeForce NOW") ||
           GameLaunch.Matches(GameClient.Browser,"Path of Exile 2 - Trade"))
            throw new InvalidOperationException("Game launch detection failed.");
        if(automatic.Checked)
        {
            var initialUnit=prices.Unit;
            lastUnitTrigger=Environment.TickCount64-500;
            if(!unitTimer.Enabled || !CycleInventoryUnit() || prices.Unit!=NextUnit(initialUnit) ||
               !CycleInventoryUnit() || prices.Unit!=NextUnit(initialUnit))
                throw new InvalidOperationException("F6 without a currency overlay or duplicate trigger failed.");
            prices.Unit=initialUnit;
        }
        using(var stable=System.Text.Json.JsonDocument.Parse("{\"tag_name\":\"v0.6.27\",\"draft\":false,\"prerelease\":false}"))
        {
            if(GitHubUpdate.Parse(stable.RootElement,new Version(0,6,27,9))!=null ||
                GitHubUpdate.Parse(stable.RootElement,new Version(0,7,0))!=null)
                throw new InvalidOperationException("Updater must reject older or identical releases.");
        }
        using(var channel=System.Text.Json.JsonDocument.Parse("""
            {"tag_name":"rolling","draft":false,"prerelease":true,"assets":[{"name":"OrbScope-0.6.53.8-win-x64.zip",
            "size":12345,"digest":"sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            "browser_download_url":"https://github.com/germypan/germypan-Exiled-Exchange-2-GFN/releases/download/rolling/OrbScope-0.6.53.8-win-x64.zip"}]}
            """))
        {
            var json=channel.RootElement;
            if(GitHubUpdate.Rolling(json,new Version(0,6,53,0))?.Version.Revision!=8 ||
               GitHubUpdate.Rolling(json,new Version(0,6,53,8))!=null ||
               GitHubUpdate.Rolling(json,new Version(0,6,54,0))!=null ||
               GitHubUpdate.Parse(json,new Version(0,6,53,0))!=null)
                throw new InvalidOperationException("Rolling update channel mismatch.");
        }
        timer.Stop();
        if (!Text.StartsWith("OrbScope · PoE2 Prices", StringComparison.Ordinal) || Application.ProductName != "OrbScope")
            throw new InvalidOperationException("Identità del prodotto non valida.");
        manual.Add(Item.Parse("Item Class: Currency\nRarity: Currency\nExalted Orb\n--------\nStack Size: 1/20\n")!);
        RefreshItem();
        if (!quote.Enabled || map.Enabled || !preview.Text.Contains("Exalted Orb") || !copy.Enabled)
            throw new InvalidOperationException("Anteprima non valida.");
        foreach (var browser in new[]{"chrome","msedge","firefox","brave","opera","vivaldi","chromium"})
            if (GameInput.ProcessClient(browser,true)!=GameClient.Browser ||
                GameInput.ProcessClient(browser,false)!=GameClient.None)
                throw new InvalidOperationException("Browser OCR preference failed.");
        if (GameInput.ProcessClient("PathOfExileSteam",true)!=GameClient.Local ||
            GameInput.ProcessClient("PathOfExile_x64Steam",true)!=GameClient.Local ||
            GameInput.ProcessClient("GeForceNOW",true)!=GameClient.Cloud ||
            GameInput.ProcessClient("explorer",true)!=GameClient.None)
            throw new InvalidOperationException("Shortcut routing failed.");
        if (NextUnit("exalted") != "chaos" || NextUnit("chaos") != "divine" || NextUnit("divine") != "exalted")
            throw new InvalidOperationException("Currency cycle failed.");
        using var sample = ScreenTests.Sample();
        var crops = Icons.ScreenReader.Primary(sample,-100,340,default);
        var recognized = engine.ReadScreen(crops,"Standard",default).GetAwaiter().GetResult();
        if (recognized.ScreenText == null || Item.Parse(recognized.ScreenText) is not { } parsed ||
            !parsed.Label.Contains("Ruby Ring") || !recognized.Body.GetRawText().Contains("pseudo_total_life"))
            throw new InvalidOperationException("OCR: "+recognized.Error+" "+recognized.ScreenText);
        var positioned = new[] { "DOOM LOOP","RUBY RING","RING","ITEM LEVEL: 78","+98 TO MAXIMUM LIFE","+37% TO COLD RESISTANCE" }
            .Select((s,i)=>new ScreenLine(s,330,180+i*45,280,30)).ToArray();
        ScreenLine[] remnantRows=[new("VERISIUM REMNANT",200,80,180,18),
            new("Monsters are Immune to Fire Damage",130,112,320,16),
            new("40% increased Rarity in Excavated Chests",110,148,360,16),
            new("Stash",250,450,80,16)];
        var info=Engine.ReadRemnant(remnantRows,290,185);
        if(info==null || !info.Contains("Immune") || !info.Contains("Chests") || info.Contains("Stash")
            || Engine.ReadRemnant(remnantRows,1600,180)!=null) throw new Exception("Remnant OCR");
        ScreenLine[] ritual=[new("Ruby Ring",200,80,100,16),new("444 TRIBUTE",200,110,100,15),
            new("Cost:",225,230,50,14),new("1,425X",190,256,50,14),new("Tribute",260,256,60,14)];
        if(ScanReview.Tribute(ritual,recognized.ScreenText)!=1425 || ScanReview.Tribute(ritual[1..],recognized.ScreenText)!=null)
            throw new InvalidOperationException("Ritual must distinguish the tooltip cost from the balance.");
        var strong=new Mod(0,"Life",true,null,null,Roll:100,Low:90,High:100,Tiers:"T1",Affix:"prefix");
        var partial=recognized with {Mods=[strong],Unknown=1};
        var improved=partial with {Unknown=0,Mods=[strong,strong with {Name="Mana"}]};
        if(!ScanReview.Better(partial,improved) || ScanReview.Better(partial,improved with {Mods=[strong with {Roll=91},strong with {Name="Mana"}]})
            || ScanReview.Better(partial,improved with {Ambiguous=true}) ||
            FilterGrid.RollColor(strong)!=Color.Gold || !Advisor.Craft(partial,"Corrupted").Contains("Corrupted") ||
            !ScanReview.Expedition(info).Contains("⚠") ||
            !CatalogRefresh.Valid(new(TradeCatalog.Items,TradeCatalog.Runes.ToArray(),TradeCatalog.Commodities.ToArray(),TradeCatalog.Fragments.ToArray())))
            throw new InvalidOperationException("Advisor, catalog or OCR validation failed.");
        var byPosition = engine.ReadPositions(positioned,"Standard",default).GetAwaiter().GetResult();
        if (byPosition.ScreenText != recognized.ScreenText)
            throw new InvalidOperationException("Positioned OCR did not select the same tooltip.");
        var separated = MaxOverlayOcr.SplitLine(new[] {
            new ScreenLine("Molten",280,200,76,15), new ScreenLine("Shortsword",364,200,104,15),
            new ScreenLine("Chaos",917,203,48,13), new ScreenLine("Orb",971,203,24,13)
        }).ToArray();
        if (separated.Length!=2 || separated[0].Text!="Molten Shortsword" || separated[0].W!=188 ||
            separated[1].Text!="Chaos Orb") throw new InvalidOperationException("OCR word separation failed.");
        var keys = new Preferences();
        var functions = keys with { LocalItemKey=2,LocalCurrencyKey=3 };
        var guard=new OverlayInput.Chord();
        var clicks=new OverlayInput.ClickGuard();
        foreach(var (down,up,data) in new[]{(0x201,0x202,0),(0x204,0x205,0),(0x207,0x208,0),
            (0x20B,0x20C,1<<16),(0x20B,0x20C,2<<16)})
        {
            int button=OverlayInput.Button(down,data);
            if(button==0 || !clicks.Press(button,true) || !clicks.Pending ||
               !clicks.Release(OverlayInput.Button(up,data)) || clicks.Pending ||
               clicks.Press(button,false) || clicks.Release(button))
                throw new InvalidOperationException("Overlay mouse down/up pairing failed.");
        }
        if(OverlayInput.Button(0x200,0)!=0 || OverlayInput.Button(0x20A,0)!=0)
            throw new InvalidOperationException("Unexpected mouse motion or wheel interception.");
        if(guard.Take(false,false,out _) || guard.Take(true,false,out _) ||
           !guard.Take(false,true,out var firstPress) || !firstPress ||
           !guard.Take(false,false,out var repeated) || repeated ||
           !guard.Take(true,false,out _) || guard.Take(false,false,out _))
            throw new InvalidOperationException("Native movement suppression failed.");
        foreach (var trigger in new[]{Keys.D,Keys.S})
        {
            var sequence=GameInput.CopySequence(trigger);
            if (!sequence.SequenceEqual(new[]{(trigger,true),(Keys.Menu,true),(Keys.ControlKey,true),
                (Keys.ControlKey,false),(Keys.C,false),(Keys.C,true),(Keys.ControlKey,true)}))
                throw new InvalidOperationException("Native release and copy sequence failed.");
        }
        if (!keys.Valid() || GameInput.CopySequence(Keys.F2).Length!=5 ||
            GameInput.Target(855,(int)Keys.F2,functions,true,true,true)!=ScanTarget.Items ||
            GameInput.Target(856,(int)Keys.F3,functions,true,true,true)!=ScanTarget.Currency ||
            GameInput.Target(855,'D',keys,true,true,true)!=ScanTarget.Items ||
            GameInput.Target(856,'S',keys,true,true,true)!=ScanTarget.Currency ||
            GameInput.Target(855,(int)Keys.F2,keys,true,true)!=ScanTarget.Any ||
            (functions with {LocalItemKey=3}).Valid() || (keys with {LocalItemKey=6}).Valid())
            throw new InvalidOperationException("Local function key routing failed.");
        if (GameInput.Target(855,'D',keys,true,true)!=ScanTarget.Items ||
            GameInput.Target(856,'S',keys,true,true)!=ScanTarget.Currency ||
            GameInput.Target(855,'S',keys,true,true)!=ScanTarget.Any ||
            GameInput.Target(856,'S',keys,true,false)!=ScanTarget.Any)
            throw new InvalidOperationException("Shortcut routing failed.");
        var twoItems = positioned.Concat(new[] { new ScreenLine("Exalted Orh",880,180,185,30),
            new ScreenLine("Stack Size: 1/20",880,225,185,30) }).ToArray();
        if (!engine.ReadPositions(twoItems,"Standard",default,955,195,ScanTarget.Items).GetAwaiter().GetResult().WrongTarget ||
            !engine.ReadPositions(twoItems,"Standard",default,360,195,ScanTarget.Currency).GetAwaiter().GetResult().WrongTarget ||
            engine.ReadPositions(twoItems,"Standard",default,955,195,ScanTarget.Currency).GetAwaiter().GetResult().ScreenText?.Contains("Exalted Orb")!=true)
            throw new InvalidOperationException("Shortcut target mismatch.");
        if (!engine.ReadPositions(twoItems,"Standard",default).GetAwaiter().GetResult().Ambiguous ||
            engine.ReadPositions(twoItems,"Standard",default,955,195).GetAwaiter().GetResult().ScreenText?.Contains("Exalted Orb")!=true ||
            engine.ReadPositions(twoItems,"Standard",default,360,195).GetAwaiter().GetResult().ScreenText!=recognized.ScreenText)
            throw new InvalidOperationException("Multiple tooltip selection failed.");
        var multi = engine.ReadPositions([..twoItems, new ScreenLine("Chaos Orb",1300,180,185,30),
            new ScreenLine("Stack Size: 5/20",1300,225,185,30)],"Standard",default,955,195,ScanTarget.Currency)
            .GetAwaiter().GetResult().Currencies;
        if (multi is not [{Name:"Exalted Orb",Count:1},{Name:"Chaos Orb",Count:5}])
            throw new InvalidOperationException("Currency recognition failed.");
        var iconUri = new Uri("https://example.org/");
        var mock = new Icons.Catalog("Standard",DateTimeOffset.UtcNow,[],0,[],[
            new("Exalted Orb",iconUri,new() { ["exalted"]=1m, ["chaos"]=0.5m }),
            new("Chaos Orb",iconUri,new() { ["exalted"]=3m })]);
        var stackItem=Item.Parse("Item Class: Stackable Currency\nRarity: Currency\nExalted Orb\n--------\nStack Size: 12/20\n")!;
        var native=QuickPrices.StackPrices(mock,stackItem);
        var history=Icons.ExchangeHistory.Parse("""
            {"core":{"primary":"exalted","items":[{"id":"exalted","name":"Exalted Orb"}]},
            "items":[{"id":"divine","name":"Divine Orb"},{"id":"chaos","name":"Chaos Orb"}],
            "lines":[{"id":"divine","primaryValue":120,"sparkline":{"totalChange":20,"data":[0,null,20]}},
            {"id":"chaos","primaryValue":3,"sparkline":{"totalChange":50,"data":[0,25,50]}}]}
            """u8.ToArray());
        var series=history.Prices("divine","chaos");
        if(series is not [null,null,null,null,50m,null,40m] ||
            history.Prices("divine","exalted")[^1]!=120m ||
            history.Prices("missing","divine").Any(n=>n.HasValue))
            throw new InvalidOperationException("Currency history conversion or missing intervals failed.");
        if(NextQuote("exalted",native)!="chaos" || NextQuote("chaos",native)!="exalted" ||
            NextQuote("chaos",new Dictionary<string,string>())!="chaos")
            throw new InvalidOperationException("F6 must skip unavailable quotes.");
        using(var currencyPanel=new TradeWindow("F6",new Query(default,[],null,0),(_,_)=>{}))
        {
            foreach(var unit in Icons.Market.Units)
            {
                var converted=QuickPrices.Calculate(mock,multi,unit);
                currencyPanel.ShowCurrencies(converted.Summary,converted.Rows,unit);
                var view=currencyPanel.Controls[0].Controls.OfType<ListView>().Single();
                if(view.Items.Count!=multi.Length || !view.Columns[3].Text.Contains(Icons.Market.Label(unit)))
                    throw new InvalidOperationException("F6 currency table refresh failed.");
            }
        }
        var later=mock.Updated.AddSeconds(31);
        if(!QuickPrices.Reusable(mock,"Standard",false,later) ||
            QuickPrices.Reusable(mock with {Failed=["Fragments"]},"Standard",false,later) ||
            QuickPrices.Reusable(mock,"Other",false,later) || QuickPrices.Reusable(mock,"Standard",true,later))
            throw new InvalidOperationException("Currency cache reuse failed.");
        if (!native["exalted"].Contains("×12 = 12 Ex") || !native["chaos"].Contains("×12 = 6 C") ||
            native.ContainsKey("divine") || QuickPrices.StackPrices(mock,stackItem with {Name="Unknown"}).Count!=0)
            throw new InvalidOperationException("Native currency totals failed.");
        using (var canvas=new Bitmap(80,24))
        using (var graphics=Graphics.FromImage(canvas))
        {
            foreach(var unit in Icons.Market.Units.Concat(new[]{"transmute","regal","aug","alch","vaal","annul","mirror"}))
            {
                var price="12 "+Icons.Market.Label(unit);
                bool DrawPrice()=>CurrencyArt.Draw(graphics,price,Font,Color.White,new Rectangle(0,0,80,24),true,true);
                CurrencyArt.Configure(true);
                if(!DrawPrice()) throw new InvalidOperationException("Missing currency icon: "+unit);
                CurrencyArt.Configure(false);
                if(DrawPrice()) throw new InvalidOperationException("Currency abbreviations unavailable.");
            }
        }
        using (var layer = new PriceLayer(new Rectangle(0,0,320,180),
            [new Icons.Hit(30,30,54,1,[mock.Entries[0]])],"exalted"))
        {
            using var before = new Bitmap(320,180);
            using var after = new Bitmap(320,180);
            layer.DrawToBitmap(before,layer.ClientRectangle);
            layer.UpdateUnit("chaos");
            layer.DrawToBitmap(after,layer.ClientRectangle);
            if (!layer.InsideOverlay(layer.PointToScreen(new Point(42,72))) ||
                !layer.InsideOverlay(layer.PointToScreen(new Point(160,144))) ||
                layer.InsideOverlay(layer.PointToScreen(new Point(8,8))))
                throw new InvalidOperationException("Currency overlay click regions failed.");
            if (!Enumerable.Range(0,54*18).Any(i => before.GetPixel(30+i%54,66+i/54) != after.GetPixel(30+i%54,66+i/54)))
                throw new InvalidOperationException("Currency overlay did not redraw.");
        }
        var asks = AskingPrice.Read([new("ASKING PRICE:",300,80,100,12),new("IX CHAOS ORB",290,105,130,12),
            new("FEE: 66.111",300,148,100,12),new("ASKING PRICE:",300,400,100,12),new("2× Chaos Orb",290,425,130,12)]);
        if (asks.Length != 2 || asks[0].Amount != 1 || asks[1].ConvertPrice(mock.Entries,800,600)?.Quotes[0].Prices["exalted"] != 6)
            throw new InvalidOperationException("Trade price overlay failed.");
        var batch = QuickPrices.Calculate(mock,multi,"exalted");
        if (!batch.Summary.StartsWith("Total: 16 Ex") || batch.Rows[1][3]!="15" ||
            !QuickPrices.Calculate(mock,[..multi,new("Unknown",null)],"exalted").Summary.StartsWith("Subtotal (2/3): 16"))
            throw new InvalidOperationException("Currency valuation failed.");
        // The self-test runs before the WinForms message loop starts.
        var automaticRead = Task.Run(()=>engine.ReadPrimary(sample,-100,340,"Standard",default)).GetAwaiter().GetResult();
        if (Environment.GetEnvironmentVariable("ORB_PREVIEWS") is { } previewFolder)
            File.WriteAllText(Path.Combine(previewFolder,"ocr-test.txt"), "Synthetic tooltip: " + automaticRead.Ocr);
        if (automaticRead.ScreenText == null || !automaticRead.ScreenText.Contains("Ruby Ring"))
            throw new InvalidOperationException("Automatic OCR failed.");
        var rawText = engine.ReadText(crops,default).GetAwaiter().GetResult();
        if (!rawText.Any(x=>x.Contains("RUBY RING",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("OCR text mode failed.");
        var ring = Item.Parse("Item Class: Rings\nRarity: Rare\nDoom Loop\nRuby Ring\n--------\nItem Level: 78\n--------\n{ Prefix Modifier \"Vigorous\" (Tier: 2) — Life }\n+98(90-100) to maximum Life\n{ Suffix Modifier \"of the Penguin\" (Tier: 2) — Elemental, Cold, Resistance }\n+37(35-40)% to Cold Resistance\n")!;
        var query = engine.Parse(ring,"Standard",null,default,new SearchOptions(All:true)).GetAwaiter().GetResult();
        if (query.Error != null || query.Mods.Count(m=>m.Enabled) < 2 || !query.Body.GetRawText().Contains("pseudo_total_life"))
            throw new InvalidOperationException("Parser e filtri integrati non disponibili.");
        using var settingsTest = new SettingsWindow(new Preferences {Theme="Slate",Key="K",CurrencyKey="L",Unit=2,Opacity=75,ItemOpacity=81,LocalItemKey=5,LocalCurrencyKey=9,LocalOcr=true,CloudOcr=false,BrowserOcr=false,ExtraOcrWindows=true,FloatingBar=false,BarScale=135,BarOpacity=55,BarLocation=new(350,150),ItemPanel=new(945,812),CurrencyIcons=true,StartWithoutMods=true,AutoUpdate=false},_=>true);
        _ = settingsTest.Handle;
        if (settingsTest.Value != new Preferences {Theme="Slate",Key="K",CurrencyKey="L",Unit=2,Opacity=75,ItemOpacity=81,LocalItemKey=5,LocalCurrencyKey=9,LocalOcr=true,CloudOcr=false,BrowserOcr=false,ExtraOcrWindows=true,FloatingBar=false,BarScale=135,BarOpacity=55,BarLocation=new(350,150),ItemPanel=new(945,812),CurrencyIcons=true,StartWithoutMods=true,AutoUpdate=false})
            throw new InvalidOperationException("Settings mismatch.");
        using var estimateTest = new TradeWindow("Chaos Orb",new Query(default,[],null,0),(_,_)=>{});
        estimateTest.UpdateEstimate("Looking up Standard…");
        estimateTest.ShowOverlay(Screen.PrimaryScreen!.Bounds.Location,Rectangle.Empty);
        estimateTest.UpdateEstimate("poe.ninja · Chaos Orb\n1 Ex per unit · Standard");
        estimateTest.PerformLayout();
        if (!estimateTest.Visible || !estimateTest.TopMost || !estimateTest.Text.Contains("Chaos Orb") ||
            !estimateTest.EstimateText.Contains("per unit") || !estimateTest.Controls[0].Controls.OfType<Label>().Any(l=>l.Visible && l.Text==estimateTest.EstimateText && l.Height>20))
            throw new InvalidOperationException("Currency estimate overlay failed.");
        estimateTest.Hide();
        for(int pass=0;pass<4;pass++)
        {
            using var transientPanel=new TradeWindow(ring.Label,query,(_,_)=>{},itemOverlay:true);
            transientPanel.Show();
            var editing=transientPanel.Controls[0].Controls.OfType<FilterGrid>().Single();
            var editable=editing.Rows.Cast<DataGridViewRow>().First(r=>!r.Cells[2].ReadOnly);
            editing.CurrentCell=editable.Cells[2];
            editing.BeginEdit(true);
            transientPanel.Dispose();
            transientPanel.UpdateResults(query,null,"Late response");
            transientPanel.MarketWait(19,false);
            Application.DoEvents();
            if(!editing.IsDisposed || editing.ListingsView!=null) throw new Exception("Stale filter grid");
        }
        var submissions = new List<bool>();
        using (var preview = new TradeWindow(ring.Label,query,(_,submit)=>submissions.Add(submit),itemOverlay:true))
        {
            preview.TradeLink=(_,_,_)=>Task.FromResult("");
            preview.UpdateResults(query,null,"Preview");
            preview.Show();
            var actions=preview.Controls[0].Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>();
            actions.Single(b=>b.Text=="Reset").PerformClick();
            preview.UpdateResults(query with { Mods=[] },null,"Preview");
            actions.Single(b=>b.Text=="Apply filters").PerformClick();
            if (!submissions.SequenceEqual(new[]{false,true}))
                throw new InvalidOperationException("Preview, reset or empty modifier submission failed.");
        }
        using var resultsTest = new TradeWindow(ring.Label,query,(_,_)=>{},itemOverlay:true);
        resultsTest.Restyle(new Preferences());
        if (Math.Abs(resultsTest.Opacity-.88)>.001) throw new InvalidOperationException("Item opacity default failed.");
        resultsTest.Restyle(settingsTest.Value);
        estimateTest.Restyle(settingsTest.Value);
        if (Math.Abs(resultsTest.Opacity-.81)>.001 || Math.Abs(estimateTest.Opacity-.75)>.001)
            throw new InvalidOperationException("Independent opacity settings failed.");
        resultsTest.Restyle(new Preferences());
        _ = resultsTest.Handle;
        estimateTest.UpdateEstimate(native["exalted"]);
        estimateTest.UpdateEstimate(native["chaos"]);
        if (estimateTest.EstimateText!=native["chaos"]) throw new InvalidOperationException("Native unit refresh failed.");
        var grid = resultsTest.Controls[0].Controls.OfType<FilterGrid>().Single();
        // Switching EE2 presets changes the available rows, even for one item.
        foreach (var id in query.Presets ?? [])
        {
            var preset=engine.Parse(ring,"Standard",null,default,new SearchOptions(Preset:id)).GetAwaiter().GetResult();
            resultsTest.UpdateResults(preset,null,"Preset test");
            if (preset.Active!=id || preset.Listing!="securable" || grid.Rows.Count!=preset.Mods.Length ||
                grid.Read(out _)?.Length!=preset.Mods.Length) throw new InvalidOperationException("EE2 preset grid mismatch.");
        }
        resultsTest.UpdateResults(query,null,"Reset filters");
        var sources=new[]{"corrupted","rune","variant","explicit"};
        var example=query.Mods[0];
        grid.Fill([example with {Index=0,Enabled=false},example with {Index=1,Enabled=true},
            example with {Index=2,Tag="unread",Enabled=false}]);
        var firstCheck=grid.Rows[0].Cells;
        firstCheck[2].Value="42";
        firstCheck[0].Value=false;
        resultsTest.ToggleMods();
        if(firstCheck[0].Value is not true || grid.Rows[1].Cells[0].Value is not true ||
            grid.Rows[2].Cells[0].Value is true) throw new InvalidOperationException("Select all mods failed.");
        resultsTest.ToggleMods();
        if(firstCheck[0].Value is true || grid.Rows[1].Cells[0].Value is true || firstCheck[2].Value?.ToString()!="42")
            throw new InvalidOperationException("Deselect all mods changed filter values.");
        resultsTest.UpdateResults(query,null,"Reset filters");
        grid.Fill(sources.Select((tag,i)=>example with {Index=i,Tag=tag,Affix=null,Tiers=null}).ToArray());
        if (!grid.Rows.Cast<DataGridViewRow>().Select(r=>r.Cells[5].Value?.ToString())
            .SequenceEqual(new[]{"Corrupted","Augment","Variant","Explicit"}))
            throw new InvalidOperationException("EE2 source labels missing.");
        grid.Fill(query.Mods);
        var life = query.Mods.Single(m=>m.Affix=="prefix" && m.Tag=="pseudo");
        grid.VerifyHandles(life.Index);
        var cells = grid.Rows[life.Index].Cells;
        if(life.Tiers!="T2" || cells[6].Value?.ToString()!="T2")
            throw new InvalidOperationException("EE2 tier missing from grid.");
        cells[2].Value="90"; cells[3].Value=null;
        grid.Adjust(life.Index,2,-1,false);
        grid.Adjust(life.Index,3,1,true);
        if(grid.Read(out _)?[life.Index] is not {Min:89,Max:108})
            throw new InvalidOperationException("Wheel thresholds failed.");
        cells[2].Value = "85"; cells[3].Value = "100";
        var edits = grid.Read(out _) ?? throw new InvalidOperationException("Invalid grid.");
        var edited = engine.Parse(ring,"Standard",edits,default,new SearchOptions(All:true)).GetAwaiter().GetResult();
        var filter = edited.Body.GetProperty("query").GetProperty("stats")[0].GetProperty("filters")
            .EnumerateArray().Single(f=>f.GetProperty("id").GetString()!.EndsWith("total_life"));
        if (filter.GetProperty("value").GetProperty("min").GetInt32()!=85 ||
            filter.GetProperty("value").GetProperty("max").GetInt32()!=100)
            throw new InvalidOperationException("Edited range not applied.");
        var direct=engine.BuildTradeView("Test League",edited,null,default).GetAwaiter().GetResult();
        var linked=engine.BuildTradeView("Test League",edited,new Listings("Test League","test123",1,
            [new Offer(1,"chaos","seller","Ring",DateTimeOffset.UtcNow.AddMinutes(-14))]),default).GetAwaiter().GetResult();
        if(linked.Url!="https://www.pathofexile.com/trade2/search/poe2/Test%20League/test123" ||
            !linked.Listed.Single().Contains("14") ||
            !direct.Url.StartsWith("https://www.pathofexile.com/trade2/search/poe2/Test%20League?q=") ||
            !System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(Uri.UnescapeDataString(new Uri(direct.Url).Query[3..])),
                System.Text.Json.Nodes.JsonNode.Parse(edited.Body.GetRawText())))
            throw new InvalidOperationException("EE2 trade link or listing failed.");
        cells[2].Value = "110";
        if (grid.Read(out _) != null) throw new InvalidOperationException("Invalid range accepted.");
        resultsTest.UpdateResults(edited,null,"Searching…");
        grid.CurrentCell = null; grid.ClearSelection();
        using var setupTest = new PlaySetup();
        using var guideTest = new UserGuide(new Preferences());
        if (setupTest.Configure(new Preferences()).CloudOcr || setupTest.Configure(new Preferences()).LocalOcr)
            throw new InvalidOperationException("Native defaults failed.");
        var fragment = Item.Parse("Item Class: Map Fragments\nRarity: Normal\nAncient Crisis Fragment\n--------\nStack Size: 1/10\n");
        if(fragment == null || !AutoLookup.Matches(ScanTarget.Currency,fragment) || AutoLookup.Route(fragment)!=LookupKind.Market)
            throw new InvalidOperationException("Fragment routing failed.");
        var saves=0;
        using var catalogTest=new CatalogWindow();
        if(catalogTest.Count!=TradeCatalog.Items.Length) throw new Exception("Incomplete catalog list");
        using(var live=new SettingsWindow(new Preferences(),p=>{ saves++; return p.BarOpacity==65; }))
        {
            live.Opacity=0;
            live.Show();
            live.Controls.OfType<NumericUpDown>().Single(n=>n.Minimum==20).Value=65;
            if(saves!=1) throw new InvalidOperationException("Settings auto-save failed.");
            live.Controls.OfType<Button>().Single(b=>b.Text=="Save").PerformClick();
            if(saves!=2 || live.DialogResult!=DialogResult.None) throw new InvalidOperationException("Save failed.");
            live.Controls.OfType<Button>().Single(b=>b.Text=="Save and close").PerformClick();
            if(saves!=3 || live.DialogResult!=DialogResult.OK) throw new InvalidOperationException("Save and close failed.");
        }
        using var defaultSettings = new SettingsWindow(new Preferences(),_=>true);
        foreach(var left in new[]{-1910,-1380,-850})
        {
            var area=new Rectangle(-1920,0,1920,1040);
            var overlay=new Rectangle(left,20,840,800);
            var position=Advisor.Place(area,overlay,new Size(760,660),new Size(710,655));
            overlay.Location=position.Overlay;
            if(!area.Contains(position.Panel) || !area.Contains(overlay) || overlay.IntersectsWith(position.Panel))
                throw new InvalidOperationException("Advisor overlaps the item overlay.");
        }
        var compact=Advisor.Place(new(0,0,1366,728),new(10,10,840,700),new(760,660),new(710,655));
        if(compact.Panel!=new Rectangle(303,34,760,660)) throw new InvalidOperationException("Advisor compact layout.");
        TestScreens(defaultSettings, resultsTest, edited, ring);
        using var icon = new IconWindow();
        using var ocr = new OcrWindow(icon.Lookup,CaptureScreen);
        _ = ocr.Handle;
        using var tile = new SkiaSharp.SKBitmap(16, 16);
        if (tile.Width != 16) throw new InvalidOperationException("SkiaSharp non disponibile.");
        using var maps = new MapWindow(Item.Parse("Item Class: Waystones\nRarity: Rare\nWaystone (Tier 14)\n--------\nMonster Level: 78")!);
        _ = Handle; _ = icon.Handle; _ = maps.Handle;
        manual.Clear(); RefreshItem();
        if (copy.Enabled || preview.Text.Length != 0) throw new InvalidOperationException("Anteprima non azzerata.");
        StopAutomatic(); health.Dispose(); timer.Dispose(); cancel.Dispose();
    }
    void TestScreens(SettingsWindow settings, TradeWindow tradeWindow, Query query, Item ring)
    {
        // Only synthetic items are used for package previews. No screen capture or network.
        var directory = Environment.GetEnvironmentVariable("ORB_PREVIEWS");
        if (directory == null) return;
        Skin.Select("Obsidian");
        Skin.Apply(this); Skin.Apply(settings); Skin.Apply(tradeWindow);
        manual.Add(ring);
        RefreshItem();
        marketLeague.Items.Add("Standard");
        marketLeague.SelectedIndex = 0;
        showResults.Enabled = true;
        notice.Text = "7 priced listings in Standard.";
        tradeWindow.UpdateResults(query,new Listings("Standard","sample",7,[
            new Offer(.1m,"exalted","Sample X","Example outlier"),
            new Offer(4,"exalted","Sample A","Doom Loop",DateTimeOffset.UtcNow.AddMinutes(-14)),
            new Offer(5,"exalted","Sample B","Gloom Band",DateTimeOffset.UtcNow.AddHours(-3)),
            new Offer(6,"exalted","Sample C","Stone Coil",DateTimeOffset.UtcNow.AddDays(-2)),
            new Offer(7,"exalted","Sample D","Sample Ring"),
            new Offer(8,"exalted","Sample E","Sample Ring"),
            new Offer(9,"exalted","Sample F","Sample Ring")
        ]){FromCache=true},"7 priced listings in Standard.");
        if(tradeWindow.Controls[0].Controls.OfType<ListView>().Single().Items.Count!=6)
            throw new InvalidOperationException("Price outlier still visible.");
        using var sampleBar = new FloatingBar(()=>{},_=>{});
        var barArea=Screen.PrimaryScreen!.WorkingArea;
        foreach(var percent in new[]{60,100,150,200})
        {
            sampleBar.UpdateBar(new Preferences {BarScale=percent,BarLocation=new(1000,1000)},
                "Standard","OCR ready",Color.Green,barArea);
            var factor=Math.Min(sampleBar.DeviceDpi/96d*percent/100d,Math.Min(barArea.Width/560d,barArea.Height/38d));
            if(!barArea.Contains(sampleBar.Bounds) || Math.Abs(sampleBar.Width-560*factor)>.51 ||
                Math.Abs(sampleBar.Height-38*factor)>.51)
                throw new InvalidOperationException($"Status bar scaling failed at {percent}% on {barArea}, actual {sampleBar.Bounds}, factor {factor}.");
        }
        foreach(var unit in Icons.Market.Units)
        {
            sampleBar.UpdateBar(new Preferences {BarOpacity=45,Opacity=90},"Standard","OCR ready",Color.Green,barArea,activeUnit:unit);
            if(Math.Abs(sampleBar.Opacity-.45)>.01 || !sampleBar.AccessibleName!.EndsWith("F6 · "+Icons.Market.Label(unit)))
                throw new InvalidOperationException("Status bar currency or opacity failed.");
        }
        sampleBar.UpdateBar(new Preferences(),"Standard","OCR ready",Color.FromArgb(128,197,143),Screen.PrimaryScreen!.WorkingArea);
        if (!sampleBar.TopMost || sampleBar.ShowInTaskbar || !Screen.PrimaryScreen!.WorkingArea.Contains(sampleBar.Bounds) ||
            !sampleBar.AccessibleName!.Contains("Standard · OCR ready · Items: Ctrl+Alt+D · Currency: Ctrl+Alt+S"))
            throw new InvalidOperationException("Invalid floating status bar.");
        foreach (var form in new Form[] {this,settings,tradeWindow,sampleBar})
        {
            var client = form.ClientSize;
            form.FormBorderStyle = FormBorderStyle.None;
            form.ClientSize = client;
            form.ShowInTaskbar = false;
            form.Show();
            form.PerformLayout();
            form.Refresh();
            Application.DoEvents();
            using var image = new Bitmap(form.ClientSize.Width,form.ClientSize.Height);
            form.DrawToBitmap(image,form.ClientRectangle);
            form.Hide();
            int ink = 0;
            for (var y = image.Height / 4; y < image.Height; y += 4)
                for (var x = 0; x < image.Width; x += 4)
                    if (image.GetPixel(x,y).GetBrightness() > .35f) ink++;
            if (ink < 40) throw new InvalidOperationException("Empty preview: " + form.Name);
            image.Save(Path.Combine(directory,form.GetType().Name+".png"),System.Drawing.Imaging.ImageFormat.Png);
        }
    }

    bool Write(string text, string message)
    {
        if (text.Length == 0) return false;
        try { Clipboard.SetText(text, TextDataFormat.UnicodeText); sequence = GameInput.GetClipboardSequenceNumber(); notice.Text = message; return true; }
        catch (ExternalException) { notice.Text = "Appunti occupati. Retry."; return false; }
    }

}
