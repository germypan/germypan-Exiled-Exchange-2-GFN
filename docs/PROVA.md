# OrbScope · Prova di accettazione · Windows 11

**Non condividere il link di sessione, il contenuto degli appunti o screenshot con il link.** L'eseguibile è autonomo e non firmato. Esegui come utente normale. Per controllare l'integrità, confronta l'hash del file con SHA256SUMS.txt:

    Get-FileHash .\OrbScope.exe -Algorithm SHA256

## Ricerca automatica

In modalità Native verifica la barra. **Input blocked** indica che OrbScope non ha completato la sequenza di tasti. **No copy** indica che gli appunti non sono cambiati. **Other clipboard** indica un proprietario diverso dal gioco o non identificabile. **Invalid item** indica che il formato ricevuto non è riconosciuto. **Item received** conferma che il testo ha superato la lettura. Non condividere il contenuto degli appunti.

In locale e su Steam verifica Ctrl+Alt+D e Ctrl+Alt+S, poi F2 e F3 come alternative. Controlla che una pressione produca una sola ricerca senza spostare il personaggio e che Ctrl e Alt non rimangano attivi.

1. Avvia OrbScope. Verifica che **In-game shortcuts** sia attivo e che la lega sia corretta. In PoE2 in inglese punta una valuta e premi Ctrl+Alt+S. Verifica il prezzo senza azioni sugli appunti. Verifica che Ctrl+D da solo non attivi OrbScope. In programmi non riconosciuti, diversi dai browser abilitati, Ctrl+Alt+D non deve interferire.
2. Punta un raro e premi Ctrl+Alt+D. Prova anche Ctrl+Alt+S sul raro e Ctrl+Alt+D sulla valuta: il messaggio deve proporre l’altro tasto senza quotare un oggetto diverso. Confronta gli affissi in **Results**. Trascina i due cursori della barra Range, verifica che il filtro si attivi, poi inserisci Min 80 e Max 100 e premi **Apply filters**. Controlla i valori in **Open trade**. Prova a svuotare Max, poi a impostare Min maggiore di Max: la ricerca non deve partire. **Reset** ripristina i valori iniziali. Prova un altro oggetto e verifica che la ricerca precedente non sovrascriva il nuovo risultato.
3. In GeForce NOW, senza Steam relay, punta un raro con tooltip visibile e premi Ctrl+Alt+D. Confronta nome e valori con il tooltip. Verifica se mancano righe. Ripeti con una valuta (Ctrl+Alt+S), un unico, una Waystone e una gemma (Ctrl+Alt+D). Lascia il tooltip sul monitor principale e sposta il cursore su un altro schermo: la cattura deve restare sul principale. Prova anche **OCR · 3 s** con un tooltip solo sul secondario: non deve leggerlo.
4. Prova il tooltip piccolo o sfocato: non deve apparire una valutazione dell’equipaggiamento basata solo sul tipo. Se necessario riprova con una scala maggiore. Il test di integrazione usa un’immagine sintetica, non una partita dal vivo.

Se Ctrl+Alt+D non avvia la scansione, verifica **Awaiting game**, **Hotkeys busy** e il clic destro. In GFN tieni premuta la combinazione per un secondo e controlla che parta una sola lettura. Su una finestra non riconosciuta, verifica che la scorciatoia sia inattiva di default e avvii solo l’OCR (senza copia) con **Allow OCR shortcut in other windows (no clipboard)**. Disattiva l’opzione a fine prova.

Per una spada con 1.45 attacchi al secondo verifica che il filtro non sia 145. Se la ricerca iniziale è vuota, verifica che **Similar items** mostri il solo DPS totale tra i modificatori attivi e che **Open trade** apra la ricerca corrispondente. **Apply filters** non deve avviare un secondo confronto automatico.

## Prova nel browser

Con un annuncio che mostra il prezzo in Chaos Orb a destra e un’arma con requisiti STR e DEX a sinistra, punta il nome dell’arma. Verifica che il pannello mostri la base, i modificatori e il pulsante **Open trade**, non la stima di una valuta. Ripeti con il riquadro dei requisiti parzialmente coperto. Verifica separatamente che un vero tooltip di Chaos Orb con **Stack Size** produca una stima.

1. Apri nel browser un’immagine con un solo tooltip inglese di PoE2 sul monitor principale. Verifica **Browser OCR** e premi **Ctrl+Alt+D**. Controlla che l’oggetto e gli affissi corrispondano all’immagine e che gli appunti non cambino.
2. Prova con due immagini affiancate e punta il testo di una sola. Se la selezione è ambigua deve comparire **Multiple items**. Verifica che il solo testo di una ricerca non generi un prezzo per un raro.
3. Disattiva **Allow OCR in browsers (no clipboard)** e controlla che, con l’opzione per le altre finestre disattivata, il browser non attivi più la scorciatoia. Il clic destro sulla barra deve restare disponibile.

4. Con **Filters and listings**, prova due riquadri sovrapposti verticalmente con base Molten Shortsword. Verifica che il puntatore selezioni una sola spada e che il prezzo B/O non sia letto come valuta. Lascia la finestra principale aperta sul monitor: non deve finire nella cattura.
5. Punta una valuta. Il pannello deve mostrare il nome e la stima unitaria, senza venditore inventato. Premi **Hide** e riaprilo con **Results**. Con **Price notification only**, verifica che la sola notifica sia visualizzata al posto del pannello automatico.

## Barra flottante

1. Riduci OrbScope a icona e chiudi i risultati. La barra deve restare in alto sul monitor principale, con lega, stato e scorciatoia. Verifica che il gioco mantenga il focus. Cambia lega e controlla che il testo si aggiorni.
2. Trascina la barra verso un bordo e riavvia OrbScope. Verifica la posizione, poi cambia risoluzione e monitor principale. La barra deve rimanere visibile. Un clic sinistro deve riaprire l’app. Prova il clic destro con la finestra principale ridotta a icona: verifica che appaia **OCR in 3 s**, punta l’oggetto e controlla che il gioco resti in primo piano.
3. Prova **Ctrl+Alt+D** su GFN e **OCR · 3 s**. La barra deve scomparire brevemente durante la cattura, poi indicare il motore o l’esito della lettura. Controlla che i risultati non coprano la barra.
4. Disattiva **Show floating status bar**, salva e riavvia. La scorciatoia deve funzionare anche senza barra. Riattivala e verifica che **Restore defaults** seguito da **Save** la riporti in alto. Alla chiusura dell’app la barra deve sparire.

## Impostazioni

1. Apri **Settings**, seleziona Ember e Ctrl+Alt+K per gli oggetti, poi premi **Cancel**. Verifica che il tema e la scorciatoia non cambino. Verifica che lo stesso tasto per entrambi i tipi impedisca il salvataggio. Ripeti con **Save**, riavvia e verifica che le preferenze persistano. Controlla che la vecchia combinazione non attivi la ricerca.
2. Scegli **Price notification only**, opacità 75% e durata 4 secondi. Verifica che la notifica compaia senza la finestra dei filtri in gioco, poi apri **Results**. Con **Restore defaults** e **Save** torna a Obsidian e Ctrl+Alt+D per gli oggetti, Ctrl+Alt+S per le valute.
3. Controlla che **Relay tools** mostri i controlli senza avviare alcun collegamento.

## A. Confronto locale, senza Steam

1. Avvia solo OrbScope e seleziona la lega.
2. Verifica che il programma non richieda altri eseguibili per la ricerca.
3. Apri **Relay tools** e premi **Local relay**. Apri l'URL nel browser dello stesso PC. Incolla il testo di ESEMPIO.txt nel riquadro. La pagina deve dire “Ricevuto” e la finestra “Exalted Orb”. Verifica che una stringa generica non venga inviata.
4. Verifica il prezzo per unità. Premi **Copy text** e verifica che il testo sia identico e che il risultato rimanga.
5. Chiudi la sessione. Il vecchio URL non deve più rispondere.

## B. Sessione opzionale GeForce NOW con Steam

1. Scarica cloudflared da [Cloudflare](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/downloads/). Conserva il file .exe in una cartella locale. Non serve un account per la prova. Non usare un tunnel già configurato per altri servizi.
2. Apri PoE2 in inglese scegliendo Steam su GFN. Premi **Steam relay**, conferma e seleziona il file .exe. Il bridge avvia un Quick Tunnel. Il link è valido solo per questa sessione. Copialo con l'apposito pulsante.
3. In gioco premi Maiusc+Tab. Nel browser **dell'overlay Steam dentro lo stream** apri il link con Ctrl+V. Il browser del PC non vede gli appunti remoti. Verifica che la pagina si apra e tienila disponibile.
4. Chiudi l'overlay, punta un oggetto nell'inventario e premi Ctrl+C. Riapri Steam con Maiusc+Tab. Fai clic nel riquadro e premi Ctrl+V. Verifica che nome e numero dell'oggetto nella finestra del bridge corrispondano. Se la copia è fallita, Steam potrebbe ancora avere il testo precedente: non confermare un oggetto sbagliato.
5. Chiudi l’overlay di Steam e verifica il risultato. Apri **Results** per i filtri e gli annunci. Prova una valuta, un raro con più affissi, un unico, una gemma e una Waystone. Confronta livelli, quantità e valori dei modificatori con il tooltip. Verifica le offerte sul mercato per la lega selezionata.
6. Ripeti due volte con lo stesso oggetto e poi con due diversi. Prova 100% e 150% di scala, monitor primario e secondario, finestra e schermo intero. Chiudi la sessione e verifica che cloudflared sia terminato. 

## Diagnosi

- **Nessun URL**: controlla la connessione, l'eseguibile e la disponibilità dei Quick Tunnel. Un file di configurazione di cloudflared già presente può impedire il tunnel. Non modificare la configurazione senza backup.
- **Steam non apre la pagina**: verifica che si tratti dell'overlay Steam del gioco remoto, non di quello di NVIDIA. Se il browser non è disponibile o GFN blocca la navigazione, il percorso Steam non è utilizzabile.
- **Non inviato**: verifica la lingua, il focus e che PoE2 consenta la copia in quella schermata. Non incollare gli appunti in una chat.
- **Pannello assente**: controlla la lega e il messaggio nella finestra principale. Per una valuta può essere disponibile solo la stima per nome.
- **Prezzo mancante o inatteso**: controlla la lega, l'unità, i filtri e la disponibilità del mercato. Il bridge non calcola un prezzo.
- **Prova fallita**: annota versione di OrbScope, client GFN o browser, modalità video, scala, tipo di oggetto, ultimo passaggio riuscito e messaggio visibile. Non inviare il link.

## C. Icon prices su Windows 11

1. Avvia il programma senza tunnel. Apri **Icon prices**, scegli la lega e carica il catalogo. Confronta la conversione di Divine Orb con poe.ninja, tenendo conto dell’ora di caricamento. Prova la stessa schermata dopo un cambio lega: non devono restare prezzi precedenti.
2. Avvia PoE2 in GFN. Apri l’inventario, lascia qualche cella vuota e togli il puntatore dagli oggetti. Prova prima in finestra senza bordi. Salva uno screenshot locale del monitor e usa **Apri immagine**: aspettati risultati nell’elenco, non sullo schermo. Prova anche una schermata senza inventario.
3. Attiva le scorciatoie, minimizza il bridge e premi F7 sul monitor di gioco. Verifica che il prezzo sia sulla cella corretta, che il focus resti sul gioco e che un clic raggiunga il gioco. F6 deve cambiare valuta, F7 nascondere le etichette; in alternativa attendi 30 secondi. Nessun comando viene inviato al gioco.
4. Su più monitor ripeti con il gioco su un display secondario, anche a sinistra del principale. Prova 1080p e 1440p, scala Windows 100% e 125%, GFN a schermo intero e in finestra. Annota risoluzione dello stream, del monitor, scala e numero di celle rilevate, errate e mancanti. Se l’overlay non appare, confronta l’elenco e prova senza bordi. Una cattura nera o una griglia non trovata non implica prezzo zero.
5. Confronta manualmente una pila, una valuta, due varianti con la stessa grafica, una runa, un’essenza e un raro. Non moltiplicare il valore per la quantità senza prima verificare l’oggetto. Chiudi la finestra e verifica che le scorciatoie vengano rilasciate. Se sono già occupate usa il pulsante con conto alla rovescia.

Non condividere screenshot con chat, nominativi, link privati o altre informazioni personali. Il modulo Icon prices non richiede la sessione Steam; il bridge testuale resta separato.

## D. OrbScope · incolla diretto e ricerca per nome

1. Senza avviare alcuna sessione, copia ESEMPIO.txt negli appunti e premi **Paste item**. Verifica anteprima e nome. Incolla lo stesso testo due volte: il numero cambia e compare l'avviso. Attendi due minuti senza inviare altro e verifica che la copia si disabiliti. L’incolla non cancella gli appunti.
2. Premi **By name**, scegli la lega e carica il catalogo con le icone disattivate. Confronta Exalted Orb e Perfect Exalted Orb: la ricerca per nome deve distinguerle. Una ricerca parziale non deve restituire un prezzo. Verifica anche il cambio valuta e il cambio lega.
3. Prova **Always on top** su uno dei monitor. Verifica che il testo rimanga leggibile e che la finestra non nasconda il campo di incolla del gioco. Disattiva l’opzione se interferisce con il gioco.
4. Per il tunnel, prova a chiudere cloudflared durante una sessione di test: il link deve sparire. Una rete non raggiungibile provoca tre tentativi prima della chiusura. Verifica che il nuovo link sia diverso.

## E. Waystone e OCR opzionale

1. Incolla il testo originale inglese di una Waystone. Verifica il tier e prova un frammento di un modificatore presente e uno assente. Controlla che il testo sia identico nell'anteprima e dopo Copia testo. La ricerca di prezzo è distinta dal filtro delle righe, che non è il pannello Map Check di EE2.
2. In **Icon prices → Leggi testo (OCR)** usa un ritaglio PNG del tooltip in inglese. Verifica nome e quantità confrontandoli con l'originale. Prova **Cattura tra 3 s** e mantieni il cursore sull'oggetto. Correggi il nome e conferma. Solo il nome viene riportato nel campo di ricerca locale; non sono generati modificatori né copiato testo altrove.
3. Controlla il motore accanto al nome nella finestra principale: Windows OCR se la lettura posizionale riesce, Tesseract se manca il riconoscimento inglese di Windows o la prima lettura non riesce. Ripeti con la chat visibile accanto al tooltip e controlla che non vengano importate righe estranee. Per ogni errore segnala la fase, la risoluzione e la scala senza condividere link o appunti privati.

## F. Lingue

Il trasporto riconosce le intestazioni en, de, fr, pt, es, ru, ja, ko, cmn-Hant, th. La ricerca integrata usa solo l’inglese. La ricezione del testo in altre lingue non implica che i modificatori siano riconosciuti.
