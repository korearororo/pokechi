$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$distRoot = Join-Path $projectRoot 'dist'
$zipPath = Join-Path $projectRoot 'Pokechi-Windows.zip'
$setupPath = Join-Path $projectRoot 'Pokechi-Setup.exe'

foreach ($path in @($distRoot, $zipPath, $setupPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing package input: $path" }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$sha = [System.Security.Cryptography.SHA256]::Create()
try {
    $source = @{}
    $assetsRoot = Join-Path $projectRoot 'assets'
    foreach ($file in Get-ChildItem -LiteralPath $assetsRoot -Recurse -File) {
        $relative = 'assets/' + $file.FullName.Substring($assetsRoot.Length + 1).Replace('\', '/')
        $source[$relative] = $file.FullName
    }
    foreach ($name in @('LICENSE.txt', 'README.md')) {
        $source[$name] = Join-Path $projectRoot $name
    }
    $cloudConfig = Join-Path $projectRoot 'pokechi-cloud.json'
    if (Test-Path -LiteralPath $cloudConfig) { $source['pokechi-cloud.json'] = $cloudConfig }
    $expected = @{}
    foreach ($file in Get-ChildItem -LiteralPath $distRoot -Recurse -File) {
        $relative = $file.FullName.Substring($distRoot.Length + 1).Replace('\', '/')
        $expected[$relative] = $file.FullName
    }
    if (-not $expected.ContainsKey('Pokechi.exe')) { throw 'Built app executable is missing' }
    foreach ($relative in $source.Keys) {
        if (-not $expected.ContainsKey($relative)) { throw "Missing built source file: $relative" }
    }
    foreach ($relative in $expected.Keys) {
        if ($relative -ne 'Pokechi.exe' -and -not $source.ContainsKey($relative)) {
            throw "Stale or unexpected built file: $relative"
        }
    }
    $actual = @{}
    $zip = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        foreach ($entry in $zip.Entries) {
            $relative = $entry.FullName.Replace('\', '/')
            if ($relative.EndsWith('/')) { continue }
            if ($relative.StartsWith('/') -or $relative.Split('/') -contains '..') {
                throw "Unsafe ZIP path: $relative"
            }
            if ($actual.ContainsKey($relative)) { throw "Duplicate ZIP entry: $relative" }
            if (-not $expected.ContainsKey($relative)) { throw "Unexpected ZIP entry: $relative" }
            $actual[$relative] = $true
            $entryStream = $entry.Open()
            try { $entryHash = [BitConverter]::ToString($sha.ComputeHash($entryStream)) }
            finally { $entryStream.Dispose() }
            $sourceStream = [System.IO.File]::OpenRead($expected[$relative])
            try { $sourceHash = [BitConverter]::ToString($sha.ComputeHash($sourceStream)) }
            finally { $sourceStream.Dispose() }
            if ($entryHash -ne $sourceHash) { throw "ZIP content mismatch: $relative" }
            if ($relative -ne 'Pokechi.exe') {
                $repositoryStream = [System.IO.File]::OpenRead($source[$relative])
                try { $repositoryHash = [BitConverter]::ToString($sha.ComputeHash($repositoryStream)) }
                finally { $repositoryStream.Dispose() }
                if ($entryHash -ne $repositoryHash) { throw "Packaged source content mismatch: $relative" }
            }
        }
    } finally { $zip.Dispose() }
    foreach ($relative in $expected.Keys) {
        if (-not $actual.ContainsKey($relative)) { throw "Missing ZIP entry: $relative" }
    }
    $gen9Count = @($actual.Keys | Where-Object { $_ -match '^assets/pokemon/gen9/.+\.gif$' }).Count
    if ($gen9Count -ne 834) { throw "Expected 834 Gen9 GIFs, found $gen9Count" }
    foreach ($relative in @('Pokechi.exe', 'assets/pokemon-gen9-data.csv',
                            'assets/pokemon-gen9-paths.csv',
                            'assets/generation-themes/gen9-scarlet-violet.png')) {
        if (-not $actual.ContainsKey($relative)) { throw "Missing Gen9 package entry: $relative" }
    }

    # Loading metadata and a resource stream does not invoke the installer's entry point.
    $assembly = [System.Reflection.Assembly]::LoadFile($setupPath)
    $payload = $assembly.GetManifestResourceStream('PokechiPayload.zip')
    if ($null -eq $payload) { throw 'Installer has no PokechiPayload.zip resource' }
    try { $payloadHash = [BitConverter]::ToString($sha.ComputeHash($payload)) }
    finally { $payload.Dispose() }
    $zipStream = [System.IO.File]::OpenRead($zipPath)
    try { $zipHash = [BitConverter]::ToString($sha.ComputeHash($zipStream)) }
    finally { $zipStream.Dispose() }
    if ($payloadHash -ne $zipHash) { throw 'Installer payload differs from ZIP' }

    Write-Host "PASS: $($actual.Count) packaged files match dist and source; $gen9Count Gen9 GIFs; installer payload equals ZIP"
} finally { $sha.Dispose() }
