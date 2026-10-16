$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$output = Join-Path $PSScriptRoot 'PetUiPreview.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Windows .NET Framework C# compiler was not found' }
& $compiler /nologo /codepage:65001 /target:winexe /main:PokechiDesktop.PetUiPreview "/out:$output" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $projectRoot 'Pokechi.cs') (Join-Path $projectRoot 'PokemonCatalog.cs') (Join-Path $PSScriptRoot 'PetUiPreview.cs')
if ($LASTEXITCODE -ne 0) { throw 'Review preview compilation failed' }
Write-Host "Built review preview without launching it: $output"
