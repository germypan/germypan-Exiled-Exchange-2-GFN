#!/usr/bin/env bash
# Called only by the release job, after the Windows build and installer tests.
set -euo pipefail
: "${GH_REPO:?}" "${GITHUB_SHA:?}" "${VERSION:?}" "${ARTIFACT_ID:?}" "${DIGEST:?}" "${GITHUB_RUN_ID:?}"
[[ $VERSION =~ ^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$ ]]
[[ $GITHUB_SHA =~ ^[a-f0-9]{40}$ && $ARTIFACT_ID =~ ^[0-9]+$ && $DIGEST =~ ^[a-f0-9]{64}$ ]]
tag="v$VERSION"
zip="OrbScope-$VERSION-win-x64.zip"
# Don't replace published packages, touch existing drafts or move Latest backwards.
gh api "repos/$GH_REPO/releases" --paginate --jq '.[].tag_name' > versions.txt
if [[ -n ${ROLLING:-} ]]; then
    [[ $ROLLING =~ ^[1-9][0-9]{0,4}$ && $ROLLING -le 65534 ]]
    test "$(gh api "repos/$GH_REPO/releases/latest" --jq .tag_name)" = "$tag" || exit 0
    zip="OrbScope-$VERSION.$ROLLING-win-x64.zip"
elif grep -Fxq "$tag" versions.txt; then
    echo "$tag esiste già. Nessun file sostituito."
    exit 0
fi
newest=$( { grep -E '^v[0-9]+\.[0-9]+\.[0-9]+$' versions.txt || true; echo "$tag"; } | sort -V | tail -n 1 )
if [[ $newest != "$tag" ]]; then
    echo "Versione precedente a $newest. Non aggiorno Latest."
    exit 0
fi
gh api "repos/$GH_REPO/actions/artifacts/$ARTIFACT_ID/zip" > "$zip"
echo "$DIGEST  $zip" | sha256sum -c -
unzip -tq "$zip"
unzip -p "$zip" OrbScope.exe > OrbScope.exe
unzip -p "$zip" SHA256SUMS.txt > SHA256SUMS.txt
tr -d '\r' < SHA256SUMS.txt | sha256sum -c -
unzip -Z1 "$zip" | grep -Fx Installa.ps1
echo "$DIGEST  $zip" > "$zip.sha256"
if [[ -n ${ROLLING:-} ]]; then
    if ! grep -Fxq rolling versions.txt; then
        gh release create rolling --target "$GITHUB_SHA" --prerelease --latest=false \
            --title "OrbScope · Rolling builds" --notes "Tested builds for opted-in users. Build di prova per chi ha attivato il canale in Updates."
    fi
    test "$(gh release view rolling --json isDraft,isPrerelease --jq '[.isDraft,.isPrerelease]|@csv')" = "false,true"
    gh release upload rolling "$zip"
    exit 0
fi
cat > notes.md <<END
## English

**New in 0.6.53** · Fixed price checks for linked chat items when a modifier has no Trade ID. Select or clear all confirmed mods without losing bounds. OrbScope returns to the tray when the game session ends.

For optional builds between stable releases, enable **Settings → Auto-update from GitHub** and **Updates → Include tested builds between releases**.

**Floating bar** · The bar now hides when you exit Path of Exile, even if the GeForce NOW library stays open. It returns when the next session starts. Switching windows keeps it visible.

Enable **Settings  >  Start with Windows** to wait in the system tray at sign-in. OrbScope opens when Path of Exile starts locally or when the GeForce NOW app shows the game name in its window title. Double-click the tray icon to open manually. Before manual installation or removal, choose **Exit until next sign-in** from the tray menu. Advisor now opens beside the item overlay when space allows.

**OrbScope $tag for Windows 11 x64** · Download **$zip** under Assets. Check the SHA-256 checksum, extract the archive and run **OrbScope.exe**. The build is unsigned. No separate installation of EE2, Node.js or .NET is required.

1. Set Path of Exile 2 to English, select Local / Steam or GeForce NOW and check your league.
2. Hover over an item and press **Ctrl+Alt+D**. Check the modifiers and use **Apply filters**. **Open trade** opens the filtered search.
3. Use **Ctrl+Alt+S** for currencies and **F6** to switch between Exalted, Chaos and Divine. F6 also works with the price overlay closed.
4. For OCR, keep the tooltip visible on the primary Windows monitor. Try **OCR · 3 s** if the shortcut is unavailable. Check recognized values before pricing.

With enough independent sellers, the overlay shows the minimum, median, quick-sale and recommended prices after filtering outliers. **Advisor** compares prices with and without a modifier. The legend explains roll colors and affix tiers. Broader searches are marked **Similar** and respect server limits.

[English guide](https://github.com/$GH_REPO/blob/$tag/README.md#english) · [Windows build](https://github.com/$GH_REPO/actions/runs/$GITHUB_RUN_ID)

## Italiano

**Novità della 0.6.53** · Corretto il controllo prezzi degli oggetti in chat quando una mod è priva di ID Trade. Puoi selezionare o deselezionare tutte le mod confermate mantenendo Min e Max. A fine partita OrbScope torna nell’area di notifica.

Per ricevere le build facoltative tra le release stabili, attiva **Settings → Auto-update from GitHub** e **Updates → Include tested builds between releases**.

**Barra di stato** · La barra si nasconde quando chiudi Path of Exile, anche se lasci aperta la libreria GeForce NOW. Ricompare alla sessione successiva e resta visibile quando cambi finestra.

Attiva **Settings  >  Start with Windows** per avviare OrbScope nell'area di notifica al tuo accesso a Windows. La finestra si apre quando avvii PoE in locale o quando il nome del gioco appare nel titolo dell'app GeForce NOW. Fai doppio clic sull'icona per aprirla manualmente. Prima di installare o disinstallare manualmente scegli **Exit until next sign-in** dal menu dell'icona. Advisor si apre accanto all'overlay quando c'è spazio.

Con abbastanza venditori indipendenti, l’overlay mostra minimo, mediana, prezzo per la vendita rapida e prezzo consigliato dopo aver escluso gli annunci anomali. **Advisor** confronta i prezzi con e senza una mod. La legenda distingue i colori del range dai tier. Le ricerche ampliate sono indicate con **Similar** e rispettano i limiti del server. **F6** funziona anche a overlay chiuso.

**OrbScope $tag per Windows 11 x64** · Scarica **$zip** da Assets, estrai tutti i file e avvia OrbScope.exe. Per l'installazione facoltativa consulta INSTALLAZIONE.md.

In **Results** attiva **Use** e imposta **Min** e **Max**. Se è impostato un solo limite e la barra è disponibile, puoi trascinarla per modificarlo. Per rimuovere un limite cancella il valore. Premi **Apply filters** per aggiornare i risultati oppure **Reset** per ripristinare i filtri iniziali.

La barra flottante mostra lega, stato OCR e scorciatoie sul monitor principale, anche a risultati chiusi. Trascinala per spostarla. Clic sinistro per riaprire l’app, clic destro per avviare l’OCR: punta l’oggetto entro tre secondi. Per disattivarla, togli la spunta a **Settings → Show floating status bar** e salva.

Apri **Settings** per scegliere tema, scorciatoie, valuta delle stime e modalità dell’overlay. Le preferenze sono locali. In Previews trovi le schermate con dati dimostrativi.

**Risultati:** con **Filters and listings** il pannello mostra anche le stime unitarie di poe.ninja. Per l’equipaggiamento mostra i filtri e gli annunci. **Hide** lo nasconde, **Results** lo riapre. L’OCR riconosce le basi senza icona come Molten Shortsword, separa i riquadri sovrapposti e ignora le note di prezzo. La finestra principale sul monitor di gioco viene ridotta a icona prima della cattura.

**Limiti del mercato**

- Rimossa la pausa preventiva tra le ricerche e tra le pagine di annunci. Apply filters e +10 sono disponibili finché Trade ha quota disponibile.
- Le attese per quota esaurita e le pause richieste dal server con Retry-After restano attive.

**OCR sul mercato:** una valuta indicata nel prezzo di un annuncio non deve sostituire l’oggetto. Windows OCR separa le colonne e gestisce i requisiti STR, DEX e INT in maiuscolo. Se il riquadro puntato non è leggibile, riprova sul nome dell’oggetto.

Il test di confronto verifica 28 richieste di ricerca rispetto a EE2 1.0.104. OCR, rete e visualizzazione degli annunci rimangono gestiti da OrbScope.

**Prova nel browser:** apri l’immagine di un tooltip PoE2 in inglese sul monitor principale e premi Ctrl+Alt+D sul testo (Ctrl+Alt+S per la valuta). Il supporto per Chrome, Edge, Firefox, Brave, Opera, Vivaldi e Chromium è attivo di default. In **Settings** puoi disattivare **Browsers · OCR**. L’OCR confronta i nomi su una o due righe con il dizionario locale, tollerando piccoli errori di lettura. Se compaiono più oggetti, punta il testo di uno solo o ingrandisci l’immagine. Nessun accesso agli appunti nel browser.

Usa PoE2 in inglese. La ricerca locale usa gli appunti automaticamente. Su GFN OrbScope legge il tooltip con il metodo di MaxOverlay (Windows OCR in inglese o, in mancanza, nella lingua del profilo Windows) e riprova con Tesseract se necessario. Il motore utilizzato è indicato accanto al nome dell’oggetto. Non serve installare MaxOverlay, Steam o cloudflared. Se la scorciatoia non parte, usa il clic destro sulla barra oppure **OCR · 3 s**. Se lo stream mostra **Awaiting game**, puoi abilitare l’OCR in altre finestre nelle impostazioni (disattivato di default). **Hotkeys busy** indica che la scorciatoia non è disponibile. L’OCR legge solo il monitor principale di Windows, anche se il mouse è altrove. Controlla la lega e i filtri: il riconoscimento su GFN può essere parziale. Non occorre installare EE2, Node.js o un modulo OCR.

Build e test automatici superati. Il pacchetto non è firmato; questi test non certificano la compatibilità con una partita reale su GFN o Steam.

[Build Windows](https://github.com/$GH_REPO/actions/runs/$GITHUB_RUN_ID) · SHA-256: $DIGEST
END
gh release create "$tag" "$zip" "$zip.sha256" --target "$GITHUB_SHA" --latest --generate-notes \
    --title "OrbScope $tag – Windows x64" --notes-file notes.md
test "$(gh api "repos/$GH_REPO/releases/latest" --jq .tag_name)" = "$tag"
