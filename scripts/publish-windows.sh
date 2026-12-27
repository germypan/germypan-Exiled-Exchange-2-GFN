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
if grep -Fxq "$tag" versions.txt; then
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
cat > notes.md <<END
**OrbScope $tag per Windows 11 x64** · Scarica **$zip** da Assets, estrai tutti i file e avvia OrbScope.exe. Per l'installazione facoltativa consulta INSTALLAZIONE.md.

In **Results** attiva **Use** e imposta **Min** e **Max**. Se è impostato un solo limite e la barra è disponibile, puoi trascinarla per modificarlo. Per rimuovere un limite cancella il valore. Premi **Apply filters** per aggiornare i risultati oppure **Reset** per ripristinare i filtri iniziali.

La barra flottante mostra lega, stato OCR e scorciatoie sul monitor principale, anche a risultati chiusi. Trascinala per spostarla. Clic sinistro per riaprire l’app, clic destro per avviare l’OCR: punta l’oggetto entro tre secondi. Per disattivarla, togli la spunta a **Settings → Show floating status bar** e salva.

Apri **Settings** per scegliere tema, scorciatoie, valuta delle stime e modalità dell’overlay. Le preferenze sono locali. In Previews trovi le schermate con dati dimostrativi.

**Risultati:** con **Filters and listings** il pannello mostra anche le stime unitarie di poe.ninja. Per l’equipaggiamento mostra i filtri e gli annunci. **Hide** lo nasconde, **Results** lo riapre. L’OCR riconosce le basi senza icona come Molten Shortsword, separa i riquadri sovrapposti e ignora le note di prezzo. La finestra principale sul monitor di gioco viene ridotta a icona prima della cattura.

**Novità della 0.6.37**

- Min e Max partono dal livello letto per gemme, abilità concesse e bonus ai livelli. Se manca un intervallo reale, la barra mostra una scala di ricerca modificabile.
- Fino a 30 annunci con scorrimento indipendente. Con almeno cinque venditori nella stessa valuta, il riferimento è la mediana dei loro prezzi minimi. Il simbolo ! indica offerte sotto un terzo della mediana, senza nasconderle.
- OrbScope tiene conto dei limiti comunicati da Trade, mostra il tempo di attesa e riusa per 20 secondi i risultati delle ricerche identiche.
- Lettura delle rune nelle ricette con Ctrl+Alt+D e Ctrl+Alt+S. Il client nativo passa alla lettura OCR se gli appunti restano occupati.
- Aggiunta l’icona di Orb of Chance.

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
