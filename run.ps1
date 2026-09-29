$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$app = Join-Path $projectRoot 'dist\Pokechi.exe'
if (-not (Test-Path -LiteralPath $app)) { & (Join-Path $projectRoot 'build.ps1') }
Start-Process -FilePath $app
