param([ValidateSet('StandaloneWindows64','StandaloneLinux64','StandaloneOSX')][string]$Target='StandaloneWindows64')
$ErrorActionPreference='Stop'
if (-not $env:UNITY_EDITOR) { throw 'Set UNITY_EDITOR to the licensed Unity executable' }
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$results=Join-Path $root 'TestResults/Unity'
New-Item -ItemType Directory -Force $results | Out-Null
$cli=switch($Target) {'StandaloneWindows64' {'Win64'} 'StandaloneLinux64' {'Linux64'} 'StandaloneOSX' {'OSXUniversal'}}
$arguments=@('-batchmode','-quit','-nographics','-buildTarget',$cli,'-standaloneBuildSubtarget','Player','-projectPath',('"' + (Join-Path $root 'src/unity') + '"'),'-executeMethod','Maskyr.Editor.NetworkBuild.BuildClient','-logFile',('"' + (Join-Path $results 'NetworkBuild.log') + '"'))
$process=Start-Process -FilePath $env:UNITY_EDITOR -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0) { exit $process.ExitCode }
$file=switch($Target) {
    'StandaloneWindows64' {'Maskyr.exe'}
    'StandaloneLinux64' {'Maskyr.x86_64'}
    'StandaloneOSX' {'Maskyr.app'}
}
$build=Join-Path $root "src/unity/Builds/NetworkClient/$Target/$file"
if (-not (Test-Path $build)) { throw 'Unity build output missing' }
Write-Output "Preview build: $build"
