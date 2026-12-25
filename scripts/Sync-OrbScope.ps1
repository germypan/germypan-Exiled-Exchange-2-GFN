[CmdletBinding()]
param([string]$Root = (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'OrbScope'))
$ErrorActionPreference = 'Stop'
$repository = 'germypan/germypan-Exiled-Exchange-2-GFN'
$url = "https://github.com/$repository.git"
$Root = [IO.Path]::GetFullPath($Root)
[void][IO.Directory]::CreateDirectory($Root)
$source = $Root
if (!(Test-Path -LiteralPath (Join-Path $source '.git')) -and
    (Get-ChildItem -LiteralPath $source -Force | Select-Object -First 1)) {
    $source = Join-Path $Root 'sorgenti'
}
if (!(Get-Command git -ErrorAction SilentlyContinue)) {
    Write-Warning 'Git non disponibile. Scarico solo il programma. Per sincronizzare i sorgenti serve Git per Windows.'
} elseif (Test-Path -LiteralPath (Join-Path $source '.git')) {
    $origin = git -C $source remote get-url origin
    $repoOK = $LASTEXITCODE -eq 0 -and $origin -match '^((https://github.com/)|(git@github.com:))germypan/germypan-Exiled-Exchange-2-GFN(\.git)?/?$'
    $branch = git -C $source branch --show-current
    $status = git -C $source status --porcelain --untracked-files=normal
    if ($LASTEXITCODE -ne 0 -or !$repoOK -or $branch -ne 'main' -or $status) {
        Write-Warning 'Sorgenti lasciati intatti: controlla origin, ramo main e modifiche locali.'
    } else {
        git -C $source pull --ff-only origin main
        if ($LASTEXITCODE -ne 0) { Write-Warning 'Aggiornamento Git non riuscito. Nessun reset eseguito.' }
        else { Write-Host "Sorgenti aggiornati: $source" }
    }
} else {
    git clone --branch main -- $url $source
    if ($LASTEXITCODE -ne 0) { Write-Warning 'Clone non riuscito. Controlla la rete e la cartella di destinazione.' }
    else { Write-Host "Sorgenti scaricati: $source" }
}
$release = Invoke-RestMethod -UseBasicParsing -Uri "https://api.github.com/repos/$repository/releases/latest"
if ($release.tag_name -notmatch '^v\d+\.\d+\.\d+$') { throw 'Versione non valida.' }
$version = $release.tag_name.Substring(1)
$file = "OrbScope-$version-win-x64.zip"
$asset = $release.assets | Where-Object name -eq $file
if (!$asset -or $asset.digest -notmatch '^sha256:([a-f0-9]{64})$') { throw 'Pacchetto o checksum mancante.' }
$hash = $Matches[1]
$target = Join-Path $Root "releases/$($release.tag_name)"
if (Test-Path -LiteralPath $target) {
    Write-Warning "Cartella gia presente, nessuna sovrascrittura: $target"
    return
}
$stage = Join-Path $Root ('.download-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($stage)
try {
    $zip = Join-Path $stage $file
    Invoke-WebRequest -UseBasicParsing -Uri "https://github.com/$repository/releases/download/$($release.tag_name)/$file" -OutFile $zip
    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $hash) { throw 'SHA256 non valido.' }
    $unpacked = Join-Path $stage 'app'
    Expand-Archive -LiteralPath $zip -DestinationPath $unpacked
    if (!(Test-Path -LiteralPath (Join-Path $unpacked 'OrbScope.exe') -PathType Leaf)) { throw 'Eseguibile mancante.' }
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $target))
    [IO.Directory]::Move($unpacked,$target)
    Write-Host "Verificato. Avvia manualmente: $(Join-Path $target 'OrbScope.exe')"
} finally {
    Remove-Item -LiteralPath $stage -Recurse -Force
}
