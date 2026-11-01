param([switch]$PrepareOnly)
$ErrorActionPreference = 'Stop'
$repoPath = Split-Path -Parent $PSScriptRoot
$settingsPath = Join-Path $PSScriptRoot 'local.settings.json'
if (!(Test-Path -LiteralPath $settingsPath)) { throw 'Copy local.settings.example.json to local.settings.json and set the SDK and editor paths first.' }
$settings = Get-Content -LiteralPath $settingsPath -Raw | ConvertFrom-Json
& (Join-Path $PSScriptRoot 'Build-Runtime.ps1')
$sdkPath = (Resolve-Path -LiteralPath $settings.sdkPath).Path
if (!(Test-Path -LiteralPath (Join-Path $sdkPath 'ProjectSettings/ProjectVersion.txt'))) { throw 'The configured folder is not a Unity project.' }
$required = Get-Content -LiteralPath (Join-Path $sdkPath 'ProjectSettings/ProjectVersion.txt') -Raw
if ($required -notmatch 'm_EditorVersion: 2021\.3\.38f1\s') { throw 'The SDK editor version changed. Review compatibility before building.' }
$destination = Join-Path $sdkPath 'Assets/Personal/ThePit/Editor'
New-Item -ItemType Directory -Force -Path $destination | Out-Null
$unitySource = Join-Path $repoPath 'Source/Unity'
Get-ChildItem -LiteralPath $unitySource -File -Recurse | Where-Object Name -ne '.gitkeep' | ForEach-Object {
    $relative = $_.FullName.Substring($unitySource.Length).TrimStart('\', '/')
    $target = Join-Path (Join-Path $sdkPath 'Assets/Personal/ThePit') $relative
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
    Copy-Item -LiteralPath $_.FullName -Destination $target -Force
}
[IO.File]::WriteAllText((Join-Path $sdkPath 'Assets/Personal/ThePit/source-path.txt'), $repoPath)
New-Item -ItemType Directory -Force -Path (Join-Path $repoPath 'work') | Out-Null
if ($PrepareOnly) {
    Write-Output 'Generator synchronized. In the open SDK editor: Assets > Refresh, then The Pit > Build Prototype.'
    return
}
if (Get-Process Unity -ErrorAction SilentlyContinue) { throw 'Unity is open. Use -PrepareOnly and run The Pit > Build Prototype in that editor, or close Unity before a background build.' }
$logPath = Join-Path $repoPath 'work/unity-build.log'
$arguments = @('-batchmode', '-projectPath', ('"{0}"' -f $sdkPath), '-buildTarget', 'Win64', '-executeMethod', 'PitPrototypeBuilder.Build', '-pitSource', ('"{0}"' -f $repoPath), '-logFile', ('"{0}"' -f $logPath))
$process = Start-Process -FilePath $settings.unityEditorPath -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Unity build failed ($($process.ExitCode)); see $logPath" }
Write-Output "Build completed. Output: $(Join-Path $repoPath 'Builds/ThePitPrototype')"
