$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:exe /main:PokechiDesktop.PokedexSearchTests /out:tests\PokedexSearchTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Pokechi.cs PokemonCatalog.cs tests\PokedexSearchTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Search test compilation failed' }
    & .\tests\PokedexSearchTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Search verification failed' }
} finally { Pop-Location }
