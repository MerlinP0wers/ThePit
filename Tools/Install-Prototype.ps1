param([string]$GamePath)
$ErrorActionPreference = 'Stop'
$repoPath = Split-Path -Parent $PSScriptRoot
if (!$GamePath) {
    $settings = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'local.settings.json') -Raw | ConvertFrom-Json
    $GamePath = $settings.gamePath
}
if (!$GamePath -or !(Test-Path -LiteralPath (Join-Path $GamePath 'BladeAndSorcery.exe'))) { throw 'Specify the PCVR game installation directory with -GamePath.' }
if (Get-Process BladeAndSorcery -ErrorAction SilentlyContinue) { throw 'Close Blade & Sorcery before installing the prototype.' }
$source = Join-Path $repoPath 'Builds/ThePitPrototype'
if (!(Test-Path -LiteralPath (Join-Path $source 'manifest.json'))) { throw 'Build the prototype before installing it.' }
if (!(Get-ChildItem -LiteralPath $source -Filter '*.bundle' -Recurse)) { throw 'No asset bundles found in the build.' }
$mods = Join-Path $GamePath 'BladeAndSorcery_Data/StreamingAssets/Mods'
$target = Join-Path $mods 'ThePitPrototype'
# Only copy into this mod's directory. Existing unrelated mods are untouched.
New-Item -ItemType Directory -Force -Path $target | Out-Null
Get-ChildItem -LiteralPath $source -File -Recurse | ForEach-Object {
    $relative = $_.FullName.Substring($source.Length).TrimStart('\', '/')
    $destination = Join-Path $target $relative
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
    Copy-Item -LiteralPath $_.FullName -Destination $destination -Force
}
Write-Output "Installed to $target"
