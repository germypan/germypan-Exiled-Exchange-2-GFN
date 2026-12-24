# Exiled Exchange 2 · GeForce NOW — bridge 0.0.2

Prototipo indipendente per Windows 11 x64 e Path of Exile 2 su GeForce NOW **via Steam**. Usa l'app ufficiale di Exiled Exchange 2 (EE2) per tutta la parte grafica, il parser, i filtri e la ricerca. Il bridge trasferisce testo su richiesta. Il modulo Icone e prezzi è separato e non richiede Steam, EE2 o un tunnel. Non è un fork che sostituisce EE2 né un prodotto ufficiale di GGG, NVIDIA o Kvan7.

**Stato:** build Windows x64, prove HTTP, parser e riconoscimento su immagini salvate. Da provare su Windows 11, con il client GFN, il browser di Steam e il mercato reale. Nessuna scorciatoia sintetica, nessun accesso alla memoria del gioco, nessuna lettura degli appunti locali da parte del bridge e nessuna azione automatica nel gioco.

## Icone e prezzi · senza tunnel

1. Apri **Icone e prezzi**. Seleziona la lega in cui giochi, poi premi **Carica prezzi**. Attendi il numero di icone e l’ora di caricamento. Ripeti per aggiornare i dati. Il catalogo è temporaneo e resta in memoria.
2. Per un test senza gioco usa **Apri immagine** e scegli uno screenshot PNG, JPEG o WebP dell’intero schermo. I risultati compaiono nell’elenco. Per la prova dal vivo attiva le scorciatoie opzionali, apri l’inventario, sposta il cursore fuori dalla griglia ma resta sullo stesso monitor e premi **F7**. In alternativa usa **Scansiona tra 3 s** e torna al gioco.
3. **F6** cambia valuta (Exalted, Chaos, Divine); **F7** chiude i prezzi o avvia una nuova scansione se sono nascosti. L’overlay si chiude dopo 30 secondi. L’elenco resta disponibile finché non cambi lega, aggiorni i dati o esegui una nuova scansione.

La cattura è singola, locale e riguarda l'intero monitor sotto il puntatore, non soltanto GFN. Non viene inviata né salvata dall'app. Solo le richieste per leghe, prezzi e immagini di riferimento vanno a [poe.ninja](https://poe.ninja/poe2/). I prezzi sono stime **per singola unità**, non per pila, non offerte di vendita. Un intervallo con **?** indica più candidati; **—** indica assenza di prezzo. L’icona non identifica affissi, livelli o varianti con la stessa grafica. Per questi usa il bridge testuale.

## Prima prova del bridge

1. Installa [EE2 originale](https://kvan7.github.io/Exiled-Exchange-2/download) e usa l'inglese sia in EE2 sia in PoE2. La versione di riferimento è 1.0.104. Scegli la tua lega in EE2.
2. Avvia EE2-GFN.exe, **Prova locale**. Apri l'indirizzo di loopback nel browser sullo stesso PC. Incolla il contenuto di [ESEMPIO.txt](docs/ESEMPIO.txt). Verifica che il bridge mostri Exalted Orb.
3. Per la sessione reale, chiudi la prova locale. Seleziona **Sessione Steam** e il file [cloudflared per Windows x64](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/) scaricato dal produttore. Il programma non scarica o installa software. Vedi [procedura e diagnosi](docs/PROVA.md).
4. Nell'overlay Steam apri l'indirizzo privato. Copia un oggetto con Ctrl+C in PoE2 e incollalo nella pagina con Ctrl+V. Verifica il nome, fai clic su **Copia per EE2**, torna in gioco, apri EE2 con Maiusc+Spazio e incolla nel campo **Price check**. Non premere Ctrl+D.

Il collegamento pubblico temporaneo è facoltativo e usa Cloudflare. Chi conosce il link può inviare oggetti. Non condividere l'indirizzo, non incollare dati personali e chiudi la sessione a fine prova. Copiare l'indirizzo, il titolo o un oggetto sostituisce gli appunti. Il programma non li ripristina. Il percorso testuale non supporta Epic o GGG standalone. Non sono inclusi OCR, automatismi di chat o controlli delle mappe dedicati.

## Sorgenti e build

Il riferimento a EE2 è in [upstream/ee2.lock](upstream/ee2.lock). Il workflow estrae il codice originale in upstream/ee2 alla revisione indicata, senza modificarne l'app. Il test di integrazione aggiunge un test temporaneo, poi lo rimuove. Non sono inclusi gli asset di gioco o una copia dell'app di terze parti.

Con .NET SDK 8.0.428, da root:

    dotnet run --project tests -c Release
    dotnet publish src/Windows -c Release -o publish

Per verificare anche EE2, recupera il repository a quella revisione in upstream/ee2 e usa Node 24, npm e PowerShell 7:

    cd upstream/ee2/renderer
    npm ci --no-fund --no-audit
    npm run build
    npx --no-install vitest run specs/Parser
    cd ../../..
    ./tests/verify.ps1

Il [workflow](.github/workflows/windows.yml) su Windows 2025 produce l'artefatto per Windows x64, non una release e non un binario firmato. [Analisi](docs/ANALISI.md) · [Roadmap](docs/ROADMAP.md) · [Licenza del bridge](LICENSE) · [Attribuzioni EE2](upstream/EE2-LICENSE).
