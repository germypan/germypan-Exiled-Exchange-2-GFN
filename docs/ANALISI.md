# Analisi tecnica · 24 dicembre 2026

## EE2 — base del progetto

[Kvan7/Exiled-Exchange-2](https://github.com/Kvan7/Exiled-Exchange-2/tree/a025aebee21c7cda8076186806df482bba791204), versione 1.0.104. MIT, attribuzione in upstream/EE2-LICENSE. AI_POLICY.md chiede di non utilizzare agenti o blocchi generati da LLM. Questo progetto non invia patch al repository originale. Compila il renderer intatto e usa l'app ufficiale esterna. Il bridge è indipendente e non eredita il sistema di aggiornamento di EE2.

- main/src/windowing/GameWindow.ts si aggancia al titolo della finestra, non al processo PoE2. Il titolo predefinito è Path of Exile 2; cambiarlo richiede riavvio. Il titolo GFN può variare in base a client e sessione.
- main/src/shortcuts/Shortcuts.ts richiede un nuovo testo agli appunti e invia la combinazione di copia. HostClipboard.ts elimina un oggetto già presente e attende un cambiamento per circa 500 ms. Perciò scrivere prima negli appunti e poi premere Ctrl+D è fragile.
- renderer/src/web/overlay/WidgetMenu.vue accetta un incolla manuale. handleItemPaste invia MAIN->CLIENT::item-text con target price-check e focusOverlay=true. PriceCheckWindow.vue usa parseClipboard e, se va a buon fine, accoda la richiesta dei prezzi. È il punto di integrazione scelto. Nessun accesso all'IPC privato.
- Parser.ts supporta più lingue ma non l'italiano nella revisione esaminata. Il bridge accetta solo il formato inglese. I dati dei modificatori restano interi. Per le Waystone l'analisi del parser è distinta dall'eventuale pannello di controllo mappe.
- [Download ufficiale](https://kvan7.github.io/Exiled-Exchange-2/download): GFN non è supportato direttamente. Il prototipo non cambia questa dichiarazione; il percorso manuale deve essere collaudato.

## Avonae — riferimento non incorporato

[GFNPoEPriceCheck-new](https://github.com/Avonae/GFNPoEPriceCheck-new/tree/f6dfba81cabd50ddb5a4846c70b0c54ba1995d1d). Nessuna licenza identificata nella revisione. Il README descrive Awakened PoE Trade, non un test di EE2 su PoE2. Lo script AutoIt apre Steam, incolla in un documento Google condiviso e recupera il testo con curl. Dipende da ritardi, posizioni del mouse e dalla struttura del documento. Disattiva la verifica TLS nel trasferimento e include comandi di chat e inviti. Non è stato eseguito né copiato. Da scartare per questo progetto.

## Minijinski — riferimento per il trasporto

[poe2-geforce-overlay](https://gitlab.com/Minijinski/poe2-geforce-overlay/-/tree/356c15716d88552bbb2a259285e91343776fa71d), MIT, copyright Minijinski 2026. relay/server.py espone una pagina di ricezione e un secondo servizio di controllo locale. La pagina intercetta l'incolla, riporta focus e conferme. windows/gfn_ee2.py gestisce la sequenza di tasti, attende il nuovo testo dopo la scorciatoia di EE2 e ripristina gli appunti. L'autore dichiara prove reali su macOS, non su Windows. I 18 test HTTP del relay originale sono passati localmente; non certificano la compatibilità GFN.
Il nostro bridge reimplementa il concetto in C# e non usa l'agente Windows né il codice originale. Un solo servizio in loopback, nessuna API di lettura degli oggetti, niente simulazione dei tasti. L'utente conferma ogni copia. Il rischio residuo è il testo vecchio negli appunti remoti: il nome mostrato è un controllo umano, non una garanzia.

## Nokranger — riconoscimento visivo

[poe-price-check](https://github.com/nokranger/poe-price-check/tree/5d7eefb616691c3d74e38988a7a24dbb641cd5af), MIT, copyright Nokranger 2026. capture.py e ocr/windows_ocr.py usano acquisizione locale e Windows.Media.Ocr. matcher.py, normalizer.py e clip_price.py distinguono approssimazione OCR da corrispondenza esatta del testo. Prezzi da poe.ninja, anche ricerca trade per casi specifici. Utile per valute e nomi riconoscibili, non equivalente al parser di EE2: una cifra o una riga di affisso errata può cambiare la stima. L’OCR non è stato incorporato.

## Verifiche e limiti

Compilazione del renderer EE2 con Node 24, 403 test originali del parser, 45 verifiche del bridge e confronto di 7 oggetti con parseClipboard, incluso l'esempio di valuta. Build win-x64 con SDK .NET 8.0.428, runtime 8.0.34. Prove eseguite su Linux. Non verificati: applicazione Windows, appunti nativi, browser Steam, rete Cloudflare, aggancio GFN e mercato live. Nessun test automatico esegue azioni di gioco.

Il Quick Tunnel è un servizio di prova, non una garanzia di disponibilità. Il token casuale protegge l'accesso ma chi possiede il link può inviare testo. Il server accetta solo testo di forma compatibile, non autentica l'oggetto. Non conserva un archivio. Il browser può conservare il link nella cronologia; a fine sessione l'indirizzo viene invalidato. Gli appunti del PC restano sotto il controllo dell'utente.

## 0.0.2 — identificazione e prezzi

Il riferimento è [icon_match.py](https://github.com/nokranger/poe-price-check/blob/5d7eefb616691c3d74e38988a7a24dbb641cd5af/poe_price/icon_match.py), MIT. La riscrittura C# usa voti sugli spigoli della griglia, estensione sulle celle colorate e correlazione RGB su miniature 16×16, ignorando trasparenza e angoli con quantità o livelli. Non include modelli, immagini di gioco o OCR. Licenza di Nokranger e avvisi di SkiaSharp 3.119.4 in upstream/. Griglie a dimensione variabile, compressione e tooltip possono impedire la lettura. Non si identificano oggetti di più celle.

Dati da poe.ninja, endpoint PoE2 data/index-state ed economy/exchange/current/overview per Currency, Essences, Runes, Ritual, Fragments, SoulCores e UncutGems. Si usa primaryValue con core.primary e core.rates, non un prezzo fissato nel codice. L’app scarica immagini WebP esclusivamente da assets.poe.ninja/poe2/items/ a richiesta, con quattro download concorrenti e cache in memoria. L’API esterna può cambiare; sono segnalate categorie e immagini mancanti. Le immagini condivise tra varianti restano ambigue. La stima non sostituisce la ricerca EE2.

Prova locale offline: 391 modelli decodificati da un campione di dati della lega Conquerors of Wraeclast e 10 celle con candidati nell’immagine docs/bag.png di Nokranger (1916×990, controller). Tra questi Vaal Orb, Divine Orb e Orb of Chance. Le varianti Exalted e Chaos hanno lo stesso URL d’immagine. Le schermate divine.png, chaos.png ed exalt.png senza inventario aperto non hanno prodotto risultati. Non è un test statistico di precisione; immagini, prezzi e screenshot non sono inclusi. Restano da provare acquisizione, overlay, scorciatoie, DPI, monitor multipli, prestazioni e rete in una sessione Windows 11/GFN reale.

## 0.2.0 — separazione dei flussi

La verifica di integrazione usa la revisione EE2 indicata in upstream/ee2.lock. Il test estrae dodici esempi inglesi, confronta parseClipboard prima e dopo il passaggio HTTP e verifica i contenuti. La rilevazione di altre lingue si limita alle due intestazioni, non traduce il testo. Il pulsante di incolla locale richiede un'azione esplicita. Il controllo prezzo per nome usa gli stessi dati di poe.ninja del modulo icone, ma senza dipendere da un'immagine. Non esiste un proxy di ricerca trade nel bridge.

Il filtro Waystone confronta stringhe letterali inserite dall'utente, non valuta il rischio di una mappa. Nel renderer EE2 il campo di incolla punta a price-check; la verifica delle mappe rimane una funzione distinta. Le regole non vengono salvate. Windows.Media.Ocr legge un'immagine o un ritaglio a richiesta con en-US. Il testo richiede conferma, non viene interpretato come affisso e non è copiato automaticamente. Il test di avvio della build crea le finestre principali e un bitmap SkiaSharp, senza aprire un gioco o effettuare ricerche.

L'installer facoltativo per utente verifica SHA256 dell'eseguibile, rifiuta modifiche inattese e prevede la rimozione manuale. Le dipendenze NuGet e npm sono bloccate; la build non è una garanzia di identità binaria tra runner. Nessuna firma di distribuzione. Prima di considerare il prototipo adatto all'uso quotidiano occorre provare la cattura Windows, il supporto OCR installato, gli appunti remoti, il browser Steam, il tunnel e l'integrazione con EE2 aperto sul titolo esatto di GFN.


## 0.2.2 — ricerca su richiesta

La finestra principale avvia una ricerca per ogni nuova ricevuta, anche da Steam. Il controllo della ricevuta e l’annullamento impediscono di presentare risultati scaduti. La modalità in gioco è facoltativa. Ctrl+Alt+D è registrato solo con un client riconosciuto in primo piano; il percorso locale invia un singolo Ctrl+C dopo il rilascio dei tasti. Nessuna sequenza viene inviata in GFN. Il percorso remoto non usa la memoria del gioco.

In EE2 1.0.104 il campo del menu ha il segnaposto inglese Price check (Ctrl + V). OrbScope prova a impostare il valore del solo campo vuoto e visibile con Windows UI Automation. La conferma è lo svuotamento del campo, non l’esito di mercato. Se la finestra non espone il controllo resta la procedura manuale. Non sono usati IPC privati. Il browser Steam può negare la lettura degli appunti o non notificare il ritorno in primo piano. Vedi PROVA.md. Le indicazioni precedenti descrivono le versioni storiche.

## 0.3.0 — ricerca autonoma

Sostituisce il passaggio a EE2 della 0.2.2. Il parser, i filtri e i dati inglesi sono compilati in un modulo eseguito da Node incluso nel pacchetto. La build adatta in memoria Parser.ts per usare parseModifiersPoe2 anche nel formato breve. I dati di fallback vengono dalle fixture della revisione fissata. Il testo completo viene analizzato sul PC; la richiesta al mercato contiene i filtri, non gli appunti. Il client interroga gli endpoint web trade2 senza account, limita la frequenza e mostra fino a 10 annunci. Le risposte del mercato sono simulate nei test; disponibilità e dati attuali non sono garantiti. Nessuna equivalenza completa con i widget di EE2.

## 0.4.0 — Ricerca senza passaggi manuali

In locale l’app richiede una sola copia al gioco e legge gli appunti soltanto durante quella richiesta. Su GFN usa una cattura del monitor, isola la zona del tooltip e riconosce le righe con Tesseract.js-core e tessdata_fast inglese inclusi. Il testo ricostruito viene interpretato con le tabelle e i filtri di EE2. La cattura non viene salvata o trasmessa. Nella finestra dei risultati possono comparire affissi o valori parziali: non tutte le righe mancanti sono rilevabili. Il test automatico riproduce una schermata sintetica e non controlla il client reale. I bridge locale e Steam restano opzioni manuali.

## 0.6.1 — OCR posizionale

Adattamento di _ocr_async, run_ocr_fullscreen e resolve_fullscreen da [MaxOverlay-POE2 v1.2.1](https://github.com/MaxDistroyer/MaxOverlay-POE2/blob/6765bdccb1b4e788070ca6e15e567082f23fd886/maxoverlay.py), © 2026 MaxDistroyer, MIT. MaxOverlayOcr.cs usa Windows.Media.Ocr in inglese su un’immagine in memoria, ingrandita 2× se consentito dalla dimensione massima. screen.ts usa i rettangoli delle parole e i limiti di colonna e distanza di MaxOverlay con il dizionario locale di EE2 anziché una somiglianza approssimativa. La prima lettura non convalidata passa al riconoscimento Tesseract già incluso, senza nuova cattura. L’immagine non è inviata a servizi esterni.

Le prove automatiche verificano i rettangoli simulati e il percorso di riconoscimento su una schermata sintetica. Il motore nativo dipende dalle lingue OCR installate sul sistema, per cui la prova può usare il motore di riserva.
