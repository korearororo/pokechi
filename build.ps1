param([switch]$LocalOnly)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$outputDir = Join-Path $projectRoot 'dist'
$outputPath = Join-Path $outputDir 'Pokechi.exe'
$packagePath = Join-Path $projectRoot 'Pokechi-Windows.zip'
$setupPath = Join-Path $projectRoot 'Pokechi-Setup.exe'
$setupPayloadPath = Join-Path $outputDir 'Pokechi-Setup-Payload.zip'
$iconPath = Join-Path $projectRoot 'assets\pokechi.ico'
$iconBuilder = Join-Path $projectRoot 'tools\IconBuilder.exe'

if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'Windows .NET Framework C# compiler was not found.'
}

New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
$cloudConfig = Join-Path $projectRoot 'pokechi-cloud.json'
if (Test-Path -LiteralPath $cloudConfig) {
    $configValidator = Join-Path $projectRoot 'tools\ValidateCloudConfig.exe'
    & $compiler /nologo /codepage:65001 /target:exe /out:"$configValidator" /reference:System.dll /reference:System.Core.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll "$projectRoot\CloudApi.cs" "$projectRoot\tools\ValidateCloudConfig.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Cloud configuration validator build failed' }
    & $configValidator $cloudConfig
    if ($LASTEXITCODE -ne 0) { throw 'Cloud configuration is unsafe or invalid; packaging stopped' }
} else {
    $staleConfig = Join-Path $outputDir 'pokechi-cloud.json'
    if (Test-Path -LiteralPath $staleConfig) { Remove-Item -LiteralPath $staleConfig }
}
& $compiler /nologo /codepage:65001 /target:exe /optimize+ /out:"$iconBuilder" /reference:System.dll /reference:System.Drawing.dll "$projectRoot\tools\IconBuilder.cs"
if ($LASTEXITCODE -ne 0) { throw "Icon builder failed with exit code $LASTEXITCODE" }
& $iconBuilder (Join-Path $projectRoot 'assets\icon.png') $iconPath
if ($LASTEXITCODE -ne 0) { throw "Icon generation failed with exit code $LASTEXITCODE" }

$cloudSources = @(Get-ChildItem -LiteralPath $projectRoot -Filter 'Cloud*.cs' | Sort-Object Name | ForEach-Object FullName)
& $compiler /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu /win32icon:"$iconPath" /out:"$outputPath" /reference:System.dll /reference:System.Core.dll /reference:System.Security.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "$projectRoot\Pokechi.cs" "$projectRoot\PokemonCatalog.cs" @cloudSources
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }

$outputAssetsDir = Join-Path $outputDir 'assets'
$outputThemeDir = Join-Path $outputAssetsDir 'generation-themes'
foreach ($directory in @($outputDir, $outputAssetsDir, $outputThemeDir)) {
    if ((Test-Path -LiteralPath $directory) -and
        ((Get-Item -LiteralPath $directory).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
        throw "Refusing to package through a linked directory: $directory"
    }
}
Copy-Item -LiteralPath (Join-Path $projectRoot 'assets') -Destination $outputDir -Recurse -Force
$shippedThemes = @(
    'egg-center-v2.png',
    'gen1-version-v2.png',
    'gen2-version-v2.png',
    'gen3-oras-v3.png',
    'gen4-version-v2.png',
    'gen5-black-white.png',
    'gen6-xy.png',
    'gen7-sun-moon.png',
    'gen8-sword-shield.png',
    'legends-arceus.png',
    'gen9-scarlet-violet.png'
)
$excludedThemes = @(
    'egg-pokemon-center.png',
    'gen1-cover-colors.png',
    'gen1-kanto.png',
    'gen1-mainline-ui.png',
    'gen2-cover-colors.png',
    'gen2-johto.png',
    'gen2-mainline-ui.png',
    'gen3-cover-colors.png',
    'gen3-hoenn.png',
    'gen3-mainline-ui.png',
    'gen3-version-v2.png',
    'gen4-cover-colors.png',
    'gen4-mainline-ui.png',
    'gen4-sinnoh.png',
    'legends-za.png'
)
$sourceThemeDir = Join-Path $projectRoot 'assets\generation-themes'
$sourceThemeNames = @(Get-ChildItem -LiteralPath $sourceThemeDir -File | ForEach-Object Name)
$listedThemes = @($shippedThemes + $excludedThemes)
if ($sourceThemeNames.Count -ne $listedThemes.Count -or
    @($sourceThemeNames | Where-Object { $_ -notin $listedThemes }).Count -ne 0 -or
    @($listedThemes | Where-Object { $_ -notin $sourceThemeNames }).Count -ne 0) {
    throw 'Theme packaging list is out of sync with assets/generation-themes.'
}
foreach ($name in $excludedThemes) {
    $target = Join-Path $outputThemeDir $name
    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Force }
}
Write-Host "Packaged generation themes: $($shippedThemes.Count) active; $($excludedThemes.Count) source-only"
Copy-Item -LiteralPath (Join-Path $projectRoot 'LICENSE.txt') -Destination $outputDir -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'README.md') -Destination $outputDir -Force
if (Test-Path -LiteralPath $cloudConfig) { Copy-Item -LiteralPath $cloudConfig -Destination $outputDir -Force }
Write-Host "Built: $outputPath"
if (-not $LocalOnly) {
    $packageFiles = @($outputPath, (Join-Path $outputDir 'assets'), (Join-Path $outputDir 'LICENSE.txt'), (Join-Path $outputDir 'README.md'))
    if (Test-Path -LiteralPath $cloudConfig) { $packageFiles += Join-Path $outputDir 'pokechi-cloud.json' }
    Compress-Archive -Path $packageFiles -DestinationPath $packagePath -Force
    $packageBuilder = Join-Path $projectRoot 'tools\PackageBuilder.exe'
    & $compiler /nologo /codepage:65001 /target:exe /optimize+ /out:"$packageBuilder" /reference:System.dll /reference:System.Core.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll "$projectRoot\tools\PackageBuilder.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Setup payload builder compilation failed' }
    & $packageBuilder $outputDir $setupPayloadPath
    if ($LASTEXITCODE -ne 0) { throw 'Setup payload deduplication failed' }
    & $compiler /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu /win32icon:"$iconPath" /out:"$setupPath" "/resource:$setupPayloadPath,PokechiPayload.zip" /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll "$projectRoot\Installer.cs"
    if ($LASTEXITCODE -ne 0) { throw "Installer build failed with exit code $LASTEXITCODE" }
    Write-Host "Packaged: $packagePath"
    Write-Host "Installer: $setupPath"
} else {
    Write-Host 'Local-only build: ZIP and installer were not created.'
}
