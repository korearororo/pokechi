$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:exe /main:PokechiDesktop.KeyboardRecoveryTests /out:tests\KeyboardRecoveryTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Pokechi.cs PokemonCatalog.cs tests\KeyboardRecoveryTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Keyboard recovery test compilation failed' }
    & .\tests\KeyboardRecoveryTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Keyboard recovery tests failed' }
} finally { Pop-Location }
