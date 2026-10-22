param([string]$OutputRoot, [switch]$Promote)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    if (!$OutputRoot) { $OutputRoot = Join-Path (Get-Location) ('diagnostics\arceus-legend-build-' + [Guid]::NewGuid().ToString('N')) }
    $OutputRoot = [IO.Path]::GetFullPath($OutputRoot)
    New-Item -ItemType Directory -Path $OutputRoot -Force | Out-Null
    New-Item -ItemType Directory -Path diagnostics -Force | Out-Null
    & 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /out:diagnostics\MakeArceusLegendPreview.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll tools\MakeArceusLegendPreview.cs
    if ($LASTEXITCODE -ne 0) { throw 'Palette builder compilation failed' }
    $records = @()
    foreach ($color in @('normal','shiny')) {
        foreach ($motion in @('idle','walk','walk_left')) {
            $baseColor = if ($color -eq 'normal') { 'default' } else { 'shiny' }
            $baseMotion = if ($motion -eq 'idle') { 'idle' } else { 'walk' }
            $source = "assets/pokemon/gen4/arceus/${baseColor}_${baseMotion}_8fps.gif"
            $mask = "assets/pokemon/gen4/arceus/default_${baseMotion}_8fps.gif"
            $name = "${color}_${motion}.gif"
            $folder = Join-Path $OutputRoot "${color}_${motion}"
            $flags = @('--light-gold','--production',"--output=$name","--mask=$mask")
            if ($motion -eq 'walk_left') { $flags += '--flip' }
            & .\diagnostics\MakeArceusLegendPreview.exe $source $folder @flags
            if ($LASTEXITCODE -ne 0) { throw "Sprite preparation failed: $name" }
            $result = Join-Path $folder $name
            $target = "assets/pokemon/special/arceus_legend/$name"
            if ($Promote) {
                New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
                Copy-Item -LiteralPath $result -Destination $target -Force
            }
            $records += [pscustomobject]@{ source=$source; sourceSha256=(Get-FileHash $source).Hash; mask=$mask; maskSha256=(Get-FileHash $mask).Hash; target=$target; sha256=(Get-FileHash $result).Hash; mirrored=($motion -eq 'walk_left'); profile='light-gold-v3'; frames=120; delayMs=50; durationMs=6000 }
        }
    }
    $records | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $OutputRoot 'provenance.json') -Encoding UTF8
    if ($Promote) { Copy-Item -LiteralPath (Join-Path $OutputRoot 'provenance.json') -Destination 'assets/pokemon/special/arceus_legend/provenance.json' -Force }
    Write-Host "PASS six original-pixel palette animations: $OutputRoot. Promoted: $Promote"
} finally { Pop-Location }
