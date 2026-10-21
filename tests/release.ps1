$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $cloudSources = @(Get-ChildItem -Filter 'Cloud*.cs' | Sort-Object Name | ForEach-Object FullName)
    & $compiler /nologo /codepage:65001 /target:exe /main:PokechiDesktop.ReleaseTests /out:tests\ReleaseTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Security.dll /reference:System.Net.Http.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs @cloudSources tests\ReleaseTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Release tests compilation failed' }
    & .\tests\ReleaseTests.exe (Get-Location).Path
    if ($LASTEXITCODE -ne 0) { throw 'Release tests failed' }
} finally { Pop-Location }
