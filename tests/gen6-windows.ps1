$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location $projectRoot
try {
    $cloudSources = @(Get-ChildItem -Filter 'Cloud*.cs' | Sort-Object Name | ForEach-Object FullName)
    & $compiler /nologo /codepage:65001 /target:exe /main:PokechiDesktop.Gen6WindowsTests /out:tests\Gen6WindowsTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Security.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Pokechi.cs PokemonCatalog.cs @cloudSources tests\Gen6WindowsTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Gen6 Windows regression compilation failed' }
    & .\tests\Gen6WindowsTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Gen6 Windows regression failed' }
} finally { Pop-Location }
