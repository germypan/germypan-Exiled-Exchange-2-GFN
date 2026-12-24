# Exiled Exchange 2 · GeForce NOW — bridge 0.0.1

Prototipo indipendente per Windows 11 x64 e Path of Exile 2 su GeForce NOW **via Steam**. Usa l'app ufficiale di Exiled Exchange 2 (EE2) per tutta la parte grafica, il parser, i filtri e la ricerca. Il programma aggiunto trasferisce solo testo, su richiesta. Non è un fork che sostituisce EE2 né un prodotto ufficiale di GGG, NVIDIA o Kvan7.

**Stato:** compilato per Windows da Linux; prove HTTP e parser eseguite localmente. Da provare su Windows 11, con il client GFN, il browser di Steam e il mercato reale. Nessuna scorciatoia sintetica, nessun accesso alla memoria del gioco, nessuna lettura degli appunti locali da parte del bridge e nessuna azione automatica nel gioco.

## Prima prova

1. Installa [EE2 originale](https://kvan7.github.io/Exiled-Exchange-2/download) e usa l'inglese sia in EE2 sia in PoE2. La versione di riferimento è 1.0.104. Scegli la tua lega in EE2.
2. Avvia EE2-GFN.exe, **Prova locale**. Apri l'indirizzo di loopback nel browser sullo stesso PC. Incolla il contenuto di [ESEMPIO.txt](docs/ESEMPIO.txt). Verifica che il bridge mostri Exalted Orb.
3. Per la sessione reale, chiudi la prova locale. Seleziona **Sessione Steam** e il file [cloudflared per Windows x64](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/) scaricato dal produttore. Il programma non scarica o installa software. Vedi [procedura e diagnosi](docs/PROVA.md).
4. Nell'overlay Steam apri l'indirizzo privato. Copia un oggetto con Ctrl+C in PoE2 e incollalo nella pagina con Ctrl+V. Verifica il nome, fai clic su **Copia per EE2**, torna in gioco, apri EE2 con Maiusc+Spazio e incolla nel campo **Price check**. Non premere Ctrl+D.

Il collegamento pubblico temporaneo è facoltativo e usa Cloudflare. Chi conosce il link può inviare oggetti. Non condividere l'indirizzo, non incollare dati personali e chiudi la sessione a fine prova. Copiare l'indirizzo, il titolo o un oggetto sostituisce gli appunti. Il programma non li ripristina. Non supporta Epic, GGG standalone, OCR, automatismi di chat o controlli delle mappe dedicati.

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
