$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$output = Join-Path $PSScriptRoot 'InstallerPathTests.exe'
& $compiler /nologo /codepage:65001 /target:exe /main:PokechiInstaller.InstallerPathTests "/out:$output" /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll (Join-Path $projectRoot 'Installer.cs') (Join-Path $PSScriptRoot 'InstallerPathTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Installer path test compilation failed' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Installer path tests failed' }
