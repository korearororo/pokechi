$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:exe /main:PokechiDesktop.Gen9IntegrationTests /out:tests\Gen9IntegrationTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs CloudProgress.cs CloudSyncProtocol.cs CloudStateBridge.cs tests\Gen9IntegrationTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Gen9 integration compilation failed' }
    & .\tests\Gen9IntegrationTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Gen9 integration verification failed' }
} finally { Pop-Location }
