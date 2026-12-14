param([ValidateSet('StandaloneWindows64','StandaloneLinux64')][string]$Target='StandaloneWindows64')
$ErrorActionPreference='Stop'
if (-not $env:UNITY_EDITOR) { throw 'Set UNITY_EDITOR to the licensed Unity executable' }
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$results=Join-Path $root 'TestResults/Unity'
New-Item -ItemType Directory -Force $results | Out-Null
$cli=if($Target -eq 'StandaloneWindows64'){'Win64'}else{'Linux64'}
$file=if($Target -eq 'StandaloneWindows64'){'MaskyrServer.exe'}else{'MaskyrServer.x86_64'}
$arguments=@('-batchmode','-quit','-nographics','-buildTarget',$cli,'-standaloneBuildSubtarget','Server','-projectPath',('"' + (Join-Path $root 'src/unity') + '"'),'-executeMethod','Maskyr.Editor.DedicatedBuild.BuildServer','-logFile',('"' + (Join-Path $results 'DedicatedBuild.log') + '"'))
$process=Start-Process -FilePath $env:UNITY_EDITOR -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0) { exit $process.ExitCode }
$build=Join-Path $root "src/unity/Builds/DedicatedServer/$Target/$file"
if (-not (Test-Path $build -PathType Leaf)) { throw 'Unity dedicated output missing' }
Write-Output "Dedicated worker: $build"
