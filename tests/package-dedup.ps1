$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $compiler /nologo /codepage:65001 /target:exe /main:PokechiInstaller.PackageDedupTests /out:tests\PackageDedupTests.exe /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll Installer.cs tests\PackageDedupTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Package dedup test compilation failed' }
    & .\tests\PackageDedupTests.exe .\dist\Pokechi-Setup-Payload.zip .\dist
    if ($LASTEXITCODE -ne 0) { throw 'Package dedup test failed' }
    $setup = (Resolve-Path .\Pokechi-Setup.exe).Path
    $verify = Start-Process -FilePath $setup -ArgumentList '/verify' -PassThru -Wait -WindowStyle Hidden
    if ($verify.ExitCode -ne 0) { throw 'Installer payload verification failed' }
} finally {
    Pop-Location
}
