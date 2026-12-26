param(
    [ValidateSet('build','editor','server','library','generate-review','test-native','test-visual','play-review','worker-build','probe-library','benchmark-library','play-local','generate-materials','generate-audio','play-menu','benchmark-presentation','validate-skeletal','test-navmesh','generate-navigation','generate-vertical','dress-vertical','probe-spatial','probe-spatial-match','play-vertical','play-training','import-character-pack','repair-character-materials','import-renaissance-kit','import-renaissance-characters','preview-character-pack')]
    [string]$Action='editor',
    [string]$EngineRoot=$env:UNREAL_ENGINE_ROOT,
    [ValidateSet('deathmatch','wanted','assassinate','manhunt')][string]$Mode='deathmatch',
    [switch]$Sound,
    [switch]$Ranked,
    [switch]$Resume,
    [string]$AssetManifest,
    [string]$RenaissanceKit=$env:MASKYR_RENAISSANCE_KIT,
    [string]$NavMap,
    [string]$Blender=$env:MASKYR_BLENDER,
    [switch]$Skinned,
    [switch]$SocialCatalog,
    [string[]]$Characters,
    [ValidateSet('noble','alchemist','mercenary','phantom','merchant','scholar','artisan','pilgrim')][string]$TrainingCharacter='noble',
    [ValidateSet(4,6,8)][int]$TrainingPalette=6
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project=Join-Path $root 'src/unreal/Maskyr.uproject'
if($Action -eq 'worker-build'){
    & dotnet publish (Join-Path $root 'src/tools/UnrealWorker/UnrealWorker.csproj') -c Release -r win-x64 --self-contained false
    if($LASTEXITCODE -ne 0){throw 'Managed worker build failed'}
    exit 0
}
if($Action -in @('probe-library','benchmark-library','probe-spatial','probe-spatial-match')){
    if(!$env:MASKYR_UNREAL_LIBRARY -or !(Test-Path $env:MASKYR_UNREAL_LIBRARY)){throw 'Set MASKYR_UNREAL_LIBRARY to the staged Win64 engine DLL'}
    $env:MASKYR_UNREAL_PROJECT=$project
    $worker=Join-Path $root 'src/tools/UnrealWorker/bin/Release/net10.0/win-x64/publish/Game.Maskyr.UnrealWorker.exe'
    if(!(Test-Path $worker)){throw 'Run worker-build first'}
    if($Action -in @('probe-spatial','probe-spatial-match')){
        $flag=if($Action -eq 'probe-spatial'){'--spatial-probe'}else{'--spatial-match-probe'}
        & $worker $flag
        if($LASTEXITCODE -ne 0){throw 'Embedded spatial probe failed'}
    }elseif($Action -eq 'probe-library'){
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
if($Action -eq 'preview-character-pack'){
    if(!$Blender -or !(Test-Path $Blender)){throw 'Set MASKYR_BLENDER to Blender executable'}
    $directory=Join-Path $root ('TestResults/Unreal/character-preview/'+[Guid]::NewGuid().ToString('N'))
    & $Blender --background --factory-startup --python-exit-code 1 --python (Join-Path $root 'art/characters/render_preview.py') -- $directory
    if($LASTEXITCODE -ne 0 -or @(Get-ChildItem $directory -Filter '*.png' -ErrorAction SilentlyContinue).Count -ne 16){throw 'Character preview generation failed'}
    Write-Output "Character previews: $directory"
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
    'build' {Build-Target 'MaskyrEditor'; Build-Target 'Maskyr'}
    'play-menu' {
        Build-Target 'MaskyrEditor'
        $arguments=@('--editor',$editor)
        if($Ranked){$arguments+='--ranked'}
        if($Resume){$arguments+='--resume'}
        & python (Join-Path $root 'scripts/unreal-menu.py') @arguments
        if($LASTEXITCODE -ne 0){throw 'Local Unreal menu failed'}
    }
    'import-character-pack' {
        if(!$Blender -or !(Test-Path $Blender)){throw 'Set MASKYR_BLENDER to Blender executable'}
        if($SocialCatalog -and !(Test-Path (Join-Path $root 'src/unreal/Content/Generated/Materials/M_Art2_Textile.uasset'))){throw 'Run generate-materials before importing the social pack'}
        $directory=Join-Path $root ('TestResults/Unreal/character-pack/'+[Guid]::NewGuid().ToString('N'))
        New-Item $directory -ItemType Directory -Force | Out-Null
        $fbx=Join-Path $directory 'fbx'
        $report=Join-Path $directory 'import.json'
        $manifest=Join-Path $directory 'manifest.json'
        $exportArgs=@('--background','--factory-startup','--python-exit-code','1','--python',(Join-Path $root 'art/characters/export_fbx.py'),'--',$fbx)
        if($SocialCatalog){$exportArgs+='--social-catalog'}
        Invoke-Checked $Blender $exportArgs
        $env:MASKYR_CHARACTER_CATALOG=if($SocialCatalog){'social-v2'}else{'alpha-v1'}
        $env:MASKYR_CHARACTER_FBX=$fbx
        $env:MASKYR_CHARACTER_REPORT=$report
        try {
            Invoke-Checked $cmd @($project,'-unattended','-nop4','-run=pythonscript',('-script='+(Join-Path $root 'src/unreal/Editor/import_character_pack.py')))
            if(!(Test-Path $report)){throw 'Character import evidence missing'}
            $evidence=Get-Content $report -Raw | ConvertFrom-Json
            if($evidence.artRevision -ne 2 -or !$evidence.sourceSha256){throw 'Missing source revision evidence'}
            if(@($evidence.manifest.characters.PSObject.Properties).Count -ne $(if($SocialCatalog){8}else{4})){throw 'Incomplete character pack'}
            $evidence.manifest | ConvertTo-Json -Depth 10 | Set-Content -Encoding utf8 $manifest
            & python (Join-Path $root 'scripts/unreal-skeletal.py') $manifest
            if($LASTEXITCODE -ne 0){throw 'Imported character manifest invalid'}
            Write-Output "Character manifest: $manifest"
        } finally {Remove-Item Env:MASKYR_CHARACTER_FBX,Env:MASKYR_CHARACTER_REPORT,Env:MASKYR_CHARACTER_CATALOG -ErrorAction SilentlyContinue}
    }
    'play-vertical' {
        Build-Target 'MaskyrEditor'
        $arguments=@('--editor',$editor,'--mode',$Mode,'--vertical')
        if($Skinned){$arguments+='--skinned'}
        if($Sound){$arguments+='--sound'}
        if($SocialCatalog){$arguments+='--social-catalog'}
        if($Characters){$arguments+=@('--characters')+$Characters}
        & python (Join-Path $root 'scripts/unreal-local.py') @arguments
        if($LASTEXITCODE -ne 0){throw 'Local vertical client launch failed'}
    }
    'play-training' {
        Build-Target 'MaskyrEditor'
        $arguments=@('--editor',$editor,'--character',$TrainingCharacter,'--palette',"$TrainingPalette")
        if($Skinned){$arguments+='--skinned'}
        if($Sound){$arguments+='--sound'}
        & python (Join-Path $root 'scripts/solo-training.py') @arguments
        if($LASTEXITCODE -ne 0){throw 'Solo training failed'}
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
        Invoke-Checked $cmd @($project,'-unattended','-nop4','-AllowCommandletRendering','-run=pythonscript',"-script=$script")
        if(!(Test-Path (Join-Path $root 'src/unreal/Content/Generated/Materials/M_MaskyrStudy.uasset'))){throw 'Material not generated'}
        # A sky that did not compile would be drawn with the engine's grid over the whole city.
        $log=Join-Path $root 'src/unreal/Saved/Logs/Maskyr.log'
        if((Test-Path $log) -and (Select-String -Path $log -Pattern 'MASKYR_SKY_FAILED|M_MaskyrSky.*Failed to compile|Failed to compile.*M_MaskyrSky' -Quiet)){
            Remove-Item (Join-Path $root 'src/unreal/Content/Generated/Materials/M_MaskyrSky.uasset') -ErrorAction SilentlyContinue
            Write-Warning "The sky material was not built, so the game keeps the plain sky. See $log"
        }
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
            if($evidence.manifestSha256 -ine (Get-FileHash $manifest -Algorithm SHA256).Hash -or $evidence.characters -ne $(if($SocialCatalog){8}else{4}) -or $evidence.animations -ne $(if($SocialCatalog){13}else{11}) -or !$evidence.sharedSkeleton){
                throw 'Skeletal evidence incomplete'
            }
        } finally {Remove-Item Env:MASKYR_SKELETAL_MANIFEST,Env:MASKYR_SKELETAL_REPORT -ErrorAction SilentlyContinue}
    }
    'generate-vertical' {
        Build-Target 'MaskyrEditor'
        $directory=Join-Path $root 'TestResults/Unreal/vertical'
        New-Item -ItemType Directory -Force $directory | Out-Null
        $layout=Join-Path $directory 'district.json'
        $result=Join-Path $directory 'geometry.json'
        Remove-Item $layout,$result -ErrorAction SilentlyContinue
        & dotnet run --project (Join-Path $root 'src/tools/MatchHarness') -c Release --no-launch-profile -- --vertical-layout-piazza $layout
        if($LASTEXITCODE -ne 0 -or !(Test-Path $layout)){throw 'Vertical layout export failed'}
        $env:MASKYR_VERTICAL_LAYOUT=$layout
        $env:MASKYR_VERTICAL_REPORT=$result
        try {
            $script=Join-Path $root 'src/unreal/Editor/generate_vertical_review.py'
            Invoke-Checked $cmd @($project,'-unattended','-nop4','-run=pythonscript',"-script=$script")
            if(!(Test-Path $result) -or !(Test-Path (Join-Path $root 'src/unreal/Content/Maskyr/Maps/HollowDistrictStudy.umap'))){throw 'Vertical map evidence missing'}
            $evidence=Get-Content $result -Raw | ConvertFrom-Json
            $district=Get-Content $layout -Raw | ConvertFrom-Json
            if($evidence.layoutSha256 -ine (Get-FileHash $layout -Algorithm SHA256).Hash -or $evidence.boxes -ne @($district.boxes).Count -or $evidence.links -ne @($district.links).Count){throw 'Vertical geometry evidence invalid'}
        } finally {Remove-Item Env:MASKYR_VERTICAL_LAYOUT,Env:MASKYR_VERTICAL_REPORT -ErrorAction SilentlyContinue}
    }
    'repair-character-materials' {
        Build-Target 'MaskyrEditor'
        $log=Join-Path $root 'TestResults/Unreal/character-materials.log'
        New-Item (Split-Path $log) -ItemType Directory -Force | Out-Null
        Invoke-Checked $cmd @($project,'-unattended','-nop4','-AllowCommandletRendering','-run=pythonscript',('-script='+(Join-Path $root 'src/unreal/Editor/repair_character_materials.py')),"-abslog=$log")
        if(!(Select-String -Path $log -SimpleMatch 'MASKYR_CHARACTER_MATERIALS_BOUND slots=' -Quiet)){throw 'Character material evidence missing'}
    }
    'import-renaissance-characters' {
        if(!$Blender -or !(Test-Path $Blender)){throw 'Set MASKYR_BLENDER to Blender executable'}
        $source=Join-Path $root 'art/local/characters'
        $textures=Join-Path $source 'textures'
        if(!(Test-Path (Join-Path $textures 'manifest.json'))){
            & python (Join-Path $root 'scripts/prepare-renaissance-characters.py') --source $source --output $textures
            if($LASTEXITCODE -ne 0){throw 'Character texture preparation failed; run scripts/fetch-maskyr-character-assets.ps1'}
        }
        Build-Target 'MaskyrEditor'
        $directory=Join-Path $root ('TestResults/Unreal/renaissance-characters/'+[Guid]::NewGuid().ToString('N'))
        New-Item $directory -ItemType Directory -Force | Out-Null
        $fbx=Join-Path $directory 'fbx'
        $result=Join-Path $directory 'import.json'
        Invoke-Checked $Blender @('--background','--factory-startup','--python-exit-code','1','--python',(Join-Path $root 'art/characters/renaissance/build_pack.py'),'--',$fbx)
        $env:MASKYR_RENAISSANCE_CHARACTER_FBX=$fbx
        $env:MASKYR_RENAISSANCE_CHARACTER_TEXTURES=$textures
        $env:MASKYR_RENAISSANCE_CHARACTER_REPORT=$result
        try {
            Invoke-Checked $cmd @($project,'-unattended','-nop4','-AllowCommandletRendering','-run=pythonscript',('-script='+(Join-Path $root 'src/unreal/Editor/import_renaissance_characters.py')))
            if(!(Test-Path $result)){throw 'Renaissance character evidence missing'}
            $e=Get-Content $result -Raw | ConvertFrom-Json
            if($e.version -ne 1 -or $e.license -ne 'CC0-1.0' -or @($e.characters.PSObject.Properties).Count -ne 13 -or @($e.animations.PSObject.Properties).Count -ne 32){throw 'Invalid Renaissance character evidence'}
            Copy-Item $result (Join-Path $root 'TestResults/Unreal/renaissance-characters/latest.json') -Force
        } finally {Remove-Item Env:MASKYR_RENAISSANCE_CHARACTER_FBX,Env:MASKYR_RENAISSANCE_CHARACTER_TEXTURES,Env:MASKYR_RENAISSANCE_CHARACTER_REPORT -ErrorAction SilentlyContinue}
    }
    'import-renaissance-kit' {
        if(!$RenaissanceKit -or !(Test-Path -LiteralPath $RenaissanceKit -PathType Container)){throw 'Set MASKYR_RENAISSANCE_KIT to the Quaternius Standard FBX directory'}
        Build-Target 'MaskyrEditor'
        $directory=Join-Path $root 'TestResults/Unreal/renaissance'
        New-Item -ItemType Directory -Force $directory | Out-Null
        $result=Join-Path $directory 'import.json'
        Remove-Item $result -ErrorAction SilentlyContinue
        $env:MASKYR_RENAISSANCE_FBX=[IO.Path]::GetFullPath($RenaissanceKit)
        $env:MASKYR_RENAISSANCE_REPORT=$result
        try {
            Invoke-Checked $cmd @($project,'-unattended','-nop4','-AllowCommandletRendering','-run=pythonscript',('-script='+(Join-Path $root 'src/unreal/Editor/import_renaissance_kit.py')))
            if(!(Test-Path $result)){throw 'Renaissance import evidence missing'}
            $e=Get-Content $result -Raw | ConvertFrom-Json
            if($e.version -ne 3 -or $e.artRevision -ne 8 -or $e.license -ne 'CC0-1.0' -or @($e.materials).Count -ne 10 -or
                @($e.assets.PSObject.Properties).Count -ne 30 -or !$e.packId){throw 'Invalid Renaissance import evidence'}
        } finally {Remove-Item Env:MASKYR_RENAISSANCE_FBX,Env:MASKYR_RENAISSANCE_REPORT -ErrorAction SilentlyContinue}
    }
    'dress-vertical' {
        $exported=Join-Path $root 'TestResults/Unreal/vertical/district.json'
        if((Test-Path $exported) -and (Get-Content $exported -Raw | ConvertFrom-Json).map -eq 'piazza-del-pavone-v1'){
            Build-Target 'MaskyrEditor'
            $geometry=Join-Path $root 'TestResults/Unreal/vertical/geometry.json'
            $result=Join-Path $root 'TestResults/Unreal/vertical/dressing.json'
            if(!(Test-Path $geometry)){throw 'Generate and verify vertical geometry first'}
            Remove-Item $result -ErrorAction SilentlyContinue
            $env:MASKYR_VERTICAL_LAYOUT=$exported
            $env:MASKYR_VERTICAL_REPORT=$geometry
            $env:MASKYR_DRESS_REPORT=$result
            try {
                if($env:MASKYR_PIAZZA_SURFACES -ne 'baseline'){
                    & python (Join-Path $root 'scripts/pavone-surfaces.py')
                    if($LASTEXITCODE -ne 0){Write-Warning 'Photographic surfaces not downloaded; the piazza keeps the plain ones. Rebuild graphics once the connection works.'}
                }
                Remove-Item Env:MASKYR_PIAZZA_MODEL_DIR -ErrorAction SilentlyContinue
                if($env:MASKYR_PIAZZA_MODELS -ne 'baseline'){
                    if(!$Blender -or !(Test-Path -LiteralPath $Blender -PathType Leaf)){
                        Write-Warning 'Set MASKYR_BLENDER to add the 3D models; the piazza keeps the plain shapes.'
                    } else {
                        & python (Join-Path $root 'scripts/pavone-models.py')
                        if($LASTEXITCODE -ne 0){
                            Write-Warning '3D models not downloaded; the piazza keeps the plain shapes. Rebuild graphics once the connection works.'
                        } else {
                            $prepared=Join-Path $root 'TestResults/Unreal/vertical/models'
                            Invoke-Checked $Blender @('--background','--factory-startup','--python-exit-code','1','--python',(Join-Path $root 'scripts/prepare-pavone-models.py'),'--',(Join-Path $root 'art/local/models'),$prepared)
                            $env:MASKYR_PIAZZA_MODEL_DIR=$prepared
                        }
                    }
                }
                Invoke-Checked $cmd @($project,'-unattended','-nop4','-AllowCommandletRendering','-run=pythonscript',('-script='+(Join-Path $root 'src/unreal/Editor/dress_piazza.py')))
                $log=Join-Path $root 'src/unreal/Saved/Logs/Maskyr.log'
                if((Test-Path $log) -and (Select-String -Path $log -Pattern 'M_(Photo|Prop).*Failed to compile|Failed to compile.*M_(Photo|Prop)' -Quiet)){
                    throw "A new piazza material did not compile, see $log. To play meanwhile set `$env:MASKYR_PIAZZA_SURFACES='baseline' and `$env:MASKYR_PIAZZA_MODELS='baseline', then rebuild graphics."
                }
                if((Test-Path $log) -and (Select-String -Path $log -Pattern 'MASKYR_PIAZZA_LODS_MISSING' -Quiet)){
                    Write-Warning "Some 3D models have no lighter versions for far away, so the piazza is heavier to draw. See $log"
                }
                if(!(Test-Path $result)){throw 'Dressing evidence missing'}
                $e=Get-Content $result -Raw | ConvertFrom-Json
                $district=Get-Content $exported -Raw | ConvertFrom-Json
                if($e.version -ne 1 -or $e.map -ne $district.map -or $e.layoutSha256 -ine (Get-FileHash $exported).Hash -or
                   $e.canonicalBoxes -ne @($district.boxes).Count -or $e.canonicalLinks -ne @($district.links).Count -or
                   !$e.collisionFree -or $e.parts -lt 50000 -or $e.parts -gt 160000 -or $e.lights -lt 150){
                    throw 'Invalid Pavone dressing evidence'
                }
                foreach($source in 'pavone-dressing.py','pavone-furniture.py','pavone-homes.py','pavone-shapes.py','pavone-models.py'){
                    if($e.sourceSha256.$source -ine (Get-FileHash (Join-Path $root "scripts/$source")).Hash){
                        throw "Stale Pavone dressing evidence: $source"
                    }
                }
            } finally {Remove-Item Env:MASKYR_VERTICAL_LAYOUT,Env:MASKYR_VERTICAL_REPORT,Env:MASKYR_DRESS_REPORT,Env:MASKYR_PIAZZA_MODEL_DIR -ErrorAction SilentlyContinue}
            break
        }
        if(!$Blender -or !(Test-Path -LiteralPath $Blender -PathType Leaf)){throw 'Set MASKYR_BLENDER to the Blender executable to generate district meshes'}
        $meshDirectory=Join-Path $root 'TestResults/Unreal/district-meshes'
        New-Item $meshDirectory -ItemType Directory -Force | Out-Null
        Invoke-Checked $Blender @('--background','--factory-startup','--python-exit-code','1','--python',(Join-Path $root 'scripts/export-district-meshes.py'),'--',$meshDirectory)
        Build-Target 'MaskyrEditor'
        $directory=Join-Path $root 'TestResults/Unreal/vertical'
        $layout=Join-Path $directory 'district.json'
        $geometry=Join-Path $directory 'geometry.json'
        $result=Join-Path $directory 'dressing.json'
        if(!(Test-Path $layout) -or !(Test-Path $geometry)){throw 'Generate and verify vertical geometry first'}
        Remove-Item $result -ErrorAction SilentlyContinue
        $env:MASKYR_DISTRICT_MESHES=$meshDirectory
        $env:MASKYR_VERTICAL_LAYOUT=$layout
        $env:MASKYR_VERTICAL_REPORT=$geometry
        $env:MASKYR_DRESS_REPORT=$result
        try {
            Invoke-Checked $cmd @($project,'-unattended','-nop4','-AllowCommandletRendering','-run=pythonscript',('-script='+(Join-Path $root 'src/unreal/Editor/dress_vertical.py')))
            if(!(Test-Path $result)){throw 'Dressing evidence missing'}
            $e=Get-Content $result -Raw | ConvertFrom-Json
            $kitActive=[bool]$env:MASKYR_RENAISSANCE_KIT
            $district=Get-Content $layout -Raw | ConvertFrom-Json
            if($e.artRevision -ne 8 -or $e.renaissance.active -ne $kitActive -or
               $e.surfaceSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-surfaces.py')).Hash -or !$e.surfaces.packId){throw 'Invalid surface evidence'}
            if($e.districtMeshAssets -ne 8 -or
               $e.districtMeshSources.'scripts/district-meshes.py' -ine (Get-FileHash (Join-Path $root 'scripts/district-meshes.py')).Hash -or
               $e.districtMeshSources.'scripts/export-district-meshes.py' -ine (Get-FileHash (Join-Path $root 'scripts/export-district-meshes.py')).Hash -or
               $e.facadeRevision -ne 8 -or
               $e.facadeSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-facades.py')).Hash -or
               $e.lightingSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-lighting.py')).Hash -or
               $e.interiorSurfaceSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/interior-surfaces.py')).Hash -or
               $e.plasterSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/facade-surfaces.py')).Hash -or
               $e.waterSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/fountain-water.py')).Hash -or
               $e.batchSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-batches.py')).Hash){
                throw 'Invalid facade or lighting evidence'
            }
            if($e.palaceInstances -lt 100 -or
               $e.palaceSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-palaces.py')).Hash){
                throw 'Invalid palace dressing evidence'
            }
            if($e.palazzoInstances -lt 1000 -or $e.palazzoInstances -gt 4000 -or
               $e.palazzoSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-palazzo.py')).Hash){
                throw 'Invalid palazzo dressing evidence'
            }
            if($e.boundarySourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-boundaries.py')).Hash -or
               $e.boundaryParts -lt 100 -or $e.boundaryParts -gt 3000){throw 'Invalid district boundary evidence'}
            if($e.streetPavingRevision -ne 1 -or $e.streetPavingInstances -lt 100 -or $e.streetPavingInstances -gt 3000 -or
               $e.streetPavingBatches -ne 3 -or
               $e.streetPavingSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-street-paving.py')).Hash){
                throw 'Invalid street paving evidence'
            }
            if($e.floorboardRevision -ne 5 -or $e.floorboardInstances -lt 40 -or $e.floorboardInstances -gt 400 -or
               $e.floorboardBatches -ne 1 -or
               $e.floorboardSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-floorboards.py')).Hash){
                throw 'Invalid interior floorboard evidence'
            }
            # Counts follow the current planners, including optional stair runners.
            & python (Join-Path $root 'scripts/validate-district-interior-evidence.py') $layout $result
            if($LASTEXITCODE -ne 0){throw 'Invalid district interior evidence; see field details above'}
            if($e.classicalBatches -lt 1){throw 'Invalid classical detail batch evidence'}
            if($e.shopInteriorInstances -lt @($district.shopFixtures).Count * 4 -or
               $e.shopInteriorSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-shop-interiors.py')).Hash){
                throw 'Invalid shop interior evidence'
            }
            if($e.storeyFurnitureInstances -lt @($district.storeys).Count * 8 -or
               $e.storeyFurnitureSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-storey-furniture.py')).Hash -or
               $e.stairPathSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-stair-paths.py')).Hash){
                throw 'Invalid storey furniture evidence'
            }
            if($e.planterReliefInstances -ne 96 -or
               $e.sourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/piazza-dressing.py')).Hash){
                throw 'Invalid planter relief evidence'
            }
            if($e.stairRailInstances -ne @($district.storeys).Count * 46 -or
               $e.stairRailSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-stair-rails.py')).Hash){
                throw 'Invalid stair rail evidence'
            }
            if($e.groundInteriorInstances -lt 200 -or $e.groundInteriorInstances -gt 4000 -or
               $e.groundInteriorSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-ground-interiors.py')).Hash){
                throw 'Invalid ground interior evidence'
            }
            if($e.upperInteriorInstances -lt 200 -or $e.upperInteriorInstances -gt 10000 -or
               $e.upperInteriorSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-upper-interiors.py')).Hash){
                throw 'Invalid upper interior dressing evidence'
            }
            if($e.galleryArchInstances -lt 1 -or $e.galleryArchInstances -gt 500 -or
               $e.galleryArchSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-gallery-arches.py')).Hash){
                throw 'Invalid gallery arch evidence'
            }
            if($e.roomOrnamentInstances -lt 100 -or
               $e.roomOrnamentSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-room-ornaments.py')).Hash -or
               $e.stairEnclosureInstances -lt 100 -or
               $e.stairEnclosureSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-stair-enclosures.py')).Hash){
                throw 'Invalid room ornament or stair enclosure evidence'
            }
            if(@($district.windows).Count -lt 6 -or $e.residentialWindows -ne @($district.windows).Count -or
               $e.residentialInstances -lt $e.residentialWindows * 10 -or
               $e.residentialSourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/district-residential-details.py')).Hash){
                throw 'Invalid residential window evidence'
            }
            if($e.shopfronts -lt 6 -or $e.lightingRevision -ne 11 -or $e.localLightUnits -ne 'Lumens'){
                throw 'Invalid shopfront or local lighting evidence'
            }
            if($e.facadeGripCount -ne @($district.handholds).Count -or $e.facadeGripCourses -lt 100){
                throw 'Invalid architectural grip coverage'
            }
            & python (Join-Path $root 'scripts/district-batches.py') $layout $result --facades
            if($LASTEXITCODE -ne 0){throw 'Invalid district batch or facade evidence; see count details above'}
            if($e.canonicalBoxes -ne @($district.boxes).Count -or $e.canonicalLinks -ne @($district.links).Count -or
               $e.decorationActors -ne $e.decorations -or !$e.batchingDeferred -or $e.nativeReview -ne 'pending' -or
               $e.cityFeatures.fountainParts -ne 4 -or $e.cityFeatures.fountainStone -ne 1 -or $e.cityFeatures.fountainTrim -ne 1 -or $e.cityFeatures.fountainWater -ne 2 -or $e.cityFeatures.stallCanvas -ne 8 -or
               $e.cityFeatures.plazaLeaves -ne 8 -or $e.cityFeatures.plazaFlowers -ne 8 -or $e.cityFeatures.plazaDrainPieces -lt 100 -or $e.cityFeatures.plazaCutStone -lt 400 -or $e.cityFeatures.speakerPlatforms -ne 11 -or $e.cityFeatures.stallGoods -lt 16 -or $e.cityFeatures.tabernacles -lt 4 -or $e.cityFeatures.torchHolders -lt 8 -or
               $e.cityFeatures.arcadePillars -ne 14 -or $e.cityFeatures.marketStalls -ne 4 -or $e.roofCaps -ne @($district.buildings | Where-Object kind -ne 'palazzo').Count -or
               $e.windowLights -lt @($district.rooms).Count -or $e.windowLights -gt 220 -or
               $e.interiorLights -lt @($district.rooms).Count -or $e.interiorLights -gt 220){
                throw 'Invalid piazza dressing evidence'
            }
            if($kitActive -and (!$e.renaissance.packId -or $e.renaissance.assets -ne 30 -or
               $e.renaissance.climbAccents -ne 0 -or $e.renaissance.chimneys -ne 32 -or @($e.renaissance.palettes).Count -ne 5 -or
               $e.renaissance.roofTints -lt 4 -or $e.renaissanceDecorations -lt 90 -or $e.renaissanceDecorations -gt 4800)){
                throw 'Invalid Renaissance presentation evidence'
            }
            if($e.layoutSha256 -ine (Get-FileHash $layout).Hash -or $e.sourceSha256 -ine (Get-FileHash (Join-Path $root 'scripts/piazza-dressing.py')).Hash -or !$e.collisionFree -or $e.decorations -lt 100 -or $e.decorations -gt 12000){throw 'Invalid dressing evidence'}
        } finally {Remove-Item Env:MASKYR_DISTRICT_MESHES,Env:MASKYR_VERTICAL_LAYOUT,Env:MASKYR_VERTICAL_REPORT,Env:MASKYR_DRESS_REPORT -ErrorAction SilentlyContinue}
    }
    'generate-navigation' {
        Build-Target 'MaskyrEditor'
        $directory=Join-Path $root 'TestResults/Unreal/navigation-layout'
        New-Item -ItemType Directory -Force $directory | Out-Null
        $layout=Join-Path $directory 'courtyard.json'
        Remove-Item $layout -ErrorAction SilentlyContinue
        & dotnet run --project (Join-Path $root 'src/tools/MatchHarness') -c Release --no-launch-profile -- --unreal-layout $layout
        if($LASTEXITCODE -ne 0 -or !(Test-Path $layout)){throw 'Canonical layout export failed'}
        & python (Join-Path $root 'scripts/unreal-layout.py') $layout
        if($LASTEXITCODE -ne 0){throw 'Canonical layout validation failed'}
        $result=Join-Path $directory 'geometry.json'
        Remove-Item $result -ErrorAction SilentlyContinue
        $env:MASKYR_LAYOUT_EXPORT=$layout
        $env:MASKYR_LAYOUT_REPORT=$result
        try {
            $script=Join-Path $root 'src/unreal/Editor/generate_navigation_review.py'
            Invoke-Checked $cmd @($project,'-unattended','-nop4','-run=pythonscript',"-script=$script")
            if(!(Test-Path (Join-Path $root 'src/unreal/Content/Maskyr/Maps/HollowCourtyard.umap')) -or !(Test-Path $result)){throw 'Generated navigation geometry evidence missing'}
            $evidence=Get-Content $result -Raw | ConvertFrom-Json
            if($evidence.layoutSha256 -ine (Get-FileHash $layout -Algorithm SHA256).Hash -or $evidence.obstacles -ne 11 -or $evidence.spawns -ne 4 -or $evidence.navigationBuilt -ne $false){throw 'Navigation geometry evidence invalid'}
        } finally {Remove-Item Env:MASKYR_LAYOUT_EXPORT,Env:MASKYR_LAYOUT_REPORT -ErrorAction SilentlyContinue}
    }
    'test-navmesh' {
        if($NavMap -notmatch '^/Game/Maskyr/[A-Za-z0-9_/]+$'){throw 'Supply an authored /Game/Maskyr/... map with built Recast NavMesh'}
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
        $vertical=Join-Path $fixtureDir 'gateway-v2-study.json'
        Remove-Item $vertical -ErrorAction SilentlyContinue
        & dotnet run --project (Join-Path $root 'src/tools/MatchHarness') -c Release --no-launch-profile -- --vertical-wire-fixtures $vertical
        if($LASTEXITCODE -ne 0 -or !(Test-Path $vertical)){throw 'C# v2 study fixture generation failed'}
        $env:MASKYR_VERTICAL_WIRE_FIXTURES=$vertical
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
            Remove-Item Env:MASKYR_UNREAL_WIRE_FIXTURES,Env:MASKYR_VERTICAL_WIRE_FIXTURES -ErrorAction SilentlyContinue
            Remove-Item Env:MASKYR_UNREAL_PRESENTATION_REPORT -ErrorAction SilentlyContinue
        }
    }
    'test-visual' {
        if(!(Test-Path (Join-Path $root 'src/unreal/Content/Generated/MaskyrReviewV2.umap'))){throw 'Generate review map first'}
        Run-Tests 'visual' 'MaskyrReview_' @('-RenderOffscreen','-ResX=1280','-ResY=720','-windowed')
    }
}

