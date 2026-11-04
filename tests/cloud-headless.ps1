$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Windows .NET Framework C# compiler was not found' }
Push-Location $projectRoot
try {
    & $compiler /nologo /codepage:65001 /target:exe /out:tests\CloudSyncTimingTests.exe CloudSyncTiming.cs tests\CloudSyncTimingTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Cloud timing test compilation failed' }
    & .\tests\CloudSyncTimingTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Cloud timing tests failed' }

    & $compiler /nologo /codepage:65001 /target:exe /main:PokechiDesktop.CloudProgressTests /out:tests\CloudProgressTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs CloudProgress.cs CloudSyncProtocol.cs CloudStateBridge.cs tests\CloudProgressTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Cloud progress test compilation failed' }
    & .\tests\CloudProgressTests.exe $projectRoot
    if ($LASTEXITCODE -ne 0) { throw 'Cloud progress tests failed' }

    & $compiler /nologo /codepage:65001 /target:exe /main:PokechiDesktop.CloudStoreTests /out:tests\CloudStoreTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Security.dll /reference:System.Net.Http.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs CloudProgress.cs CloudSyncProtocol.cs CloudApi.cs CloudLocalStore.cs tests\CloudStoreTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Cloud store test compilation failed' }
    & .\tests\CloudStoreTests.exe $projectRoot
    if ($LASTEXITCODE -ne 0) { throw 'Cloud store tests failed' }

    & $compiler /nologo /codepage:65001 /target:exe /main:PokechiDesktop.CloudAccountTests /out:tests\CloudAccountTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Security.dll /reference:System.Net.Http.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs CloudProgress.cs CloudSyncProtocol.cs CloudApi.cs CloudLocalStore.cs CloudAccount.cs tests\CloudAccountTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Cloud account test compilation failed' }
    & .\tests\CloudAccountTests.exe $projectRoot
    if ($LASTEXITCODE -ne 0) { throw 'Cloud account tests failed' }
} finally { Pop-Location }
