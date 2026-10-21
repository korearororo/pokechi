$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location $projectRoot
try {
    foreach ($test in @(@{ File = 'CatalogTests'; Main = 'Tests' }, @{ File = 'AutoRerollTests'; Main = 'AutoRerollTests' }, @{ File = 'Gen5PreviewTests'; Main = 'Gen5PreviewTests' }, @{ File = 'Gen6CatalogTests'; Main = 'Gen6CatalogTests' }, @{ File = 'NameLayoutTests'; Main = 'NameLayoutTests' }, @{ File = 'SpriteDirectionTests'; Main = 'SpriteDirectionTests' }, @{ File = 'SpriteAnimationTests'; Main = 'SpriteAnimationTests' }, @{ File = 'PokedexScrollTests'; Main = 'PokedexScrollTests' })) {
        $output = Join-Path $PSScriptRoot ($test.File + '.exe')
        & $compiler /nologo /codepage:65001 /target:exe "/main:PokechiDesktop.$($test.Main)" "/out:$output" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Pokechi.cs PokemonCatalog.cs "tests\$($test.File).cs"
        if ($LASTEXITCODE -ne 0) { throw "$($test.File) compilation failed" }
        & $output
        if ($LASTEXITCODE -ne 0) { throw "$($test.File) failed" }
    }
}
finally { Pop-Location }
