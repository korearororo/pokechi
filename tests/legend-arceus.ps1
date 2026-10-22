$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:exe /main:LegendArceusTests /out:tests\LegendArceusTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs CloudProgress.cs CloudSyncProtocol.cs CloudStateBridge.cs tests\LegendArceusTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Legend Arceus compilation failed' }
    & .\tests\LegendArceusTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Legend Arceus tests failed' }
} finally { Pop-Location }
