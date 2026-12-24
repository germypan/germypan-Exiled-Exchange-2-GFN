[CmdletBinding()]
param(
    [ValidateSet('Install','Remove','Verify')]
    [string]$Mode = 'Install'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$folder = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\EE2-GFN'
$target = Join-Path $folder 'EE2-GFN.exe'
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'EE2-GFN.lnk'
$marker = Join-Path $folder 'EE2-GFN.sha256'
$source = Join-Path $PSScriptRoot 'EE2-GFN.exe'
$manifest = Join-Path $PSScriptRoot 'SHA256SUMS.txt'
function Get-Digest([string]$path) {
    return (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
}
if ($Mode -ne 'Remove') {
    $line = (Get-Content -LiteralPath $manifest -Raw).Trim()
    if ($line -notmatch '^([a-fA-F0-9]{64})  EE2-GFN\.exe$') { throw 'Manifest non valido.' }
    $expected = $Matches[1]
    if ((Get-Digest $source) -ne $expected) { throw 'SHA256 diverso. Installazione annullata.' }
    $version = [version]((Get-Item -LiteralPath $source).VersionInfo.FileVersion)
    Write-Host "EE2-GFN $version, SHA256: $expected"
    if ($Mode -eq 'Verify') { return }
}
if (Get-Process -Name 'EE2-GFN' -ErrorAction SilentlyContinue) { throw 'Chiudi EE2-GFN prima di proseguire.' }
if (Test-Path -LiteralPath $folder) {
    if ((Get-Item -LiteralPath $folder).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Cartella non valida.' }
    if (!(Test-Path -LiteralPath $marker) -or !(Test-Path -LiteralPath $target)) {
        throw 'Cartella gia presente ma non gestita da questo installer.'
    }
    $previous = (Get-Content -LiteralPath $marker -Raw).Trim()
    if ((Get-Digest $target) -ne $previous) { throw 'File installato modificato. Nessuna sovrascrittura.' }
    if ($Mode -eq 'Install' -and ([version]((Get-Item -LiteralPath $target).VersionInfo.FileVersion)) -gt $version) {
        throw 'Versione installata piu recente.'
    }
} elseif ($Mode -eq 'Remove') {
    throw 'Nessuna installazione trovata.'
}
$shell = New-Object -ComObject WScript.Shell
if ((Test-Path -LiteralPath $link) -and $shell.CreateShortcut($link).TargetPath -ne $target) {
    throw 'Collegamento gia utilizzato da un altro programma.'
}
if ($Mode -eq 'Remove') {
    if (Test-Path -LiteralPath $link) { Remove-Item -LiteralPath $link }
    Remove-Item -LiteralPath $target,$marker
    if (!(Get-ChildItem -LiteralPath $folder -Force)) { Remove-Item -LiteralPath $folder }
    Write-Host 'EE2-GFN rimosso. EE2 originale e cloudflared non sono stati modificati.'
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
Write-Host "Installato: $target. Apri EE2-GFN dal menu Start."
