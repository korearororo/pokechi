$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $cloudSources = @(Get-ChildItem -Filter 'Cloud*.cs' | Sort-Object Name | ForEach-Object FullName)
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:exe /main:PokechiDesktop.ShutdownCancellationTests /out:tests\ShutdownCancellationTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Security.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Pokechi.cs PokemonCatalog.cs @cloudSources tests\ShutdownCancellationTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Shutdown cancellation test compilation failed' }
    & .\tests\ShutdownCancellationTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Shutdown cancellation tests failed' }
} finally { Pop-Location }
