param(
    [ValidateSet('build','editor','server','library','generate-review','test-native','test-visual','play-review','worker-build')]
    [string]$Action='editor',
    [string]$EngineRoot=$env:UNREAL_ENGINE_ROOT
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project=Join-Path $root 'src/unreal/Maskyr.uproject'
if($Action -eq 'worker-build'){
    & dotnet publish (Join-Path $root 'src/tools/UnrealWorker/UnrealWorker.csproj') -c Release -r win-x64 --self-contained false
    if($LASTEXITCODE -ne 0){throw 'Managed worker build failed'}
    exit 0
}
if(!$EngineRoot){throw 'Set UNREAL_ENGINE_ROOT to a UE 5.9 installation (source build for library/server).'}
$EngineRoot=(Resolve-Path $EngineRoot).Path
$build=Join-Path $EngineRoot 'Engine/Build/BatchFiles/Build.bat'
$editor=Join-Path $EngineRoot 'Engine/Binaries/Win64/UnrealEditor.exe'
$cmd=Join-Path $EngineRoot 'Engine/Binaries/Win64/UnrealEditor-Cmd.exe'
$version=Get-Content (Join-Path $EngineRoot 'Engine/Build/Build.version') -Raw | ConvertFrom-Json
if($version.MajorVersion -ne 5 -or $version.MinorVersion -ne 9){throw 'Unreal Engine 5.9 required'}
function Invoke-Checked([string]$exe,[string[]]$arguments){
    if(!(Test-Path $exe)){throw "Missing executable: $exe"}
    & $exe @arguments
    if($LASTEXITCODE -ne 0){throw "Unreal command failed: $LASTEXITCODE"}
}
function Build-Target([string]$target){
    Invoke-Checked $build @($target,'Win64','Development',"-Project=$project",'-WaitMutex','-NoHotReloadFromIDE')
}
function Run-Tests([string]$name,[string]$filter,[string[]]$extra){
    $report=Join-Path $root "TestResults/Unreal/$name"
    if(Test-Path $report){Remove-Item $report -Recurse -Force}
    New-Item $report -ItemType Directory -Force | Out-Null
    Invoke-Checked $cmd (@($project,'-unattended','-nop4','-nosound',"-ReportExportPath=$report","-ExecCmds=Automation RunTests $filter;Quit",'-TestExit=Automation Test Queue Empty')+$extra)
    $gate=Join-Path $root 'scripts/check-unreal-report.py'
    & python $gate (Join-Path $report 'index.json') $name
    if($LASTEXITCODE -ne 0){throw 'Unreal report gate failed'}
}
switch($Action){
    'build' {Build-Target 'MaskyrEditor'; Build-Target 'Maskyr'; Build-Target 'MaskyrServer'; Build-Target 'MaskyrLibrary'}
    'server' {Build-Target 'MaskyrServer'}
    'library' {Build-Target 'MaskyrLibrary'}
    'editor' {Build-Target 'MaskyrEditor'; Start-Process $editor -ArgumentList ('"'+$project+'"')}
    'generate-review' {
        Build-Target 'MaskyrEditor'
        $script=Join-Path $root 'src/unreal/Editor/generate_review.py'
        Invoke-Checked $cmd @($project,'-unattended','-nop4','-run=pythonscript',"-script=$script")
        if(!(Test-Path (Join-Path $root 'src/unreal/Content/Generated/MaskyrReviewV1.umap'))){throw 'Review map not generated'}
    }
    'play-review' {Start-Process $editor -ArgumentList ('"'+$project+'" /Game/Generated/MaskyrReviewV1')}
    'test-native' {Run-Tests 'native' 'Maskyr.Native' @('/Engine/Maps/Entry','-game','-nullrhi')}
    'test-visual' {
        if(!(Test-Path (Join-Path $root 'src/unreal/Content/Generated/MaskyrReviewV1.umap'))){throw 'Generate review map first'}
        Run-Tests 'visual' 'MaskyrReview_' @('-RenderOffscreen','-ResX=1280','-ResY=720','-windowed')
    }
}
