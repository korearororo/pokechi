$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $smokeRoot = Join-Path (Get-Location) ('diagnostics\gen9-package-smoke-' + [Guid]::NewGuid().ToString('N'))
    $installedRoot = Join-Path $smokeRoot '한글 사용자\설치 폴더\Pokechi'
    $isolatedData = Join-Path $smokeRoot '한글 사용자\저장'
    New-Item -ItemType Directory -Path $installedRoot -Force | Out-Null
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory((Join-Path (Get-Location) 'Pokechi-Windows.zip'), $installedRoot)
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /target:exe /out:tests\Gen9PackageSmokeTests.exe /reference:System.dll tests\Gen9PackageSmokeTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Packaged smoke test compilation failed' }
    foreach ($phase in @('seed','restore','restore')) {
        & .\tests\Gen9PackageSmokeTests.exe $installedRoot $isolatedData $phase
        if ($LASTEXITCODE -ne 0) { throw "Actual packaged smoke failed: $phase" }
    }
    Write-Host "PASS package extraction and three-process save/restart checks: $smokeRoot. Registry, real install location, shortcuts, user save and cloud untouched."
} finally { Pop-Location }
