param(
    [Parameter(Mandatory)][string]$PayloadDir,
    [string]$Compiler='ISCC.exe'
)
$ErrorActionPreference='Stop'
$directory=(Resolve-Path -LiteralPath $PayloadDir).Path
$exe=Join-Path $directory 'OrbScope.exe'
$digest=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
[IO.File]::WriteAllText((Join-Path $directory 'OrbScope.sha256'),$digest)
& $Compiler /Qp "/DPayloadDir=$directory" (Join-Path $PSScriptRoot 'OrbScope.iss')
if($LASTEXITCODE){throw "ISCC failed ($LASTEXITCODE)"}
