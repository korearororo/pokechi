$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$folder = Join-Path $projectRoot ('diagnostics\gen5-mode-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $folder | Out-Null
Copy-Item -LiteralPath (Join-Path $projectRoot 'assets') -Destination $folder -Recurse
$output = Join-Path $PSScriptRoot 'Gen5ModeTests.exe'
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:exe /main:PokechiDesktop.Gen5ModeTests "/out:$output" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $projectRoot 'Pokechi.cs') (Join-Path $projectRoot 'PokemonCatalog.cs') (Join-Path $PSScriptRoot 'Gen5ModeTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Mode tests compilation failed' }
& $output $folder
if ($LASTEXITCODE -ne 0) { throw 'Mode tests failed' }
