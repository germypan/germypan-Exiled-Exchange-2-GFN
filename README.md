# OrbScope · Prezzi PoE2 — 0.2.2

OrbScope è un’app indipendente per Windows 11 x64. La ricerca parte quando riceve un oggetto valido. Usa poe.ninja per le quotazioni per nome ed Exiled Exchange 2 (EE2), installato separatamente, per gli affissi. Il modulo Icone e prezzi non richiede Steam, EE2 o un tunnel.

**Stato:** prototipo. Le prove automatiche verificano la logica, non il gioco, il browser di Steam, il mercato o il pannello EE2 reale. Non è un prodotto ufficiale di GGG, NVIDIA o Kvan7.

[Scarica l’ultima release per Windows](https://github.com/germypan/germypan-Exiled-Exchange-2-GFN/releases/latest) · In **Assets** scegli il file `OrbScope-…-win-x64.zip`, non l’archivio dei sorgenti.

## Ricerca automatica

1. Apri OrbScope.exe. Scegli la lega nella finestra principale e attiva **Ctrl+D / Ctrl+C in gioco**. La casella è disattivata all’avvio. L’incolla manuale e la ricezione da Steam avviano la ricerca anche con la casella disattivata.
2. **PoE2 locale:** punta l’oggetto e premi Ctrl+C. OrbScope controlla il numero di sequenza degli appunti solo mentre il gioco è in primo piano e accetta solo un nuovo oggetto. In alternativa Ctrl+D, se libero, richiede una sola copia con Ctrl+C. Non viene ripristinato il contenuto precedente. Se EE2 usa già Ctrl+D, lascialo a EE2 o cambia la sua scorciatoia. Non avviare le app come amministratore.
3. **GFN:** in finestra senza bordi, punta l’oggetto e premi Ctrl+D. Viene catturato una sola volta il monitor sotto il mouse. Prima cerca un nome univoco nel tooltip con Windows OCR inglese, poi un’icona nella cella sotto il puntatore. Una stima per nome o icona non valuta gli affissi. La cattura non viene salvata o trasmessa. La prima ricerca può richiedere più tempo per caricare il catalogo. Il client può avere nomi di processo diversi da quelli riconosciuti.
4. **Rari, unici e altri oggetti con modificatori:** con testo completo, OrbScope prova a compilare il campo visibile e vuoto **Price check (Ctrl + V)** di EE2 in inglese tramite l’accessibilità di Windows. Avvia EE2 con il pulsante di OrbScope, imposta la stessa lega e lingua in EE2 e PoE2, apri il pannello con Maiusc+Spazio se necessario. La ricerca attende brevemente il campo. Non viene letto il prezzo di EE2: controlla il suo pannello. Se il campo non è esposto, usa **Copia per EE2** e incolla manualmente. L’integrazione non modifica EE2.
5. **GFN con Steam, testo completo:** segui la procedura del bridge qui sotto. Il browser Steam deve avere accesso agli appunti della sessione remota. Non condividere l’indirizzo.

Il catalogo automatico resta in memoria fino a dieci minuti, separato da quello del modulo Icone e prezzi. Se cambi lega, verifica anche la selezione in EE2. I prezzi per nome sono per unità. Con una nuova ricerca si annulla quella precedente. Il risultato in sovrimpressione scompare dopo pochi secondi.

**Da EE2-GFN a OrbScope:** per aggiornare un’installazione della 0.2.0 usa [la modalità Migrate](docs/INSTALLAZIONE.md). Per una prova portatile apri OrbScope.exe.

## Prima prova senza OCR, senza Steam e senza tunnel

Estrai il pacchetto e consulta [installazione e aggiornamenti](docs/INSTALLAZIONE.md). Copia il contenuto di [ESEMPIO.txt](docs/ESEMPIO.txt) e premi **Incolla oggetto**. Solo questa azione legge gli appunti locali. La ricerca parte subito. Puoi anche scegliere:

- **Stima per nome** per una valuta in inglese. Scegli la lega e carica i prezzi: non servono le immagini. Il nome deve corrispondere esattamente a una voce di poe.ninja. La stima viene mostrata nella nostra app, non usa il motore trade di EE2.
- **Copia per EE2** per la ricerca completa con filtri e affissi. La grafica e il motore restano quelli di EE2 installato separatamente. **Avvia EE2** permette di scegliere l'eseguibile originale. Usa questa modalità manuale se il campo Price check non è accessibile.
- **Waystone** per il testo inglese delle mappe. Mostra il tier quando disponibile e segnala le righe che contengono le parole indicate. Non assegna automaticamente una difficoltà e non sostituisce i profili di EE2.

I dati in attesa scadono dopo due minuti. Ogni ricezione ha un numero. Lo stesso testo ripetuto viene segnalato; se arriva un altro oggetto prima della copia, il bridge chiede di ricontrollare l'anteprima. La sessione Steam verifica l'indirizzo con HEAD e si chiude dopo tre errori consecutivi. Il link non viene riutilizzato.

## Icone e prezzi · senza tunnel

1. Apri **Icone e prezzi**. Seleziona la lega in cui giochi, poi premi **Carica prezzi**. Attendi il numero di icone e l’ora di caricamento. Ripeti per aggiornare i dati. Il catalogo è temporaneo e resta in memoria.
2. Per un test senza gioco usa **Apri immagine** e scegli uno screenshot PNG, JPEG o WebP dell’intero schermo. I risultati compaiono nell’elenco. Per la prova dal vivo attiva le scorciatoie opzionali, apri l’inventario, sposta il cursore fuori dalla griglia ma resta sullo stesso monitor e premi **F7**. In alternativa usa **Scansiona tra 3 s** e torna al gioco.
3. **F6** cambia valuta (Exalted, Chaos, Divine); **F7** chiude i prezzi o avvia una nuova scansione se sono nascosti. L’overlay si chiude dopo 30 secondi. L’elenco resta disponibile finché non cambi lega, aggiorni i dati o esegui una nuova scansione.

La cattura è singola, locale e riguarda l'intero monitor sotto il puntatore, non soltanto GFN. Non viene inviata né salvata dall'app. Solo le richieste per leghe, prezzi e immagini di riferimento vanno a [poe.ninja](https://poe.ninja/poe2/). I prezzi sono stime **per singola unità**, non per pila, non offerte di vendita. Un intervallo con **?** indica più candidati; **—** indica assenza di prezzo. L’icona non identifica affissi, livelli o varianti con la stessa grafica. Per questi usa il bridge testuale.

**Leggi testo (OCR)** è separato dalla scansione iconografica. Usa Windows OCR in inglese su un file o su un ritaglio di schermo attorno al cursore dopo 3 secondi. Controlla e correggi il nome prima di cercare. La quantità è indicativa, non moltiplica la stima. Nessun testo OCR viene inviato a EE2. La ricerca diretta funziona anche senza il pacchetto OCR.

## Prima prova del bridge

1. Installa [EE2 originale](https://kvan7.github.io/Exiled-Exchange-2/download) e usa l'inglese sia in EE2 sia in PoE2. La versione di riferimento è 1.0.104. Scegli la tua lega in EE2.
2. Avvia OrbScope.exe, **Prova locale**. Apri l'indirizzo di loopback nel browser sullo stesso PC. Incolla il contenuto di [ESEMPIO.txt](docs/ESEMPIO.txt). Verifica che il bridge mostri Exalted Orb.
3. Per la sessione reale, chiudi la prova locale. Seleziona **Sessione Steam** e il file [cloudflared per Windows x64](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/) scaricato dal produttore. Il programma non scarica o installa software. Vedi [procedura e diagnosi](docs/PROVA.md).
4. Nell’overlay Steam apri l’indirizzo privato. Copia un oggetto con Ctrl+C in PoE2. Torna alla pagina con Maiusc+Tab e incolla con Ctrl+V. L’invio avvia la ricerca sul PC. Per evitare Ctrl+V puoi attivare **Attiva lettura al ritorno in Steam** e concedere il permesso nel browser. La pagina legge gli appunti quando la abiliti e quando torna in primo piano, non in background. Solo un nuovo testo compatibile viene inviato. Se il browser non consente la lettura, usa Ctrl+V. Disattiva l’opzione o chiudi la pagina a fine sessione.

Il collegamento pubblico temporaneo è facoltativo e usa Cloudflare. Chi conosce il link può inviare oggetti. Non condividere l'indirizzo, non incollare dati personali e chiudi la sessione a fine prova. Copiare l'indirizzo, il titolo o un oggetto sostituisce gli appunti. Il programma non li ripristina. Il percorso testuale non supporta Epic o GGG standalone. Non sono inclusi automatismi di chat, acquisto o vendita. Ctrl+D in locale richiede una sola copia su richiesta esplicita, mai per effetto di una scansione.

## Sorgenti e build

Il riferimento a EE2 è in [upstream/ee2.lock](upstream/ee2.lock). Il workflow estrae il codice originale in upstream/ee2 alla revisione indicata, senza modificarne l'app. Il test di integrazione aggiunge un test temporaneo, poi lo rimuove. Non sono inclusi gli asset di gioco o una copia dell'app di terze parti.

Con .NET SDK 8.0.428, da root:

    node tests/steam.test.mjs
    dotnet restore tests --locked-mode
    dotnet run --project tests -c Release --no-restore
    dotnet restore src/Windows --locked-mode
    dotnet publish src/Windows -c Release -o publish --no-restore

Per verificare anche EE2, recupera il repository a quella revisione in upstream/ee2 e usa Node 24, npm e PowerShell 7:

    cd upstream/ee2/renderer
    npm ci --no-fund --no-audit
    npm run build
    npx --no-install vitest run specs/Parser
    cd ../../..
    ./tests/verify.ps1

Il [workflow](.github/workflows/windows.yml) su Windows 2025 esegue anche tests/pack.ps1 per il controllo delle finestre e dell’installer. Produce l'artefatto per Windows x64, non una release e non un binario firmato. [Analisi](docs/ANALISI.md) · [Roadmap](docs/ROADMAP.md) · [Licenza del bridge](LICENSE) · [Attribuzioni EE2](upstream/EE2-LICENSE).

## Pubblicazione su GitHub

Per distribuire una nuova versione, aggiorna `Version` (X.Y.Z) e `FileVersion` (X.Y.Z.0) in `src/Windows/Windows.csproj` e invia le modifiche a `main`. Dopo la build e i test di Windows, GitHub Actions verifica lo ZIP e l’eseguibile, pubblica la release `vX.Y.Z` con il checksum e la imposta come ultima versione. Le pull request, gli avvii manuali e i rami separati non pubblicano. Una versione già presente non viene sovrascritta; per una correzione incrementa il numero di versione.
