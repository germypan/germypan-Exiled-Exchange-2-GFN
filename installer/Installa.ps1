[CmdletBinding()]
param(
    [ValidateSet('Install','Remove','Verify','Migrate')]
    [string]$Mode = 'Install'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$folder = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\OrbScope'
$target = Join-Path $folder 'OrbScope.exe'
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'OrbScope.lnk'
$marker = Join-Path $folder 'OrbScope.sha256'
$source = Join-Path $PSScriptRoot 'OrbScope.exe'
$manifest = Join-Path $PSScriptRoot 'SHA256SUMS.txt'
function Get-Digest([string]$path) {
    return (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
}
if ($Mode -ne 'Remove') {
    $line = (Get-Content -LiteralPath $manifest -Raw).Trim()
    if ($line -notmatch '^([a-fA-F0-9]{64})  OrbScope\.exe$') { throw 'Manifest non valido.' }
    $expected = $Matches[1]
    if ((Get-Digest $source) -ne $expected) { throw 'SHA256 diverso. Installazione annullata.' }
    $version = [version]((Get-Item -LiteralPath $source).VersionInfo.FileVersion)
    Write-Host "OrbScope $version, SHA256: $expected"
    if ($Mode -eq 'Verify') { return }
}
if (Get-Process -Name 'OrbScope','EE2-GFN' -ErrorAction SilentlyContinue) { throw 'Chiudi OrbScope ed EE2-GFN prima di proseguire.' }
if (Test-Path -LiteralPath $folder) {
    if ((Get-Item -LiteralPath $folder).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Cartella non valida.' }
    if (!(Test-Path -LiteralPath $marker) -or !(Test-Path -LiteralPath $target)) {
        throw 'Cartella gia presente ma non gestita da questo installer.'
    }
    $previous = (Get-Content -LiteralPath $marker -Raw).Trim()
    if ((Get-Digest $target) -ne $previous) { throw 'File installato modificato. Nessuna sovrascrittura.' }
    if ($Mode -ne 'Remove' -and ([version]((Get-Item -LiteralPath $target).VersionInfo.FileVersion)) -gt $version) {
        throw 'Versione installata piu recente.'
    }
} elseif ($Mode -eq 'Remove') {
    throw 'Nessuna installazione trovata.'
}
$shell = New-Object -ComObject WScript.Shell
if ((Test-Path -LiteralPath $link) -and $shell.CreateShortcut($link).TargetPath -ne $target) {
    throw 'Collegamento gia utilizzato da un altro programma.'
}
if ($Mode -eq 'Migrate') {
    # Never modify an unmanaged folder, a mismatched shortcut or a portable copy.
    $oldFolder = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\EE2-GFN'
    $oldExe = Join-Path $oldFolder 'EE2-GFN.exe'
    $oldHash = Join-Path $oldFolder 'EE2-GFN.sha256'
    $oldLink = Join-Path ([Environment]::GetFolderPath('Programs')) 'EE2-GFN.lnk'
    if (!(Test-Path -LiteralPath $oldFolder -PathType Container) -or
        !(Test-Path -LiteralPath $oldExe -PathType Leaf) -or !(Test-Path -LiteralPath $oldHash -PathType Leaf)) {
        throw 'Nessuna installazione EE2-GFN gestita. Usa -Mode Install per una nuova installazione.'
    }
    foreach ($path in @($oldFolder,$oldExe,$oldHash)) {
        if ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw 'Percorso EE2-GFN non valido. Nessun file rimosso.'
        }
    }
    if ((Get-Digest $oldExe) -ne (Get-Content -LiteralPath $oldHash -Raw).Trim()) {
        throw 'EE2-GFN modificato. Nessun file rimosso.'
    }
    if ((Test-Path -LiteralPath $oldLink) -and $shell.CreateShortcut($oldLink).TargetPath -ne $oldExe) {
        throw 'Il collegamento EE2-GFN appartiene a un altro programma.'
    }
}
if ($Mode -eq 'Remove') {
    if (Test-Path -LiteralPath $link) { Remove-Item -LiteralPath $link }
    Remove-Item -LiteralPath $target,$marker
    $runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    $launch = [Microsoft.Win32.Registry]::GetValue('HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run','OrbScope.GameLaunch',$null)
    if ($launch -eq ('"' + $target + '" --wait-game')) {
        Remove-ItemProperty -LiteralPath $runKey -Name 'OrbScope.GameLaunch'
    }
    if (!(Get-ChildItem -LiteralPath $folder -Force)) { Remove-Item -LiteralPath $folder }
    Write-Host 'OrbScope rimosso. EE2 originale e cloudflared non sono stati modificati.'
    return
}
if (!(Test-Path -LiteralPath $folder)) { New-Item -ItemType Directory -Path $folder -Force | Out-Null }
$temp = Join-Path $folder ([IO.Path]::GetRandomFileName())
$backup = "$temp.bak"
$hadTarget = Test-Path -LiteralPath $target
$replaced = $false
try {
    [IO.File]::Copy($source,$temp)
    if ((Get-Digest $temp) -ne $expected) { throw 'Copia non valida.' }
    if ($hadTarget) { [IO.File]::Replace($temp,$target,$backup) } else { [IO.File]::Move($temp,$target) }
    $replaced = $true
    [IO.File]::WriteAllText($marker,$expected)
    $shortcut = $shell.CreateShortcut($link)
    $shortcut.TargetPath = $target
    $shortcut.WorkingDirectory = $folder
    $shortcut.Save()
} catch {
    if ($replaced -and $hadTarget) {
        [IO.File]::Replace($backup,$target,$null)
        [IO.File]::WriteAllText($marker,$previous)
    } elseif ($replaced) {
        Remove-Item -LiteralPath $target,$marker -ErrorAction SilentlyContinue
    }
    throw
} finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
}
if (Test-Path -LiteralPath $backup) { Remove-Item -LiteralPath $backup }
if ($Mode -eq 'Migrate') {
    if ((Get-Digest $target) -ne $expected -or $shell.CreateShortcut($link).TargetPath -ne $target) {
        throw 'Verifica di OrbScope non riuscita. EE2-GFN non e stato rimosso.'
    }
    if (Test-Path -LiteralPath $oldLink) { Remove-Item -LiteralPath $oldLink }
    Remove-Item -LiteralPath $oldExe,$oldHash
    if (!(Get-ChildItem -LiteralPath $oldFolder -Force)) { Remove-Item -LiteralPath $oldFolder }
    Write-Host 'Migrazione da EE2-GFN completata.'
}
Write-Host "Installato: $target. Apri OrbScope dal menu Start."
