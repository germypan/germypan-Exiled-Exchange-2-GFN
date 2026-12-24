$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    dotnet restore src/Windows --locked-mode
    if ($LASTEXITCODE -ne 0) { throw "Restore Windows fallita" }
    dotnet publish src/Windows -c Release -o publish --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Publish fallita' }
    $exe = (Resolve-Path publish/OrbScope.exe).Path
    $env:ORB_PREVIEWS = (New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid()))).FullName
    $test = Start-Process -FilePath $exe -ArgumentList '--self-test' -PassThru
    if (!$test.WaitForExit(60000)) { $test.Kill(); throw 'Timeout self-test Windows' }
    if ($test.ExitCode -ne 0) {
        if (Test-Path "$env:ORB_PREVIEWS/test-error.txt") { Get-Content "$env:ORB_PREVIEWS/test-error.txt" }
        throw "Self-test Windows: $($test.ExitCode)"
    }
    Get-Content "$env:ORB_PREVIEWS/ocr-test.txt"
    Remove-Item "$env:ORB_PREVIEWS/ocr-test.txt"
    if (!(Test-Path "$env:ORB_PREVIEWS/FloatingBar.png")) { throw 'Anteprima barra mancante' }
    Write-Host 'Self-test Windows: anteprima, finestre, parser EE2 integrato, OCR locale, filtri, SkiaSharp.'
    New-Item -ItemType Directory -Path upload | Out-Null
    Copy-Item -Path $env:ORB_PREVIEWS -Destination upload/Previews -Recurse
    Remove-Item $env:ORB_PREVIEWS -Recurse
    Remove-Item Env:ORB_PREVIEWS
    Copy-Item $exe,README.md,LICENSE,docs/PROVA.md,docs/ESEMPIO.txt,docs/INSTALLAZIONE.md,installer/Installa.ps1 -Destination upload
    Copy-Item upstream/EE2-LICENSE,upstream/NOKRANGER-LICENSE,upstream/MAXOVERLAY-LICENSE,docs/ANALISI.md,docs/ROADMAP.md -Destination upload
    Copy-Item src/Windows/Generated/NODE-LICENSE.txt,src/Windows/Generated/ENGINE-LICENSES.txt,src/Windows/Generated/OCR-LICENSE.txt -Destination upload
    Copy-Item upstream/dotnet,upstream/skia -Destination upload -Recurse
    $hash = (Get-FileHash upload/OrbScope.exe -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  OrbScope.exe" | Set-Content upload/SHA256SUMS.txt -Encoding ascii
    & ./upload/Installa.ps1 -Mode Verify
    if ($env:GITHUB_ACTIONS -eq 'true') {
        $invalid = Join-Path $env:RUNNER_TEMP 'invalid-package'
        New-Item -ItemType Directory -Path $invalid | Out-Null
        Copy-Item upload/Installa.ps1,upload/SHA256SUMS.txt -Destination $invalid
        'invalid' | Set-Content (Join-Path $invalid 'OrbScope.exe')
        $rejected = $false
        try { & (Join-Path $invalid 'Installa.ps1') -Mode Verify } catch { $rejected = $_.Exception.Message -like 'SHA256 diverso*' }
        if (!$rejected) { throw 'Il pacchetto errato non e stato rifiutato' }
        # Simulate only the installer's managed files, with an unrelated sentinel to preserve.
        $oldFolder = Join-Path $env:LOCALAPPDATA 'Programs\EE2-GFN'
        $oldLink = Join-Path ([Environment]::GetFolderPath('Programs')) 'EE2-GFN.lnk'
        if ((Test-Path $oldFolder) -or (Test-Path $oldLink)) { throw 'Percorso di test gia occupato.' }
        New-Item -ItemType Directory -Path $oldFolder | Out-Null
        $oldExe = Join-Path $oldFolder 'EE2-GFN.exe'
        $oldHash = Join-Path $oldFolder 'EE2-GFN.sha256'
        $sentinel = Join-Path $oldFolder 'keep.txt'
        'fixture' | Set-Content $oldExe
        'unrelated' | Set-Content $sentinel
        'invalid' | Set-Content $oldHash
        $rejected = $false
        try { & ./upload/Installa.ps1 -Mode Migrate } catch { $rejected = $_.Exception.Message -like 'EE2-GFN modificato*' }
        if (!$rejected -or !(Test-Path $oldExe)) { throw 'Migrazione non sicura' }
        (Get-FileHash $oldExe).Hash | Set-Content $oldHash
        $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($oldLink)
        $shortcut.TargetPath = $oldExe
        $shortcut.Save()
        & ./upload/Installa.ps1 -Mode Migrate
        if ((Test-Path $oldExe) -or (Test-Path $oldLink) -or !(Test-Path $sentinel)) { throw 'Migrazione incompleta' }
        Remove-Item -LiteralPath $sentinel
        Remove-Item -LiteralPath $oldFolder
        Write-Host 'Migrazione verificata: file estranei conservati e vecchio collegamento rimosso.'
        & ./upload/Installa.ps1 -Mode Install
        try {
            & ./upload/Installa.ps1 -Mode Install
            $installed = Join-Path $env:LOCALAPPDATA 'Programs\OrbScope\OrbScope.exe'
            if ((Get-FileHash $installed).Hash -ne $hash) { throw 'Copia installata diversa' }
        } finally { & ./upload/Installa.ps1 -Mode Remove }
        if (Test-Path $installed) { throw 'Disinstallazione incompleta' }
        Write-Host 'Installazione, aggiornamento, rifiuto hash errato e rimozione: OK.'
    }
} finally { Pop-Location }
