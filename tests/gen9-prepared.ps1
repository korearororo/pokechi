$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    python -X utf8 -B tests/VerifyGen9Prepared.py
    if ($LASTEXITCODE -ne 0) { throw 'Prepared source/hash verification failed' }
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /target:exe /out:tests\Gen9PreparedDecodeTests.exe /reference:System.dll /reference:System.Drawing.dll tests\Gen9PreparedDecodeTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Native decoder test compilation failed' }
    & .\tests\Gen9PreparedDecodeTests.exe diagnostics\gen9-gdi-expected.csv
    if ($LASTEXITCODE -ne 0) { throw 'Native prepared GIF decoding failed' }
} finally { Pop-Location }
