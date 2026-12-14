$ErrorActionPreference = 'Stop'
if (-not $env:UNITY_EDITOR) { throw 'Set UNITY_EDITOR to the licensed Unity executable' }
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$results = Join-Path $root 'TestResults/Unity'
New-Item -ItemType Directory -Force $results | Out-Null
foreach ($mode in @('EditMode','PlayMode')) {
    Remove-Item (Join-Path $results "$mode.xml") -ErrorAction SilentlyContinue
    $arguments = @('-batchmode','-nographics','-projectPath',('"' + (Join-Path $root 'src/unity') + '"'),'-runTests','-testPlatform',$mode,'-testResults',('"' + (Join-Path $results "$mode.xml") + '"'),'-logFile',('"' + (Join-Path $results "$mode.log") + '"'))
    $process = Start-Process -FilePath $env:UNITY_EDITOR -ArgumentList $arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) { exit $process.ExitCode }
}
foreach ($mode in @('EditMode','PlayMode')) {
    [xml]$result = Get-Content (Join-Path $results "$mode.xml")
    $run = $result.'test-run'
    $minimum = if ($mode -eq 'EditMode') { 35 } else { 11 }
    if ([int]$run.passed -lt $minimum -or [int]$run.failed -ne 0 -or [int]$run.skipped -ne 0) { throw "Incomplete or failed $mode tests" }
}
