$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:exe /main:ExtraBattleFormsTests /out:tests\ExtraBattleFormsTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs CloudProgress.cs CloudSyncProtocol.cs CloudStateBridge.cs tests\ExtraBattleFormsTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Extra battle forms compilation failed' }
    & .\tests\ExtraBattleFormsTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Extra battle forms tests failed' }
} finally { Pop-Location }
