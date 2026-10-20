$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:exe /main:PokechiDesktop.Gen8IntegrationTests /out:tests\Gen8IntegrationTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs CloudProgress.cs CloudSyncProtocol.cs CloudStateBridge.cs tests\Gen8IntegrationTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Gen8 integration compilation failed' }
    & .\tests\Gen8IntegrationTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Gen8 integration verification failed' }
} finally { Pop-Location }
