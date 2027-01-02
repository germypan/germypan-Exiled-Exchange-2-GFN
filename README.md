# OrbScope · Path of Exile 2 price checker

**[English](#english) · [Italiano](#italiano)**  |  [Download for Windows 11 x64](https://github.com/germypan/germypan-Exiled-Exchange-2-GFN/releases/latest)

## English

### Updates between releases

For stable releases, leave **Settings → Auto-update from GitHub** enabled. To also receive builds that pass automated tests on the main branch, enable **Updates → Include tested builds between releases**. These builds share one GitHub prerelease called **rolling**. The fourth version number identifies the build. Beta checks run every 15 minutes, including while waiting in the system tray. Verified builds install on exit or automatically while idle in the tray. Stable checks run at launch and every six hours. Turning the option off keeps your installed build until a newer stable release is available.

OrbScope shows item listings and currency prices over Path of Exile 2. Use it with the local client, Steam, GeForce NOW or a browser. The app includes the Exiled Exchange 2 (EE2) parser and trade filters, Node.js, .NET and OCR. **Set the game language to English** for item recognition.

### Why we built OrbScope

We wanted to check prices in Path of Exile 2 the same way whether we were playing on a local PC or streaming through GeForce NOW. The challenge was getting the item details. On a local client, a price checker can read the text the game copies to the clipboard. On GeForce NOW, that text may never reach the player’s PC.

OrbScope brings together features from several price checkers in one overlay. It uses Exiled Exchange 2’s parser and trade filters, adapts MaxOverlay’s approach to reading on-screen tooltips with OCR, and draws on poe.ninja for currency prices. Switch from the native client to GeForce NOW and the input method changes, but you can still use the same shortcuts to compare item listings and price currency stacks.

### Get started

Enable **Settings  >  Start with Windows** to wait in the system tray at sign-in. OrbScope opens when Path of Exile starts locally or when the GeForce NOW app shows the game name in its window title. Double-click the tray icon to open manually. Before manual installation or removal, choose **Exit until next sign-in** from the tray menu. Advisor now opens beside the item overlay when space allows.

1. Open [Releases](https://github.com/germypan/germypan-Exiled-Exchange-2-GFN/releases/latest) and download **OrbScope-…-win-x64.zip** under **Assets**. The source archives do not contain the Windows app.
2. Check the ZIP against the release’s `.sha256` file. Extract everything and run **OrbScope.exe** as a regular user. The package is unsigned. Stop if checksums differ or Windows blocks the file.
3. Choose **Local / Steam** or **GeForce NOW** on first launch. Check the league and enable **In-game shortcuts**. You can change the profile under **Settings → Play mode**. For best overlay visibility, use borderless windowed mode.
4. Hover over an item until its tooltip appears. Use the shortcuts below. Check the recognized modifiers before comparing prices.

| Default shortcut | Action |
| --- | --- |
| **Ctrl+Alt+D** | Read the item under the pointer and open its filters. Use **Apply filters** to search. |
| **Ctrl+Alt+S** | Price a currency stack or scan the visible grid. Move the pointer off items to scan the whole grid. Repeat to close. |
| **F6** | Cycle through Exalted, Chaos and Divine, even with the currency overlay closed. The choice is saved. |
| **OCR · 3 s** | Start a delayed capture. Point at the tooltip on your primary monitor within three seconds. |

For a quick test without the game, copy [the example item](docs/ESEMPIO.txt) and choose **Paste item**. You can also open a readable English tooltip image in a browser and point at the item name.

### Find comparable items

- **Catalog** searches by name, base or category. Choose **Fragments** for fragments and keys. **Search prices** uses the selected league without modifier filters.
- **Results** shows listings. **Listed** gives the time since indexing. Use **+10** to load another page when available. **Open trade** opens the current search in your browser. Shift-click to copy its link.
- Click a modifier row to toggle **Use**. Type **Min** or **Max**, even outside the displayed roll range. Clear a field to remove that bound. The mouse wheel adjusts values, and Shift changes the step to 10.
- **Source** distinguishes Augment, Implicit, Explicit, Variant and Corrupted modifiers. **Tier** describes the affix tier when known. The bar shows the roll within its range. Peach means below 50%, blue 50–79%, green 80–99% and gold 100%.
- In the **EE2** menu, choose **Instant**, **Available**, **Online** or **Any**. **Pseudo** compares totals, **Base Item** restricts the base, and **Stat range** adjusts tolerance. Changing the preset or tolerance can reset individual edits. **Reset** restores initial filters.

### Read the price estimate

OrbScope compares listings in the same currency, counts each seller once and filters unusually low or high prices. With enough independent sellers, the overlay shows the minimum, median, quick-sale price and recommended normal-sale price. **Advisor** lets you compare the median with and without a modifier. This difference is an estimate based on asking prices. Actual sales can differ.

When a search returns zero matches, OrbScope can try up to two broader searches. It lowers numeric thresholds first and may then remove a secondary filter. Check the **Similar** label before relying on the results. Server limits and Retry-After pauses still apply.

### Currency and icon prices

Keep the grid still during the scan. The subtotal includes only stacks with both a known quantity and a price. **/u** means per unit, **?** means multiple candidates and **—** means no price. Shared icons cannot reliably identify variants. Labels expire after 30 seconds. Scan again after moving items or scrolling. In a browser, **Asking Price** conversions exclude fees.

Choose **Settings → Prices · F6 → Currency icons** or **Abbreviations**. Abbreviations appear while icons load. Listings retain the seller’s currency. Name-based estimates use [poe.ninja](https://poe.ninja/poe2/).

The separate **Icon prices** tool can scan a PNG, JPEG or WebP screenshot. With its optional shortcuts enabled, **F7** scans the monitor under the pointer or hides the labels. For a text-only lookup use **By name** with the exact English currency name. **Waystone** highlights matching map text and shows the tier when available.

### Capture and troubleshooting

**Local / Steam** requests one copy from the game with Ctrl+C. This replaces the clipboard contents. OrbScope does not monitor the clipboard continuously. F2 and F3 are alternative shortcuts. Screen OCR can help with grids and tooltips when copying fails.

**GeForce NOW and browser OCR** read the primary Windows monitor on demand. Windows OCR and bundled Tesseract process the capture locally. The app does not upload the screenshot. Point at the item name, away from the asking price. Increase UI scale if small text or overlapping panels cause errors. OCR can miss modifiers or misread numbers.

The floating bar appears while PoE is open locally or detected in the GeForce NOW app. It hides when the session ends and returns when you start another session. It shows your league, currency, shortcuts and capture status. Drag to reposition, left-click to reopen OrbScope or right-click for delayed OCR. **Settings** controls opacity, themes, shortcuts and visibility. Preferences are stored in `%LOCALAPPDATA%\OrbScope\settings.json`.

| Status | What to try |
| --- | --- |
| OCR ready | Trigger a scan. This status means OCR is available. |
| Blank capture | Check the primary monitor and switch to borderless mode. |
| No OCR match / Multiple items | Enlarge a single tooltip and point at its text. |
| Hotkeys busy | Change shortcuts or close the conflicting app. |
| Awaiting game | Try delayed OCR. If needed, allow OCR in other windows in Settings. Avoid triggering it over private content. |

### Optional installation and relay

For a per-user installation, close OrbScope and run the following in PowerShell from the extracted folder. If scripts are restricted, use the portable executable.

    .\Installa.ps1 -Mode Verify
    .\Installa.ps1 -Mode Install

The installer uses `%LOCALAPPDATA%\Programs\OrbScope`. To update manually, verify the new package and repeat installation. Use **Remove** to uninstall or **Migrate** when upgrading an installed EE2-GFN 0.2.0 copy.

**Relay tools** is optional. Test **Local relay** with the example item in a browser on the same PC. **Steam relay** requires [cloudflared](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/). Open the temporary link in Steam, copy an item in the game and paste it into the page. Anyone with the link can submit items. Keep it private and close the session when finished.

### Build and credits

The [Windows workflow](.github/workflows/windows.yml) pins dependencies, runs tests and verifies the package. See [build commands](#sorgenti-e-build), the [EE2 revision](upstream/ee2.lock), [EE2 license](upstream/EE2-LICENSE), [MaxOverlay OCR attribution](upstream/MAXOVERLAY-LICENSE) and [OrbScope license](LICENSE). A push to main with a new project version publishes a verified ZIP and checksum. Existing releases are preserved.

OrbScope is an independent prototype, unaffiliated with GGG, NVIDIA or Kvan7. Automated tests cannot guarantee live game or market compatibility.

---

## Italiano

### Aggiornamenti tra le release

Per ricevere le versioni stabili lascia attivo **Settings → Auto-update from GitHub**. Per ricevere anche le build del ramo principale che superano i test automatici, attiva **Updates → Include tested builds between releases**. Le build condividono una sola pre-release GitHub chiamata **rolling**. Il quarto numero della versione identifica la build. Il canale beta controlla gli aggiornamenti ogni 15 minuti anche in attesa del gioco. Le build verificate vengono installate alla chiusura o automaticamente durante l’attesa. Il canale stabile controlla all’apertura e ogni sei ore. Se disattivi il canale, la build installata resta in uso fino alla prossima versione stabile.

[English](#english) · [Scarica OrbScope per Windows 11 x64](https://github.com/germypan/germypan-Exiled-Exchange-2-GFN/releases/latest)

### Perché è nato OrbScope

Volevamo controllare i prezzi in Path of Exile 2 allo stesso modo, sia sul client nativo sia in streaming su GeForce NOW. Il primo ostacolo era leggere i dati dell’oggetto. Sul client nativo un pricer può leggere il testo che il gioco copia negli appunti. Su GeForce NOW quel testo può restare sul computer remoto, senza arrivare al PC di chi gioca.

Da qui è nata l’idea di riunire in un unico overlay le funzioni di diversi pricer. OrbScope integra il sistema di lettura degli oggetti e i filtri di ricerca di Exiled Exchange 2, adatta il metodo OCR di MaxOverlay per leggere le descrizioni a schermo e usa le quotazioni di poe.ninja per le valute. Passando dal client nativo a GeForce NOW cambia il modo in cui OrbScope legge i dati, ma puoi usare gli stessi tasti per confrontare gli annunci e stimare il valore delle pile di valuta.

### OrbScope · Prezzi PoE2 — 0.6.53

Attiva **Settings  >  Start with Windows** per avviare OrbScope nell'area di notifica al tuo accesso a Windows. La finestra si apre quando avvii PoE in locale o quando il nome del gioco appare nel titolo dell'app GeForce NOW. Fai doppio clic sull'icona per aprirla manualmente. Prima di installare o disinstallare manualmente scegli **Exit until next sign-in** dal menu dell'icona. Advisor si apre accanto all'overlay quando c'è spazio.

- Ctrl+Alt+D legge via OCR i modificatori e le ricompense dei Remnant di Expedition. Sul client nativo interviene se la copia non restituisce un oggetto. Verificato con un tooltip simulato, da provare in gioco.
- Ctrl+Alt+S riconosce i cinque Wombgift. Aggiunte le quotazioni degli Idols e la ricerca Trade per i Wombgift senza quotazione.
- 683 icone integrate per 746 voci dello scambio. Alcuni livelli condividono la stessa immagine. Le voci senza prezzo restano escluse dal totale.

Usa la rotella su **Min** e **Max** per regolare i filtri. Con **Shift** il passo è 10. La colonna **Tier** mostra i livelli disponibili.

Puoi digitare **Min** e **Max** anche fuori dai limiti della barra. I tier disponibili compaiono accanto alle mod.

Sul client nativo punta una valuta per valutarne lo stack. Per tutta la griglia, sposta il cursore fuori dagli oggetti prima di premere la scorciatoia Currency.

Usa **Catalog** per cercare tra 4.446 voci per nome, base o categoria. Seleziona **Fragments** per frammenti e chiavi. **Search prices** cerca nella lega selezionata senza filtri sulle mod.

**OrbScope è autonomo su Windows 11 x64.** Non servono Exiled Exchange 2 (EE2), Node.js o .NET installati. Il parser e i filtri di EE2 1.0.104 sono integrati. OrbScope mostra gli annunci nella propria finestra e usa poe.ninja per le quotazioni per nome.

**OCR nel browser:** punta il nome dell’oggetto, non la valuta richiesta dal venditore. OrbScope distingue le colonne del mercato e riconosce STR, DEX e INT anche in maiuscolo. Una lettura incompleta non deve sostituire l’oggetto puntato con la valuta del prezzo.

**Menu EE2 nella finestra dei prezzi** — Instant cerca annunci ad acquisto immediato. Per le altre modalità scegli Available, Online o Any. Quando disponibili, Pseudo confronta i valori aggregati e Base Item restringe la ricerca alla base. EE2 default mods usa la selezione iniziale del preset. All visible mods attiva tutti i modificatori visibili. Stat range regola la tolleranza usata da EE2, entro i limiti disponibili.

Cambiare preset, selezione o tolleranza reimposta le modifiche individuali. Cambiare modalità di annuncio o raggruppamento conserva i valori inseriti. Reset ripristina le opzioni iniziali. Con zero annunci OrbScope può ampliare la ricerca in due passaggi, rispettando le pause del server. I risultati simili sono indicati con Similar. Se un raro non ha modificatori preselezionati, scegli quelli utili e premi Apply filters.

**Stato:** prototipo. I test automatici non certificano la compatibilità con il gioco, il browser di Steam o il mercato reale. Non è un prodotto ufficiale di GGG, NVIDIA o Kvan7.

[Scarica l’ultima release per Windows](https://github.com/germypan/germypan-Exiled-Exchange-2-GFN/releases/latest) · In **Assets** scegli il file `OrbScope-…-win-x64.zip`, non l’archivio dei sorgenti.

## Trasparenza dei risultati

In Settings, Item opacity (%) regola la finestra degli oggetti dal 65 al 100% (predefinito 88%). Other opacity (%) regola separatamente barra, notifiche e stime.

## Primo avvio e guida

Al primo avvio scegli PoE2 locale / Steam oppure GeForce NOW. I profili già salvati restano invariati. In Settings puoi riaprire Play mode e confermare con Save. Guide mostra le scorciatoie configurate e spiega i prezzi, i filtri e la scansione.

## Metodo di lettura

Per il client locale e Steam usa Ctrl+Alt+D per gli oggetti e Ctrl+Alt+S per le valute. In modalità nativa OrbScope invia il rilascio della scorciatoia prima di Ctrl+C. In Settings → Local / Steam puoi selezionare F2 e F3 come alternativa. I tasti funzione già salvati restano attivi.

In Settings, PoE2 local / Steam usa Native · Ctrl+C per entrambi i comandi: una copia dal gioco per l’oggetto puntato. Screen OCR è facoltativo per vedere i prezzi sulle icone locali. GeForce NOW e browser hanno interruttori OCR separati e non usano gli appunti.

## Valute in sovrimpressione

Nel browser, **Ctrl+Alt+S** converte anche i prezzi degli annunci in inglese (Asking Price) sul monitor principale. Ogni etichetta riporta il valore della quantità richiesta, escluse le commissioni. **F6** cambia unità. Ripeti la scansione dopo aver fatto scorrere la pagina.

Apri una griglia di inventario sul monitor principale e premi **Ctrl+Alt+S** (o il tasto Currency configurato). Lascia ferma la griglia durante il primo caricamento. Il riconoscimento delle icone e la lettura OCR delle quantità sono attivi anche sul client nativo. Il subtotale include solo gli stack con quantità e prezzo riconosciuti. /u indica il prezzo unitario. Il simbolo ? indica candidati multipli, — un prezzo assente. **F6** cambia e salva la valuta di riferimento (Exalted → Chaos → Divine → Exalted) senza una nuova scansione. Ripeti la scorciatoia Currency per chiudere. Le etichette scadono dopo 30 secondi e non seguono gli spostamenti delle icone. Senza icone riconosciute resta disponibile la lettura del tooltip.

La finestra degli oggetti adatta lo spazio ai modificatori e salva le dimensioni manuali. La colonna **Source** distingue le rune (Augment), le varianti (Variant) e la corruzione (Corrupted).

In **Settings → Prices · F6** scegli **Currency icons** per visualizzare le icone di Divine, Exalted e Chaos oppure **Abbreviations** per le sigle. Premi **Save**. Le sigle restano visibili finché le icone di poe.ninja non sono disponibili.

## Barra flottante

La barra è attiva per impostazione predefinita. Si nasconde alla fine della sessione e ricompare quando OrbScope rileva PoE in locale o su GeForce NOW. Appare in alto sul monitor principale, anche con la finestra principale ridotta a icona o i risultati chiusi. Mostra la lega, lo stato della lettura e le due scorciatoie. Durante la cattura si nasconde brevemente per non finire nell’immagine. Dopo la lettura mostra il motore utilizzato o l’esito per la durata delle notifiche. **OCR ready** significa che la lettura è disponibile, non che sia in corso una scansione continua.

Trascina la barra per spostarla: la posizione viene salvata. Un clic sinistro riapre OrbScope. Un clic destro avvia la scansione: hai tre secondi per tornare con il mouse sull’oggetto. Per nasconderla, disattiva **Settings → Show floating status bar** e premi **Save**. **Restore defaults** ripristina la posizione iniziale. La barra usa il tema e l’opacità dell’overlay. Per vederla sopra il gioco, usa la modalità finestra senza bordi.

**GeForce NOW:** se **OCR ready** non cambia con Ctrl+Alt+D, usa il clic destro per provare la cattura senza tastiera. **Blank capture** indica che Windows ha restituito un’immagine vuota; **No OCR match** indica che non è stato riconosciuto un oggetto. Con **Hotkeys busy**, cambia lettera in Settings o chiudi l’altro programma che usa la combinazione. Se vedi **Awaiting game** mentre lo stream è in primo piano, puoi attivare **Settings → Allow OCR shortcut in other windows (no clipboard)**. È disattivata per impostazione predefinita: se la attivi, la scorciatoia può avviare l’OCR anche in altri programmi. Non usare la scorciatoia su contenuti privati.

**Prova con un’immagine nel browser:** apri un singolo riquadro di PoE2 in inglese a dimensione leggibile sul monitor principale, punta il testo e premi **Ctrl+Alt+D** per un oggetto o **Ctrl+Alt+S** per una valuta. Su Chrome, Edge, Firefox, Brave, Opera, Vivaldi e Chromium è attivo **Settings → Allow OCR in browsers (no clipboard)**. Disattivalo se non vuoi usare la scorciatoia nel browser. L’opzione per tutte le altre finestre resta separata e disattivata di default. La barra mostra **Browser OCR** quando la scorciatoia è pronta nel browser. Su pagine con più oggetti, punta il riquadro desiderato. **Multiple items** significa che non è stato possibile scegliere: ingrandisci l’immagine o aprila da sola. La cattura avviene solo su richiesta, sul monitor principale; non usa gli appunti. Evita di attivarla su contenuti privati.

**Pannello dei risultati:** con **Settings → Results in game → Filters and listings**, l’overlay si apre anche per le stime di poe.ninja, prima della risposta del servizio. Per le valute mostra il prezzo unitario, per l'equipaggiamento mostra filtri e annunci. **Hide** nasconde il pannello, **Results** lo riapre. La finestra principale viene ridotta a icona durante la scansione se è sul monitor principale, per non rileggere il testo della ricerca precedente.

## Settings

Apri **Settings** in alto a destra. Scegli due lettere diverse per Items e Currency (Ctrl+Alt, esclusa C), la valuta per le stime di poe.ninja, il tema e la modalità di visualizzazione. Gli annunci mantengono la valuta del venditore. **Price notification only** mostra il primo prezzo senza aprire il pannello in gioco; **Results** permette comunque di consultare gli annunci. Regola l’opacità (65–100%) e la durata delle notifiche (2–20 s). Puoi disattivare il riconoscimento per icona su GFN e mantenere la finestra principale in primo piano.

**Save** applica subito i cambiamenti. **Restore defaults** ripristina le opzioni della finestra dopo il salvataggio, senza cambiare la lega. La lega e le preferenze sono salvate in `%LOCALAPPDATA%\OrbScope\settings.json`. Se la lega non è più disponibile l’app ne sceglie una disponibile. Nessun testo degli oggetti o link di sessione viene salvato. **Relay tools** mostra i controlli facoltativi per il relay. In `Previews` trovi le schermate generate con dati di prova su Windows.

## Intervalli dei modificatori

In **Results** attiva **Use** e imposta **Min** e **Max**. Se è impostato un solo limite e la barra è disponibile, puoi trascinarla per modificarlo. Per rimuovere un limite cancella il valore. Premi **Apply filters** per aggiornare i risultati oppure **Reset** per ripristinare i filtri iniziali.

**Open trade** apre la ricerca con i filtri correnti. Maiusc + clic copia il link. **Listed** mostra il tempo trascorso dall’indicizzazione.

Le etichette **Prefix** e **Suffix** compaiono solo se le fonti del modificatore concordano. Un totale aggregato di EE2 filtra il totale, non il singolo affisso. Su GFN le informazioni sul tipo di affisso possono mancare: puoi comunque impostare i limiti numerici.

## Ricerca automatica

Su GFN e browser usa **Ctrl+Alt+D** per gli oggetti (anche gemme, carte e Waystone), **Ctrl+Alt+S** per le valute. Le due scorciatoie controllano la categoria del riquadro puntato prima di cercare. Se il tipo non è riconosciuto non viene usato il prezzo di un’icona. **OCR · 3 s** e il clic destro sulla barra restano generici, come l’incolla manuale. Un profilo precedente con S assegnata agli oggetti passa a D per gli oggetti e S per le valute.

1. Avvia **OrbScope.exe**, controlla la lega (l’app sceglie in automatico una lega non Hardcore, se disponibile) e imposta PoE2 in inglese. **In-game shortcuts** è attivo per impostazione predefinita. OrbScope non registra più Ctrl+D. Non avviare le app come amministratore.
2. **PoE2 locale:** punta l’oggetto e premi **Ctrl+Alt+D** (oppure **Ctrl+Alt+S** per una valuta). OrbScope richiede una sola copia al gioco, legge il nuovo testo e avvia la ricerca. Non legge gli appunti in continuo e non ripristina il contenuto precedente.
3. **GeForce NOW:** usa la finestra senza bordi. Quando il tooltip è visibile, premi **Ctrl+Alt+D** (oppure **Ctrl+Alt+S** per una valuta). OrbScope cattura **solo il monitor principale di Windows** una volta e cerca nel tooltip nome, base e modificatori con OCR in inglese. Prova prima Windows OCR con il metodo di MaxOverlay (inglese, altrimenti lingua del profilo Windows), poi Tesseract integrato sulla stessa immagine se il primo tentativo non riconosce l’oggetto. Il motore usato compare accanto al nome. I nomi delle basi sono riconosciuti anche se l’icona è assente. Le righe di prezzo, ad esempio B/O 1 Chaos, non sono un oggetto. Non richiede Steam, tunnel o pacchetto OCR di Windows. Le immagini non sono salvate né inviate a un server. Se il testo non è leggibile, tenta una stima per icona solo per voci univoche del catalogo. Non viene stimato un raro sulla sola base.
4. **Results** mostra fino a 10 annunci. Verifica gli affissi riconosciuti, soprattutto su GFN: l’OCR può perdere righe o interpretare male un valore. Usa **Apply filters** per rifare la ricerca. Una stima per unità da poe.ninja non è un prezzo di vendita garantito.
5. Se l’overlay non compare, prova la modalità senza bordi, verifica che il client nativo sia in primo piano e che nessun altro programma usi le scorciatoie scelte. Se il tooltip è piccolo, aumenta la scala dell’interfaccia. La scheda Steam è una modalità di riserva facoltativa.

**OCR · 3 s** avvia la lettura anche se il client non è identificato. Punta l’oggetto sul monitor principale entro tre secondi. Controlla in Impostazioni di Windows → Sistema → Schermo quale display è principale. Se il puntatore è altrove, OrbScope cerca il tooltip sul principale senza acquisire gli altri schermi. La scansione di icone F7 è separata e continua a usare il display sotto il mouse.

Il catalogo automatico resta in memoria fino a dieci minuti. Una nuova ricerca annulla quella precedente. Dopo due minuti il testo ricevuto scade. Non occorre aprire il bridge per usare Ctrl+Alt+D.

**Da EE2-GFN a OrbScope:** per aggiornare un’installazione della 0.2.0 usa [la modalità Migrate](docs/INSTALLAZIONE.md). Per una prova portatile apri OrbScope.exe.

## Modalità manuale facoltativa

Estrai il pacchetto e consulta [installazione e aggiornamenti](docs/INSTALLAZIONE.md). Copia il contenuto di [ESEMPIO.txt](docs/ESEMPIO.txt) e premi **Paste item**. Questa azione legge gli appunti locali su richiesta. La ricerca parte subito. Puoi anche scegliere:

- **By name** per una valuta in inglese. Scegli la lega e carica i prezzi: non servono le immagini. Il nome deve corrispondere esattamente a una voce di poe.ninja. La stima viene mostrata nella nostra app, non usa il motore trade di EE2.
- **Copy text** per copiare il testo senza rimuoverlo. **Retry** ripete la ricerca con i filtri iniziali.
- **Waystone** per il testo inglese delle mappe. Mostra il tier quando disponibile e segnala le righe che contengono le parole indicate. Non assegna automaticamente una difficoltà e non sostituisce i profili di EE2.

I dati in attesa scadono dopo due minuti. Ogni ricezione ha un numero. Lo stesso testo ripetuto viene segnalato; se arriva un altro oggetto prima della copia, il bridge chiede di ricontrollare l'anteprima. La sessione Steam verifica l'indirizzo con HEAD e si chiude dopo tre errori consecutivi. Il link non viene riutilizzato.

## Icon prices · senza tunnel

1. Apri **Icon prices**. Seleziona la lega in cui giochi, poi premi **Carica prezzi**. Attendi il numero di icone e l’ora di caricamento. Ripeti per aggiornare i dati. Il catalogo è temporaneo e resta in memoria.
2. Per un test senza gioco usa **Apri immagine** e scegli uno screenshot PNG, JPEG o WebP dell’intero schermo. I risultati compaiono nell’elenco. Per la prova dal vivo attiva le scorciatoie opzionali, apri l’inventario, sposta il cursore fuori dalla griglia ma resta sullo stesso monitor e premi **F7**. In alternativa usa **Scansiona tra 3 s** e torna al gioco.
3. **F6** cambia valuta (Exalted, Chaos, Divine); **F7** chiude i prezzi o avvia una nuova scansione se sono nascosti. L’overlay si chiude dopo 30 secondi. L’elenco resta disponibile finché non cambi lega, aggiorni i dati o esegui una nuova scansione.

La cattura è singola, locale e riguarda l'intero monitor sotto il puntatore, non soltanto GFN. Non viene inviata né salvata dall'app. Solo le richieste per leghe, prezzi e immagini di riferimento vanno a [poe.ninja](https://poe.ninja/poe2/). I prezzi sono stime **per singola unità**, non per pila, non offerte di vendita. Un intervallo con **?** indica più candidati; **—** indica assenza di prezzo. L’icona non identifica affissi, livelli o varianti con la stessa grafica. Per questi usa il bridge testuale.

**Leggi testo (OCR)** è separato dalla scansione iconografica. Usa Tesseract su un ritaglio da file o la lettura automatica sul monitor principale dopo 3 secondi. Controlla e correggi il nome prima di cercare. La quantità è indicativa, non moltiplica la stima. L’immagine non viene inviata al mercato. La ricerca diretta funziona anche senza il pacchetto OCR.

## Prima prova del bridge

1. Imposta PoE2 in inglese e seleziona la lega in OrbScope. Non occorre installare EE2.
2. Avvia OrbScope.exe, **Local relay**. Apri l'indirizzo di loopback nel browser sullo stesso PC. Incolla il contenuto di [ESEMPIO.txt](docs/ESEMPIO.txt). Verifica che il bridge mostri Exalted Orb.
3. Per la sessione reale, chiudi la prova locale. Seleziona **Steam relay** e il file [cloudflared per Windows x64](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/) scaricato dal produttore. Il programma non scarica o installa software. Vedi [procedura e diagnosi](docs/PROVA.md).
4. Nell’overlay Steam apri l’indirizzo privato. Copia un oggetto con Ctrl+C in PoE2. Torna alla pagina con Maiusc+Tab e incolla con Ctrl+V. L’invio avvia la ricerca sul PC. Per evitare Ctrl+V puoi attivare **Attiva lettura al ritorno in Steam** e concedere il permesso nel browser. La pagina legge gli appunti quando la abiliti e quando torna in primo piano, non in background. Solo un nuovo testo compatibile viene inviato. Se il browser non consente la lettura, usa Ctrl+V. Disattiva l’opzione o chiudi la pagina a fine sessione.

Il collegamento pubblico temporaneo è facoltativo e usa Cloudflare. Chi conosce il link può inviare oggetti. Non condividere l'indirizzo, non incollare dati personali e chiudi la sessione a fine prova. Copiare l'indirizzo o un oggetto sostituisce gli appunti. Il programma non li ripristina. Il percorso opzionale via browser richiede Steam. Non sono inclusi automatismi di chat, acquisto o vendita. Ctrl+Alt+D in locale richiede una sola copia su richiesta esplicita, mai per effetto di una scansione.

## Sorgenti e build

[Revisione EE2](upstream/ee2.lock) · [Licenza MIT](upstream/EE2-LICENSE). La build integra il parser, i filtri, gli indici inglesi e i dati di riferimento specs/data della revisione fissata. Non include l’interfaccia originale. L’adattatore attiva il parser compatto di EE2 per le sezioni senza intestazioni avanzate e sostituisce le dipendenze Electron. Il runtime Node x64 viene estratto in una cartella temporanea e verificato prima dell'avvio. Non scarica codice durante l'uso. Tesseract.js-core 6.0.0 e tessdata_fast 4.1.0 inglese sono integrati e verificati in fase di build. Le attribuzioni sono nello ZIP.

L’OCR posizionale è un adattamento di [MaxOverlay‑POE2](https://github.com/MaxDistroyer/MaxOverlay-POE2/blob/6765bdccb1b4e788070ca6e15e567082f23fd886/maxoverlay.py) v1.2.1, © 2026 MaxDistroyer, [MIT](upstream/MAXOVERLAY-LICENSE). I moduli C# e TypeScript leggono le coordinate delle parole e delimitano la colonna del tooltip. L’indice per parole confronta i nomi su una o due righe con il dizionario locale di EE2. La corrispondenza approssimata richiede un nome completo e un candidato nettamente migliore degli altri. Per un unico viene verificata la base. I numeri dei modificatori non vengono stimati. Non servono Python o MaxOverlay installati.

Per compilare su Windows, usa .NET SDK 8.0.428, Node 24.24.0 x64 e PowerShell 7. Recupera EE2 alla revisione indicata in upstream/ee2 e dalla root esegui:

    cd upstream/ee2/renderer
    npm ci --no-fund --no-audit
    npm run build
    npx --no-install vitest run specs/Parser
    cd ../../..
    node scripts/build-ocr.mjs
    node scripts/build-engine.mjs
    node tests/engine.test.mjs
    node tests/steam.test.mjs
    node tests/screen.test.mjs
    ./tests/verify.ps1
    dotnet restore src/Windows --locked-mode
    dotnet publish src/Windows -c Release -o publish --no-restore

Per la distribuzione usa il [workflow Windows](.github/workflows/windows.yml), che verifica anche le licenze, l’eseguibile e l’installer. [Analisi](docs/ANALISI.md) · [Roadmap](docs/ROADMAP.md) · [Licenza di OrbScope](LICENSE).

## Pubblicazione su GitHub

Per distribuire una nuova versione, aggiorna `Version` (X.Y.Z) e `FileVersion` (X.Y.Z.0) in `src/Windows/Windows.csproj` e invia le modifiche a `main`. Dopo la build e i test di Windows, GitHub Actions verifica lo ZIP e l’eseguibile, pubblica la release `vX.Y.Z` con il checksum e la imposta come ultima versione. Le pull request, gli avvii manuali e i rami separati non pubblicano. Se il numero coincide con quello della versione stabile, il pacchetto viene aggiunto al canale rolling.
