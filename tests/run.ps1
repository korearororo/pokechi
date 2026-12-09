$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location $projectRoot
try {
    $testNames = @(
        'CatalogTests'
        'AutoRerollTests'
        'Gen5PreviewTests'
        'Gen6CatalogTests'
        'NameLayoutTests'
        'SpriteDirectionTests'
        'SpriteAnimationTests'
        'PokedexScrollTests'
        'PokedexAnimationFallbackTests'
    )
    foreach ($name in $testNames) {
        $entryPoint = if ($name -eq 'CatalogTests') { 'Tests' } else { $name }
        $output = Join-Path $PSScriptRoot ($name + '.exe')
        & $compiler /nologo /codepage:65001 /target:exe "/main:PokechiDesktop.$entryPoint" "/out:$output" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Pokechi.cs PokemonCatalog.cs "tests\$name.cs"
        if ($LASTEXITCODE -ne 0) { throw "$name compilation failed" }
        & $output
        if ($LASTEXITCODE -ne 0) { throw "$name failed" }
    }
}
finally { Pop-Location }
