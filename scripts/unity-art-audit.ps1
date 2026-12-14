$ErrorActionPreference='Stop'
if (-not $env:UNITY_EDITOR) { throw 'Set UNITY_EDITOR to the licensed Unity executable' }
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$results=Join-Path $root 'TestResults/Unity'
New-Item -ItemType Directory -Force $results | Out-Null
$log=Join-Path $results 'ArtAudit.log'
Remove-Item $log -ErrorAction SilentlyContinue
$argsList=@('-batchmode','-quit','-nographics','-projectPath',('"' + (Join-Path $root 'src/unity') + '"'),'-executeMethod','Maskyr.Editor.NetworkArtAudit.Run','-logFile',('"' + $log + '"'))
$process=Start-Process -FilePath $env:UNITY_EDITOR -ArgumentList $argsList -Wait -PassThru
if ($process.ExitCode -ne 0) { exit $process.ExitCode }
if (-not (Select-String -Path $log -SimpleMatch 'Maskyr art structure audit passed' -Quiet)) { throw 'Art audit result missing' }
