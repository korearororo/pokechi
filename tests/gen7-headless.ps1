$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location $projectRoot
try {
    & python -X utf8 -B tools/VerifyGen7Prepared.py
    if ($LASTEXITCODE -ne 0) { throw 'Gen7 research asset verification failed' }
    & python -X utf8 -B tools/VerifyGen7Integration.py
    if ($LASTEXITCODE -ne 0) { throw 'Gen7 app asset verification failed' }
    & python -X utf8 -B tools/VerifyGen7ReviewCorrections.py
    if ($LASTEXITCODE -ne 0) { throw 'Gen7 review correction verification failed' }
    & python -X utf8 -B tools/VerifyMarshadowCalmReview.py
    if ($LASTEXITCODE -ne 0) { throw 'Marshadow calm-state palette verification failed' }
    & python -X utf8 -B tests/VerifyGen7ReviewMatrix.py
    if ($LASTEXITCODE -ne 0) { throw 'Gen7 review matrix preservation test failed' }
    & python -X utf8 -B tests/VerifyGen7EvolutionPaths.py
    if ($LASTEXITCODE -ne 0) { throw 'Gen7 evolution path comparison test failed' }
    & $compiler /nologo /codepage:65001 /target:exe /main:PokechiDesktop.Gen7HeadlessTests /out:tests\Gen7HeadlessTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Pokechi.cs PokemonCatalog.cs tools\PetUiPreview.cs tests\Gen7HeadlessTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Gen7 headless test compilation failed' }
    & .\tests\Gen7HeadlessTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Gen7 headless tests failed' }
    & $compiler /nologo /codepage:65001 /target:exe /main:PokechiDesktop.NameLayoutTests /out:tests\NameLayoutTests.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Pokechi.cs PokemonCatalog.cs tests\NameLayoutTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Name layout compilation failed' }
    & .\tests\NameLayoutTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Name layout tests failed' }
} finally {
    Pop-Location
}
