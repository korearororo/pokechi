param([switch]$LocalOnly)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$outputDir = Join-Path $projectRoot 'dist'
$outputPath = Join-Path $outputDir 'Pokechi.exe'
$packagePath = Join-Path $projectRoot 'Pokechi-Windows.zip'
$setupPath = Join-Path $projectRoot 'Pokechi-Setup.exe'
$iconPath = Join-Path $projectRoot 'assets\pokechi.ico'
$iconBuilder = Join-Path $projectRoot 'tools\IconBuilder.exe'

if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'Windows .NET Framework C# compiler was not found.'
}

New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
& $compiler /nologo /codepage:65001 /target:exe /optimize+ /out:"$iconBuilder" /reference:System.dll /reference:System.Drawing.dll "$projectRoot\tools\IconBuilder.cs"
if ($LASTEXITCODE -ne 0) { throw "Icon builder failed with exit code $LASTEXITCODE" }
& $iconBuilder (Join-Path $projectRoot 'assets\icon.png') $iconPath
if ($LASTEXITCODE -ne 0) { throw "Icon generation failed with exit code $LASTEXITCODE" }

& $compiler /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu /win32icon:"$iconPath" /out:"$outputPath" /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "$projectRoot\Pokechi.cs" "$projectRoot\PokemonCatalog.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }

Copy-Item -LiteralPath (Join-Path $projectRoot 'assets') -Destination $outputDir -Recurse -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'LICENSE.txt') -Destination $outputDir -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'README.md') -Destination $outputDir -Force
Write-Host "Built: $outputPath"
if (-not $LocalOnly) {
    Compress-Archive -Path (Join-Path $outputDir '*') -DestinationPath $packagePath -Force
    & $compiler /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu /win32icon:"$iconPath" /out:"$setupPath" "/resource:$packagePath,PokechiPayload.zip" /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll "$projectRoot\Installer.cs"
    if ($LASTEXITCODE -ne 0) { throw "Installer build failed with exit code $LASTEXITCODE" }
    Write-Host "Packaged: $packagePath"
    Write-Host "Installer: $setupPath"
} else {
    Write-Host 'Local-only build: ZIP and installer were not created.'
}
