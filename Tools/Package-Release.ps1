param([string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$repoPath = Split-Path -Parent $PSScriptRoot
$buildPath = Join-Path $repoPath 'Builds/ThePit'
$manifest = Get-Content -LiteralPath (Join-Path $buildPath 'manifest.json') -Raw | ConvertFrom-Json
$level = Get-Content -LiteralPath (Join-Path $buildPath 'Level_ThePit.json') -Raw | ConvertFrom-Json
$catalog = Get-Content -LiteralPath (Join-Path $buildPath 'catalog_ThePit.json') -Raw | ConvertFrom-Json
if ($manifest.Name -ne 'The Pit' -or $level.name -ne 'The Pit') {
    throw 'Build The Pit with the updated map name before packaging.'
}
foreach ($assetPath in $catalog.m_InternalIds) {
    if ($assetPath.StartsWith('{ThunderRoad.FileManager.aaModPath}')) {
        $prefix = '{ThunderRoad.FileManager.aaModPath}\ThePit\'
        if (!$assetPath.StartsWith($prefix)) { throw "Unexpected mod asset path: $assetPath" }
        $relative = $assetPath.Substring($prefix.Length)
        if (!(Test-Path -LiteralPath (Join-Path $buildPath $relative) -PathType Leaf)) {
            throw "Missing bundled asset: $relative"
        }
    }
}
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $repoPath 'Builds'
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $repoPath 'README.md') -Destination (Join-Path $buildPath 'README.md') -Force
$zipPath = Join-Path $OutputDirectory ("ThePit-{0}.zip" -f $manifest.ModVersion)
Compress-Archive -LiteralPath $buildPath -DestinationPath $zipPath -Force
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($zipPath)
try {
    $files = @(Get-ChildItem -LiteralPath $buildPath -File)
    $entries = @($archive.Entries | Where-Object Length -GT 0)
    if ($files.Count -ne $entries.Count) { throw 'ZIP entry count differs from the build.' }
    foreach ($entry in $entries) {
        $relative = $entry.FullName.Replace('\', '/')
        if (!$relative.StartsWith('ThePit/')) { throw "Unexpected ZIP folder: $relative" }
        $sourceFile = Join-Path $buildPath $relative.Substring('ThePit/'.Length)
        $stream = $entry.Open()
        try { $hash = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
        if ($hash -ne (Get-FileHash -LiteralPath $sourceFile).Hash) {
            throw "ZIP contents differ: $relative"
        }
    }
    $entries | Select-Object FullName, Length
} finally {
    $archive.Dispose()
}
Get-Item -LiteralPath $zipPath | Select-Object FullName, Length
