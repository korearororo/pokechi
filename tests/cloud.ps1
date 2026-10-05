$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $compiler /nologo /codepage:65001 /target:exe /out:tests\CloudApiTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll CloudApi.cs tests\CloudApiTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Cloud API test compilation failed' }
    & .\tests\CloudApiTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Cloud API tests failed' }
    & $compiler /nologo /codepage:65001 /target:exe /out:tests\CloudOAuthTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll CloudApi.cs CloudOAuth.cs tests\CloudOAuthTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Cloud OAuth test compilation failed' }
    & .\tests\CloudOAuthTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Cloud OAuth tests failed' }
    & $compiler /nologo /codepage:65001 /target:exe /main:PokechiDesktop.CloudProgressTests /out:tests\CloudProgressTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs CloudProgress.cs CloudSyncProtocol.cs CloudStateBridge.cs tests\CloudProgressTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Cloud progress test compilation failed' }
    & .\tests\CloudProgressTests.exe (Get-Location).Path
    if ($LASTEXITCODE -ne 0) { throw 'Cloud progress tests failed' }
    & $compiler /nologo /codepage:65001 /target:exe /main:PokechiDesktop.CloudStoreTests /out:tests\CloudStoreTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Security.dll /reference:System.Net.Http.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs CloudProgress.cs CloudSyncProtocol.cs CloudApi.cs CloudLocalStore.cs tests\CloudStoreTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Cloud store test compilation failed' }
    & .\tests\CloudStoreTests.exe (Get-Location).Path
    if ($LASTEXITCODE -ne 0) { throw 'Cloud store tests failed' }
    & $compiler /nologo /codepage:65001 /target:exe /main:PokechiDesktop.CloudAccountTests /out:tests\CloudAccountTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Security.dll /reference:System.Net.Http.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs CloudProgress.cs CloudSyncProtocol.cs CloudApi.cs CloudLocalStore.cs CloudAccount.cs tests\CloudAccountTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Cloud account test compilation failed' }
    & .\tests\CloudAccountTests.exe (Get-Location).Path
    if ($LASTEXITCODE -ne 0) { throw 'Cloud account tests failed' }
    $cloudSources = @(Get-ChildItem -Filter 'Cloud*.cs' | Sort-Object Name | ForEach-Object FullName)
    & $compiler /nologo /codepage:65001 /target:exe /main:PokechiDesktop.CloudRuntimeTests /out:tests\CloudRuntimeTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Security.dll /reference:System.Net.Http.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs @cloudSources tests\CloudRuntimeTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Cloud runtime test compilation failed' }
    & .\tests\CloudRuntimeTests.exe (Get-Location).Path
    if ($LASTEXITCODE -ne 0) { throw 'Cloud runtime tests failed' }
} finally { Pop-Location }
