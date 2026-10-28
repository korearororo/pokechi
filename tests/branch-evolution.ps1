$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$testExe = Join-Path $PSScriptRoot 'BranchEvolutionTests.exe'

& $compiler /nologo /codepage:65001 /target:exe /main:PokechiDesktop.BranchEvolutionTests /out:$testExe /reference:System.dll /reference:System.Core.dll (Join-Path $root 'PokemonCatalog.cs') (Join-Path $PSScriptRoot 'BranchEvolutionTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Branch evolution test compilation failed' }
Push-Location $root
try {
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw 'Branch evolution tests failed' }
} finally {
    Pop-Location
}
