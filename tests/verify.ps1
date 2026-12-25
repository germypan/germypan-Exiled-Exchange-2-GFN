$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$renderer = Join-Path $root 'upstream/ee2/renderer'
$test = Join-Path $renderer 'specs/Parser/gfn.test.ts'
if (Test-Path $test) { throw "File di test già presente. Usa una copia pulita di EE2." }
$env:GFN_DATA = (New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid()))).FullName
Push-Location $renderer
try {
    Copy-Item "$PSScriptRoot/ee2.test.ts" $test
    Copy-Item "$root/docs/ESEMPIO.txt" "$env:GFN_DATA/sample.txt"
    $env:GFN_STAGE = 'export'
    npx --no-install vitest run specs/Parser/gfn.test.ts
    if ($LASTEXITCODE -ne 0) { throw 'Esportazione fallita' }
    node "$root/tests/requests.test.mjs"
    if ($LASTEXITCODE -ne 0) { throw "Richieste EE2 diverse" }
    $env:GFN_STAGE = 'compare'
    dotnet restore "$root/tests" --locked-mode
    if ($LASTEXITCODE -ne 0) { throw "Restore fallita" }
    dotnet run --project "$root/tests" -c Release --no-restore -- "$env:GFN_DATA/input.json" "$env:GFN_DATA/output.json"
    if ($LASTEXITCODE -ne 0) { throw 'Relay fallito' }
    npx --no-install vitest run specs/Parser/gfn.test.ts
    if ($LASTEXITCODE -ne 0) { throw 'Confronto fallito' }
} finally {
    Remove-Item -LiteralPath $test -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $env:GFN_DATA -Recurse -Force
    Remove-Item Env:GFN_DATA,Env:GFN_STAGE -ErrorAction SilentlyContinue
    Pop-Location
}
