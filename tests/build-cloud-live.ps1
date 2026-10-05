$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location $root
try {
    New-Item -ItemType Directory -Force -Path diagnostics | Out-Null
    $sources = @(Get-ChildItem -Filter 'Cloud*.cs' | Sort-Object Name | ForEach-Object FullName)
    & $compiler /nologo /codepage:65001 /target:winexe /main:PokechiDesktop.CloudLiveCheck /out:diagnostics\CloudLiveCheck.exe /reference:System.dll /reference:System.Core.dll /reference:System.Security.dll /reference:System.Net.Http.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Pokechi.cs PokemonCatalog.cs @sources tools\CloudLiveCheck.cs
    if ($LASTEXITCODE -ne 0) { throw 'Live check build failed' }
    Write-Output 'Built diagnostics/CloudLiveCheck.exe. Launch with the repository root as its argument.'
} finally { Pop-Location }
