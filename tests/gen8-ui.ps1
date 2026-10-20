$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:exe /main:PokechiDesktop.Gen8UiTests /out:Gen8UiTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Pokechi.cs PokemonCatalog.cs tests\Gen8UiTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Gen8 UI compilation failed' }
    & .\Gen8UiTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Gen8 offscreen UI tests failed' }
} finally { Pop-Location }
