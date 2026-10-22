$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:exe /main:ExtraBattlePlaybackTests /out:tests\ExtraBattlePlaybackTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Pokechi.cs PokemonCatalog.cs tests\ExtraBattlePlaybackTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Playback compilation failed' }
    & .\tests\ExtraBattlePlaybackTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Extra battle playback failed' }
} finally { Pop-Location }
