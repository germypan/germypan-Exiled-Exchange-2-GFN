# OrbScope · Prova di accettazione · Windows 11

**Non condividere il link di sessione, il contenuto degli appunti o screenshot con il link.** L'eseguibile è autonomo e non firmato. Esegui come utente normale. Per controllare l'integrità, confronta l'hash del file con SHA256SUMS.txt:

    Get-FileHash .\OrbScope.exe -Algorithm SHA256

## Ricerca automatica 0.2.2

1. Scegli la lega e attiva la casella Ctrl+D / Ctrl+C. Con PoE2 locale in inglese, copia una valuta. Controlla che la stima compaia senza premere Incolla oggetto. Prova anche Ctrl+D libero. Copia un oggetto diverso e verifica che non torni il prezzo precedente. Commutando su un altro programma, Ctrl+D non deve interferire.
2. Avvia EE2 da OrbScope. Apri Price check in inglese. Prova un raro con due modificatori e verifica in EE2 che siano entrambi presenti. Se il campo non è visibile, aprilo con Maiusc+Spazio entro circa dieci secondi. Controlla il risultato, non solo il messaggio di ricezione.
3. In GFN attiva Ctrl+D con il tooltip di una valuta visibile. Prova con e senza OCR inglese. Verifica la corrispondenza della cella sul monitor secondario. Per un raro usa la sessione Steam, non la stima per icona.
4. Nella pagina Steam prova prima Ctrl+V, poi la lettura al ritorno con il consenso. Il testo identico non viene reinviato automaticamente. Controlla il comportamento se il permesso è negato. Verifica il nome dell’oggetto e chiudi la pagina a fine prova.

## A. Confronto locale, senza Steam

1. Apri EE2 originale. Seleziona English e la lega corretta. Apri il client GFN in finestra o senza bordi.
2. Avvia il bridge. Se EE2 non si sovrappone al gioco, premi **Titolo GFN**. Incolla il titolo esatto in EE2 → Settings → General → Window title; annota prima il valore originale. Riavvia EE2. Se il titolo non si trova, prova a leggere il titolo della finestra del client in PowerShell:

       Get-Process GeForceNOW | Select-Object MainWindowTitle

3. Premi **Prova locale**. Apri l'URL nel browser dello stesso PC. Incolla il testo di ESEMPIO.txt nel riquadro. La pagina deve dire “Ricevuto” e la finestra “Exalted Orb”. Verifica che una stringa generica non venga inviata.
4. Controlla il risultato automatico. Solo per provare la modalità manuale, premi **Copia per EE2**. L'oggetto scompare dal bridge. Torna nella finestra a cui è collegato EE2. Premi Maiusc+Spazio (predefinito) e incolla con Ctrl+V nel campo Price check del menu dei widget. Se vedi solo i controlli di modifica, esci dalla modalità Edit. Non usare Ctrl+D. Verifica nome, quantità e lega. Se l'oggetto è riconosciuto ma non appaiono prezzi, verifica rete, dati di mercato e filtri in EE2.
5. Chiudi la sessione. Il vecchio URL non deve più rispondere.

## B. Sessione GeForce NOW con Steam

1. Scarica cloudflared da [Cloudflare](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/). Conserva il file .exe in una cartella locale. Non serve un account per la prova. Non usare un tunnel già configurato per altri servizi.
2. Apri PoE2 in inglese scegliendo Steam su GFN. In EE2 seleziona English. Premi **Sessione Steam**, conferma e seleziona il file .exe. Il bridge avvia un Quick Tunnel. Il link è valido solo per questa sessione. Copialo con l'apposito pulsante.
3. In gioco premi Maiusc+Tab. Nel browser **dell'overlay Steam dentro lo stream** apri il link con Ctrl+V. Il browser del PC non vede gli appunti remoti. Verifica che la pagina si apra e tienila disponibile.
4. Chiudi l'overlay, punta un oggetto nell'inventario e premi Ctrl+C. Riapri Steam con Maiusc+Tab. Fai clic nel riquadro e premi Ctrl+V. Verifica che nome e numero dell'oggetto nella finestra del bridge corrispondano. Se la copia è fallita, Steam potrebbe ancora avere il testo precedente: non confermare un oggetto sbagliato.
5. Chiudi l’overlay di Steam e verifica il risultato. Per il testo completo, se necessario apri Price check di EE2 con Maiusc+Spazio. Se il campo non è accessibile usa Copia per EE2 e incolla manualmente. Prova una valuta, un raro con più affissi, un unico, una gemma e una Waystone. Confronta livelli, quantità e valori dei modificatori con il tooltip. Verifica le offerte sul mercato per la lega selezionata.
6. Ripeti due volte con lo stesso oggetto e poi con due diversi. Prova 100% e 150% di scala, monitor primario e secondario, finestra e schermo intero. Chiudi la sessione e verifica che cloudflared sia terminato. Ripristina il titolo originale per il gioco locale.

## Diagnosi

- **Nessun URL**: controlla la connessione, l'eseguibile e la disponibilità dei Quick Tunnel. Un file di configurazione di cloudflared già presente può impedire il tunnel. Non modificare la configurazione senza backup.
- **Steam non apre la pagina**: verifica che si tratti dell'overlay Steam del gioco remoto, non di quello di NVIDIA. Se il browser non è disponibile o GFN blocca la navigazione, il percorso Steam non è utilizzabile.
- **Non inviato**: verifica la lingua, il focus e che PoE2 consenta la copia in quella schermata. Non incollare gli appunti in una chat.
- **Nome giusto, pannello assente**: controlla il titolo, i privilegi equivalenti delle app, la scorciatoia configurata e la modalità finestra. Non serve amministratore.
- **Prezzo mancante o inatteso**: controlla la lega, l'unità, i filtri e la disponibilità del mercato. Il bridge non calcola un prezzo.
- **Prova fallita**: annota versione di EE2, client GFN o browser, modalità video, scala, tipo di oggetto, ultimo passaggio riuscito e messaggio visibile. Non inviare il link.

## C. Icone e prezzi su Windows 11

1. Avvia il programma senza tunnel. Apri **Icone e prezzi**, scegli la lega e carica il catalogo. Confronta la conversione di Divine Orb con poe.ninja, tenendo conto dell’ora di caricamento. Prova la stessa schermata dopo un cambio lega: non devono restare prezzi precedenti.
2. Avvia PoE2 in GFN. Apri l’inventario, lascia qualche cella vuota e togli il puntatore dagli oggetti. Prova prima in finestra senza bordi. Salva uno screenshot locale del monitor e usa **Apri immagine**: aspettati risultati nell’elenco, non sullo schermo. Prova anche una schermata senza inventario.
3. Attiva le scorciatoie, minimizza il bridge e premi F7 sul monitor di gioco. Verifica che il prezzo sia sulla cella corretta, che il focus resti sul gioco e che un clic raggiunga il gioco. F6 deve cambiare valuta, F7 nascondere le etichette; in alternativa attendi 30 secondi. Nessun comando viene inviato al gioco.
4. Su più monitor ripeti con il gioco su un display secondario, anche a sinistra del principale. Prova 1080p e 1440p, scala Windows 100% e 125%, GFN a schermo intero e in finestra. Annota risoluzione dello stream, del monitor, scala e numero di celle rilevate, errate e mancanti. Se l’overlay non appare, confronta l’elenco e prova senza bordi. Una cattura nera o una griglia non trovata non implica prezzo zero.
5. Confronta manualmente una pila, una valuta, due varianti con la stessa grafica, una runa, un’essenza e un raro. Non moltiplicare il valore per la quantità senza prima verificare l’oggetto. Chiudi la finestra e verifica che le scorciatoie vengano rilasciate. Se sono già occupate usa il pulsante con conto alla rovescia.

Non condividere screenshot con chat, nominativi, link privati o altre informazioni personali. Il modulo Icone e prezzi non richiede la sessione Steam; il bridge testuale resta separato.

## D. OrbScope · incolla diretto e ricerca per nome

1. Senza avviare alcuna sessione, copia ESEMPIO.txt negli appunti e premi **Incolla oggetto**. Verifica anteprima e nome. Incolla lo stesso testo due volte: il numero cambia e compare l'avviso. Attendi due minuti senza inviare altro e verifica che la copia si disabiliti. L’incolla non cancella gli appunti.
2. Premi **Stima per nome**, scegli la lega e carica il catalogo con le icone disattivate. Confronta Exalted Orb e Perfect Exalted Orb: la ricerca per nome deve distinguerle. Una ricerca parziale non deve restituire un prezzo. Verifica anche il cambio valuta e il cambio lega.
3. Prova **In primo piano** su uno dei monitor. Verifica che il testo rimanga leggibile e che la finestra non nasconda il campo di incolla del gioco. Disattiva l'opzione se interferisce con EE2.
4. Per il tunnel, prova a chiudere cloudflared durante una sessione di test: il link deve sparire. Una rete non raggiungibile provoca tre tentativi prima della chiusura. Verifica che il nuovo link sia diverso.

## E. Waystone e OCR opzionale

1. Incolla il testo originale inglese di una Waystone. Verifica il tier e prova un frammento di un modificatore presente e uno assente. Controlla che il testo sia identico nell'anteprima e dopo la copia in EE2. La ricerca di prezzo è distinta dal filtro delle righe, che non è il pannello Map Check di EE2.
2. In **Icone e prezzi → Leggi testo (OCR)** usa un ritaglio PNG del tooltip in inglese. Verifica nome e quantità confrontandoli con l'originale. Prova **Cattura tra 3 s** e mantieni il cursore sull'oggetto. Correggi il nome e conferma. Solo il nome viene riportato nel campo di ricerca locale; non sono generati modificatori né effettuata una copia per EE2.
3. Con OCR non disponibile, ripeti la prova per nome, icone e bridge. La mancanza del pacchetto lingua deve impedire soltanto l'OCR. Per ogni errore segnala la fase, la risoluzione e la scala senza condividere link o appunti privati.

## F. Lingue

Il trasporto riconosce le intestazioni en, de, fr, pt, es, ru, ja, ko, cmn-Hant, th. Seleziona in EE2 la stessa lingua di PoE2. Le prove automatiche sulle intestazioni non garantiscono la lettura di ogni oggetto tradotto. Per questo primo collaudo usa l'inglese. Non sono incluse traduzioni di affissi.
