$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    dotnet restore src/Windows --locked-mode
    if ($LASTEXITCODE -ne 0) { throw "Restore Windows fallita" }
    dotnet publish src/Windows -c Release -o publish --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Publish fallita' }
    $exe = (Resolve-Path publish/EE2-GFN.exe).Path
    $test = Start-Process -FilePath $exe -ArgumentList '--self-test' -PassThru
    if (!$test.WaitForExit(30000)) { $test.Kill(); throw 'Timeout self-test Windows' }
    if ($test.ExitCode -ne 0) { throw "Self-test Windows: $($test.ExitCode)" }
    Write-Host 'Self-test Windows: anteprima, finestre, SkiaSharp.'
    New-Item -ItemType Directory -Path upload | Out-Null
    Copy-Item $exe,README.md,LICENSE,docs/PROVA.md,docs/ESEMPIO.txt,docs/INSTALLAZIONE.md,installer/Installa.ps1 -Destination upload
    Copy-Item upstream/EE2-LICENSE,upstream/NOKRANGER-LICENSE,docs/ANALISI.md,docs/ROADMAP.md -Destination upload
    Copy-Item upstream/dotnet,upstream/skia -Destination upload -Recurse
    $hash = (Get-FileHash upload/EE2-GFN.exe -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  EE2-GFN.exe" | Set-Content upload/SHA256SUMS.txt -Encoding ascii
    & ./upload/Installa.ps1 -Mode Verify
    if ($env:GITHUB_ACTIONS -eq 'true') {
        $invalid = Join-Path $env:RUNNER_TEMP 'invalid-package'
        New-Item -ItemType Directory -Path $invalid | Out-Null
        Copy-Item upload/Installa.ps1,upload/SHA256SUMS.txt -Destination $invalid
        'invalid' | Set-Content (Join-Path $invalid 'EE2-GFN.exe')
        $rejected = $false
        try { & (Join-Path $invalid 'Installa.ps1') -Mode Verify } catch { $rejected = $_.Exception.Message -like 'SHA256 diverso*' }
        if (!$rejected) { throw 'Il pacchetto errato non e stato rifiutato' }
        & ./upload/Installa.ps1 -Mode Install
        try {
            & ./upload/Installa.ps1 -Mode Install
            $installed = Join-Path $env:LOCALAPPDATA 'Programs\EE2-GFN\EE2-GFN.exe'
            if ((Get-FileHash $installed).Hash -ne $hash) { throw 'Copia installata diversa' }
        } finally { & ./upload/Installa.ps1 -Mode Remove }
        if (Test-Path $installed) { throw 'Disinstallazione incompleta' }
        Write-Host 'Installazione, aggiornamento, rifiuto hash errato e rimozione: OK.'
    }
} finally { Pop-Location }
