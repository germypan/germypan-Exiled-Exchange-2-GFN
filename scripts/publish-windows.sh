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

Il parser e i filtri di EE2 sono integrati: non installare EE2 o Node.js. Scegli la lega e incolla un oggetto in inglese. Per il testo remoto su GFN serve ancora cloudflared con Steam.

Build e test automatici superati. Il pacchetto non è firmato; questi test non certificano la compatibilità con una partita reale su GFN o Steam.

[Build Windows](https://github.com/$GH_REPO/actions/runs/$GITHUB_RUN_ID) · SHA-256: $DIGEST
END
gh release create "$tag" "$zip" "$zip.sha256" --target "$GITHUB_SHA" --latest --generate-notes \
    --title "OrbScope $tag – Windows x64" --notes-file notes.md
test "$(gh api "repos/$GH_REPO/releases/latest" --jq .tag_name)" = "$tag"
