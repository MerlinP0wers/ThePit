$ErrorActionPreference = 'Stop'
$repoPath = Split-Path -Parent $PSScriptRoot
$settings = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'local.settings.json') -Raw | ConvertFrom-Json
$managed = Join-Path $settings.gamePath 'BladeAndSorcery_Data/Managed'
if (!(Test-Path -LiteralPath (Join-Path $managed 'ThunderRoad.dll'))) { throw 'Configure the installed PCVR game path first.' }
$editorData = Join-Path (Split-Path -Parent $settings.unityEditorPath) 'Data'
$dotnet = Join-Path $editorData 'NetCoreRuntime/dotnet.exe'
$compiler = Join-Path $editorData 'DotNetSdkRoslyn/csc.dll'
$workPath = Join-Path $repoPath 'work'
New-Item -ItemType Directory -Path $workPath -Force | Out-Null
$output = Join-Path $workPath 'ThePit.Runtime.dll'
$response = @('-target:library', '-langversion:9', '-nostdlib+', '-optimize+', ('-out:"{0}"' -f $output))
$response += @(Get-ChildItem -LiteralPath $managed -Filter '*.dll' -File | ForEach-Object { '-r:"{0}"' -f $_.FullName })
$response += @(Get-ChildItem -LiteralPath (Join-Path $repoPath 'Source/Runtime') -Filter '*.cs' -File |
    Sort-Object Name | ForEach-Object { '"{0}"' -f $_.FullName })
$responsePath = Join-Path $workPath 'runtime-compile.rsp'
[IO.File]::WriteAllLines($responsePath, $response)
$arguments = ('"{0}" @"{1}"' -f $compiler, $responsePath)
$process = Start-Process -FilePath $dotnet -ArgumentList $arguments -WorkingDirectory $repoPath -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput (Join-Path $workPath 'runtime-compile.log') -RedirectStandardError (Join-Path $workPath 'runtime-compile-error.log')
Get-Content -LiteralPath (Join-Path $workPath 'runtime-compile.log')
Get-Content -LiteralPath (Join-Path $workPath 'runtime-compile-error.log')
if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $output)) { throw 'Runtime module compilation failed.' }
Write-Output "Built $output"
