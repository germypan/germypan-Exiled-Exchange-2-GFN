# Prova di accettazione · Windows 11

**Non condividere il link di sessione, il contenuto degli appunti o screenshot con il link.** L'eseguibile è autonomo e non firmato. Esegui come utente normale. Per controllare l'integrità, confronta l'hash del file con SHA256SUMS.txt:

    Get-FileHash .\EE2-GFN.exe -Algorithm SHA256

## A. Confronto locale, senza Steam

1. Apri EE2 originale. Seleziona English e la lega corretta. Apri il client GFN in finestra o senza bordi.
2. Avvia il bridge. Se EE2 non si sovrappone al gioco, premi **Titolo GFN**. Incolla il titolo esatto in EE2 → Settings → General → Window title; annota prima il valore originale. Riavvia EE2. Se il titolo non si trova, prova a leggere il titolo della finestra del client in PowerShell:

       Get-Process GeForceNOW | Select-Object MainWindowTitle

3. Premi **Prova locale**. Apri l'URL nel browser dello stesso PC. Incolla il testo di ESEMPIO.txt nel riquadro. La pagina deve dire “Ricevuto” e la finestra “Exalted Orb”. Verifica che una stringa generica non venga inviata.
4. Premi **Copia per EE2**. L'oggetto scompare dal bridge. Torna nella finestra a cui è collegato EE2. Premi Maiusc+Spazio (predefinito) e incolla con Ctrl+V nel campo Price check del menu dei widget. Se vedi solo i controlli di modifica, esci dalla modalità Edit. Non usare Ctrl+D. Verifica nome, quantità e lega. Se l'oggetto è riconosciuto ma non appaiono prezzi, verifica rete, dati di mercato e filtri in EE2.
5. Chiudi la sessione. Il vecchio URL non deve più rispondere.

## B. Sessione GeForce NOW con Steam

1. Scarica cloudflared da [Cloudflare](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/). Conserva il file .exe in una cartella locale. Non serve un account per la prova. Non usare un tunnel già configurato per altri servizi.
2. Apri PoE2 in inglese scegliendo Steam su GFN. In EE2 seleziona English. Premi **Sessione Steam**, conferma e seleziona il file .exe. Il bridge avvia un Quick Tunnel. Il link è valido solo per questa sessione. Copialo con l'apposito pulsante.
3. In gioco premi Maiusc+Tab. Nel browser **dell'overlay Steam dentro lo stream** apri il link con Ctrl+V. Il browser del PC non vede gli appunti remoti. Verifica che la pagina si apra e tienila disponibile.
4. Chiudi l'overlay, punta un oggetto nell'inventario e premi Ctrl+C. Riapri Steam con Maiusc+Tab. Fai clic nel riquadro e premi Ctrl+V. Verifica che nome e numero dell'oggetto nella finestra del bridge corrispondano. Se la copia è fallita, Steam potrebbe ancora avere il testo precedente: non confermare un oggetto sbagliato.
5. Chiudi l'overlay di Steam. Sul PC premi **Copia per EE2**. Torna a GFN, premi Maiusc+Spazio e incolla nel campo Price check. Prova una valuta, un raro con più affissi, un unico, una gemma e una Waystone. Confronta livelli, quantità e valori dei modificatori con il tooltip. Verifica le offerte sul mercato per la lega selezionata.
6. Ripeti due volte con lo stesso oggetto e poi con due diversi. Prova 100% e 150% di scala, monitor primario e secondario, finestra e schermo intero. Chiudi la sessione e verifica che cloudflared sia terminato. Ripristina il titolo originale per il gioco locale.

## Diagnosi

- **Nessun URL**: controlla la connessione, l'eseguibile e la disponibilità dei Quick Tunnel. Un file di configurazione di cloudflared già presente può impedire il tunnel. Non modificare la configurazione senza backup.
- **Steam non apre la pagina**: verifica che si tratti dell'overlay Steam del gioco remoto, non di quello di NVIDIA. Se il browser non è disponibile o GFN blocca la navigazione, il percorso Steam non è utilizzabile.
- **Non inviato**: verifica la lingua, il focus e che PoE2 consenta la copia in quella schermata. Non incollare gli appunti in una chat.
- **Nome giusto, pannello assente**: controlla il titolo, i privilegi equivalenti delle app, la scorciatoia configurata e la modalità finestra. Non serve amministratore.
- **Prezzo mancante o inatteso**: controlla la lega, l'unità, i filtri e la disponibilità del mercato. Il bridge non calcola un prezzo.
- **Prova fallita**: annota versione di EE2, client GFN o browser, modalità video, scala, tipo di oggetto, ultimo passaggio riuscito e messaggio visibile. Non inviare il link.
