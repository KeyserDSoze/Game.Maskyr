param(
    [ValidateSet('build','editor','server','library','generate-review','test-native','test-visual','play-review','worker-build','probe-library','benchmark-library','play-local','generate-materials','generate-audio','play-menu','benchmark-presentation','validate-skeletal','test-navmesh')]
    [string]$Action='editor',
    [string]$EngineRoot=$env:UNREAL_ENGINE_ROOT,
    [ValidateSet('deathmatch','wanted','assassinate','manhunt')][string]$Mode='deathmatch',
    [switch]$Sound,
    [switch]$Ranked,
    [switch]$Resume,
    [string]$AssetManifest,
    [string]$NavMap
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project=Join-Path $root 'src/unreal/Maskyr.uproject'
if($Action -eq 'worker-build'){
    & dotnet publish (Join-Path $root 'src/tools/UnrealWorker/UnrealWorker.csproj') -c Release -r win-x64 --self-contained false
    if($LASTEXITCODE -ne 0){throw 'Managed worker build failed'}
    exit 0
}
if($Action -in @('probe-library','benchmark-library')){
    if(!$env:MASKYR_UNREAL_LIBRARY -or !(Test-Path $env:MASKYR_UNREAL_LIBRARY)){throw 'Set MASKYR_UNREAL_LIBRARY to the staged Win64 engine DLL'}
    $env:MASKYR_UNREAL_PROJECT=$project
    $worker=Join-Path $root 'src/tools/UnrealWorker/bin/Release/net10.0/win-x64/publish/Game.Maskyr.UnrealWorker.exe'
    if(!(Test-Path $worker)){throw 'Run worker-build first'}
    if($Action -eq 'probe-library'){
        & $worker --probe
        if($LASTEXITCODE -ne 0){throw 'Embedded DLL probe failed'}
    }else{
        $report=Join-Path $root 'TestResults/Unreal/benchmark'
        New-Item $report -ItemType Directory -Force | Out-Null
        foreach($count in @(100,200,300)){
            & $worker --benchmark $count | Tee-Object -FilePath (Join-Path $report "crowd-$count.json")
            if($LASTEXITCODE -ne 0){throw "Embedded benchmark failed: $count"}
        }
    }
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
    Invoke-Checked $cmd (@($project,'-unattended','-nop4','-nosound',"-ReportExportPath=$report","-ExecCmds=Automation RunTests $filter",'-TestExit=Automation Test Queue Empty')+$extra)
    $gate=Join-Path $root 'scripts/check-unreal-report.py'
    & python $gate (Join-Path $report 'index.json') $name
    if($LASTEXITCODE -ne 0){throw 'Unreal report gate failed'}
}
switch($Action){
    'build' {Build-Target 'MaskyrEditor'; Build-Target 'Maskyr'; Build-Target 'MaskyrServer'; Build-Target 'MaskyrLibrary'}
    'play-menu' {
        Build-Target 'MaskyrEditor'
        $arguments=@('--editor',$editor)
        if($Ranked){$arguments+='--ranked'}
        if($Resume){$arguments+='--resume'}
        & python (Join-Path $root 'scripts/unreal-menu.py') @arguments
        if($LASTEXITCODE -ne 0){throw 'Local Unreal menu failed'}
    }
    'play-local' {
        Build-Target 'MaskyrEditor'
        $arguments=@('--editor',$editor,'--mode',$Mode)
        if($Sound){$arguments+='--sound'}
        & python (Join-Path $root 'scripts/unreal-local.py') @arguments
        if($LASTEXITCODE -ne 0){throw 'Local Unreal match launcher failed'}
    }
    'server' {Build-Target 'MaskyrServer'}
    'library' {Build-Target 'MaskyrLibrary'}
    'editor' {Build-Target 'MaskyrEditor'; Start-Process $editor -ArgumentList ('"'+$project+'"')}
    'generate-audio' {
        Build-Target 'MaskyrEditor'
        $script=Join-Path $root 'src/unreal/Editor/generate_audio.py'
        Invoke-Checked $cmd @($project,'-unattended','-nop4','-run=pythonscript',"-script=$script")
        if(!(Test-Path (Join-Path $root 'src/unreal/Content/Generated/Audio/Step0.uasset'))){throw 'Audio not generated'}
    }
    'generate-materials' {
        Build-Target 'MaskyrEditor'
        $script=Join-Path $root 'src/unreal/Editor/generate_materials.py'
        Invoke-Checked $cmd @($project,'-unattended','-nop4','-run=pythonscript',"-script=$script")
        if(!(Test-Path (Join-Path $root 'src/unreal/Content/Generated/Materials/M_MaskyrStudy.uasset'))){throw 'Material not generated'}
    }
    'generate-review' {
        Build-Target 'MaskyrEditor'
        $script=Join-Path $root 'src/unreal/Editor/generate_review.py'
        Invoke-Checked $cmd @($project,'-unattended','-nop4','-run=pythonscript',"-script=$script")
        if(!(Test-Path (Join-Path $root 'src/unreal/Content/Generated/MaskyrReviewV2.umap')) -or !(Test-Path (Join-Path $root 'src/unreal/Content/Generated/MaskyrCrowdReviewV2.umap'))){throw 'Review maps not generated'}
    }
    'play-review' {Start-Process $editor -ArgumentList ('"'+$project+'" /Game/Generated/MaskyrReviewV2')}
    'validate-skeletal' {
        if(!$AssetManifest -or !(Test-Path $AssetManifest)){throw 'Supply a local skeletal asset manifest'}
        $manifest=(Resolve-Path $AssetManifest).Path
        & python (Join-Path $root 'scripts/unreal-skeletal.py') $manifest
        if($LASTEXITCODE -ne 0){throw 'Invalid skeletal manifest'}
        $report=Join-Path $root 'TestResults/Unreal/art'
        New-Item -ItemType Directory -Force $report | Out-Null
        $result=Join-Path $report 'skeletal.json'
        Remove-Item $result -ErrorAction SilentlyContinue
        $env:MASKYR_SKELETAL_MANIFEST=$manifest
        $env:MASKYR_SKELETAL_REPORT=$result
        try {
            Invoke-Checked $cmd @($project,'-unattended','-nop4','-run=pythonscript',("-script="+(Join-Path $root 'src/unreal/Editor/validate_skeletal_assets.py')))
            if(!(Test-Path $result)){throw 'Editor asset validation report missing'}
            $evidence=Get-Content $result -Raw | ConvertFrom-Json
            if($evidence.manifestSha256 -ine (Get-FileHash $manifest -Algorithm SHA256).Hash -or $evidence.characters -ne 4 -or $evidence.animations -ne 7 -or !$evidence.sharedSkeleton){
                throw 'Skeletal evidence incomplete'
            }
        } finally {Remove-Item Env:MASKYR_SKELETAL_MANIFEST,Env:MASKYR_SKELETAL_REPORT -ErrorAction SilentlyContinue}
    }
    'test-navmesh' {
        if($NavMap -notmatch '^/Game/Maskyr/[A-Za-z0-9_/]+
        $report=Join-Path $root 'TestResults/Unreal/presentation'
        New-Item -ItemType Directory -Force $report | Out-Null
        $result=Join-Path $report 'cpu.json'
        Remove-Item $result -ErrorAction SilentlyContinue
        $env:MASKYR_UNREAL_PRESENTATION_REPORT=$result
        try {
            Invoke-Checked $cmd @($project,'/Engine/Maps/Entry','-game','-unattended','-nop4','-nosound','-nullrhi',
                '-ExecCmds=Automation RunTests Maskyr.Native.PresentationBenchmark','-TestExit=Automation Test Queue Empty')
            & python (Join-Path $root 'scripts/check-unreal-benchmark.py') $result
            if($LASTEXITCODE -ne 0){throw 'Presentation benchmark report gate failed'}
        } finally {Remove-Item Env:MASKYR_UNREAL_PRESENTATION_REPORT -ErrorAction SilentlyContinue}
    }
    'test-native' {
        $fixtureDir=Join-Path $root 'TestResults/Unreal/fixtures'
        New-Item -ItemType Directory -Force $fixtureDir | Out-Null
        $fixture=Join-Path $fixtureDir 'gateway-v1.json'
        & dotnet run --project (Join-Path $root 'src/tools/MatchHarness') -c Release --no-launch-profile -- --unreal-wire-fixtures $fixture
        if($LASTEXITCODE -ne 0 -or !(Test-Path $fixture)){throw 'C# fixture generation failed'}
        $env:MASKYR_UNREAL_WIRE_FIXTURES=$fixture
        $report=Join-Path $root 'TestResults/Unreal/presentation'
        New-Item -ItemType Directory -Force $report | Out-Null
        $result=Join-Path $report 'cpu.json'
        Remove-Item $result -ErrorAction SilentlyContinue
        $env:MASKYR_UNREAL_PRESENTATION_REPORT=$result
        try {
            Run-Tests 'native' 'Maskyr.Native' @('/Engine/Maps/Entry','-game','-nullrhi')
            & python (Join-Path $root 'scripts/check-unreal-benchmark.py') $result
            if($LASTEXITCODE -ne 0){throw 'Presentation benchmark report gate failed'}
        } finally {
            Remove-Item Env:MASKYR_UNREAL_WIRE_FIXTURES -ErrorAction SilentlyContinue
            Remove-Item Env:MASKYR_UNREAL_PRESENTATION_REPORT -ErrorAction SilentlyContinue
        }
    }
    'test-visual' {
        if(!(Test-Path (Join-Path $root 'src/unreal/Content/Generated/MaskyrReviewV2.umap'))){throw 'Generate review map first'}
        Run-Tests 'visual' 'MaskyrReview_' @('-RenderOffscreen','-ResX=1280','-ResY=720','-windowed')
    }
}
){throw 'Supply an authored /Game/Maskyr/... map with built Recast NavMesh'}
        Run-Tests 'navigation' 'Maskyr.Navigation.AuthoredMap' @($NavMap,'-game','-nullrhi')
    }
    'benchmark-presentation' {
        $report=Join-Path $root 'TestResults/Unreal/presentation'
        New-Item -ItemType Directory -Force $report | Out-Null
        $result=Join-Path $report 'cpu.json'
        Remove-Item $result -ErrorAction SilentlyContinue
        $env:MASKYR_UNREAL_PRESENTATION_REPORT=$result
        try {
            Invoke-Checked $cmd @($project,'/Engine/Maps/Entry','-game','-unattended','-nop4','-nosound','-nullrhi',
                '-ExecCmds=Automation RunTests Maskyr.Native.PresentationBenchmark','-TestExit=Automation Test Queue Empty')
            & python (Join-Path $root 'scripts/check-unreal-benchmark.py') $result
            if($LASTEXITCODE -ne 0){throw 'Presentation benchmark report gate failed'}
        } finally {Remove-Item Env:MASKYR_UNREAL_PRESENTATION_REPORT -ErrorAction SilentlyContinue}
    }
    'test-native' {
        $fixtureDir=Join-Path $root 'TestResults/Unreal/fixtures'
        New-Item -ItemType Directory -Force $fixtureDir | Out-Null
        $fixture=Join-Path $fixtureDir 'gateway-v1.json'
        & dotnet run --project (Join-Path $root 'src/tools/MatchHarness') -c Release --no-launch-profile -- --unreal-wire-fixtures $fixture
        if($LASTEXITCODE -ne 0 -or !(Test-Path $fixture)){throw 'C# fixture generation failed'}
        $env:MASKYR_UNREAL_WIRE_FIXTURES=$fixture
        $report=Join-Path $root 'TestResults/Unreal/presentation'
        New-Item -ItemType Directory -Force $report | Out-Null
        $result=Join-Path $report 'cpu.json'
        Remove-Item $result -ErrorAction SilentlyContinue
        $env:MASKYR_UNREAL_PRESENTATION_REPORT=$result
        try {
            Run-Tests 'native' 'Maskyr.Native' @('/Engine/Maps/Entry','-game','-nullrhi')
            & python (Join-Path $root 'scripts/check-unreal-benchmark.py') $result
            if($LASTEXITCODE -ne 0){throw 'Presentation benchmark report gate failed'}
        } finally {
            Remove-Item Env:MASKYR_UNREAL_WIRE_FIXTURES -ErrorAction SilentlyContinue
            Remove-Item Env:MASKYR_UNREAL_PRESENTATION_REPORT -ErrorAction SilentlyContinue
        }
    }
    'test-visual' {
        if(!(Test-Path (Join-Path $root 'src/unreal/Content/Generated/MaskyrReviewV2.umap'))){throw 'Generate review map first'}
        Run-Tests 'visual' 'MaskyrReview_' @('-RenderOffscreen','-ResX=1280','-ResY=720','-windowed')
    }
}
