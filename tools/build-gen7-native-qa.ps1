$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:winexe /main:PokechiDesktop.Gen7NativeQA /out:Gen7NativeQA.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Pokechi.cs PokemonCatalog.cs tools\PetUiPreview.cs tools\Gen7NativeQA.cs
    if ($LASTEXITCODE -ne 0) { throw 'Native QA compilation failed' }
    Write-Host 'Built Gen7NativeQA.exe. Launch only with user authorization for visible-window review.'
} finally { Pop-Location }
