param(
    [string]$EngineRoot=$env:UNREAL_ENGINE_ROOT,
    [string]$Blender=$env:MASKYR_BLENDER,
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+([.-][A-Za-z0-9.-]+)?$')][string]$Version='0.1.0-alpha.1',
    [string]$Output
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if(!$EngineRoot){throw 'Set UNREAL_ENGINE_ROOT to Unreal Engine 5.9'}
$EngineRoot=(Resolve-Path $EngineRoot).Path
$uat=Join-Path $EngineRoot 'Engine/Build/BatchFiles/RunUAT.bat'
if(!(Test-Path $uat)){throw 'Unreal Automation Tool missing'}
$engineVersion=Get-Content (Join-Path $EngineRoot 'Engine/Build/Build.version') -Raw | ConvertFrom-Json
if($engineVersion.MajorVersion -ne 5 -or $engineVersion.MinorVersion -ne 9){throw 'Unreal Engine 5.9 required'}
if(!$Output){$Output=Join-Path $root "dist/Maskyr-$Version-Win64"}
$Output=[IO.Path]::GetFullPath($Output)
if(Test-Path $Output){throw "Output already exists: $Output"}
$project=Join-Path $root 'src/unreal/Maskyr.uproject'
$dev=Join-Path $root 'scripts/unreal-dev.ps1'
$content=Join-Path $root 'src/unreal/Content'
$layout=Join-Path $root 'TestResults/Unreal/vertical/district.json'
$report=Join-Path $root 'TestResults/Unreal/vertical/geometry.json'
$map=Join-Path $content 'Maskyr/Maps/HollowDistrictStudy.umap'
function RunDev([string[]]$Arguments){
    & $dev @Arguments -EngineRoot $EngineRoot -Blender $Blender
    if(!$? -or $LASTEXITCODE -ne 0){throw "Unreal preparation failed: $Arguments"}
}
RunDev @('generate-materials')
RunDev @('generate-audio')
if(!(Test-Path $map)){
    RunDev @('generate-vertical')
}else{
    if(!(Test-Path $layout) -or !(Test-Path $report)){throw 'Existing map has no generation evidence. Use a clean workspace or restore the matching evidence.'}
    $canonical=Join-Path ([IO.Path]::GetTempPath()) ("maskyr-"+[Guid]::NewGuid()+".json")
    try{
        & dotnet run --project (Join-Path $root 'src/tools/MatchHarness') -c Release --no-launch-profile -- --vertical-layout-piazza $canonical
        if($LASTEXITCODE -ne 0){throw 'Layout export failed'}
        if((Get-FileHash $canonical).Hash -ne (Get-FileHash $layout).Hash){throw 'Map layout is stale; run start-maskyr.ps1 -RebuildGraphics'}
    }finally{Remove-Item $canonical -ErrorAction SilentlyContinue}
}
$geometry=Get-Content $report -Raw | ConvertFrom-Json
$district=Get-Content $layout -Raw | ConvertFrom-Json
if($geometry.layoutSha256 -ine (Get-FileHash $layout -Algorithm SHA256).Hash -or $geometry.boxes -ne @($district.boxes).Count -or $geometry.links -ne @($district.links).Count -or $district.map -ne 'piazza-del-pavone-v1'){throw 'Invalid map evidence'}
$renaissance=$env:MASKYR_RENAISSANCE_KIT
$renaissanceReport=Join-Path $root 'TestResults/Unreal/renaissance/import.json'
$renaissanceContent=Join-Path $content 'Generated/RenaissanceKit'
if($renaissance){
    $renaissance=[IO.Path]::GetFullPath($renaissance)
    if(!(Test-Path -LiteralPath $renaissance -PathType Container)){throw "Renaissance kit directory missing: $renaissance"}
    $env:MASKYR_RENAISSANCE_KIT=$renaissance
    $needImport=!(Test-Path $renaissanceContent -PathType Container) -or !(Test-Path $renaissanceReport -PathType Leaf)
    if(!$needImport){
        $evidence=Get-Content $renaissanceReport -Raw | ConvertFrom-Json
        $needImport=$false
        if($evidence.version -ne 3 -or $evidence.artRevision -ne 8 -or
           [IO.Path]::GetFullPath($evidence.sourceDirectory) -ine $renaissance){throw 'Renaissance kit evidence is stale; run -RebuildGraphics'}
        foreach($entry in @($evidence.sourceSha256.PSObject.Properties)){
            $file=Join-Path $renaissance $entry.Name
            if(!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ine $entry.Value){
                throw 'Renaissance FBX evidence is stale; run -RebuildGraphics'
            }
        }
        foreach($entry in @($evidence.textureSha256.PSObject.Properties)){
            $file=Join-Path (Split-Path $renaissance -Parent) "Textures\$($entry.Name)"
            if(!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ine $entry.Value){
                throw 'Renaissance texture evidence is stale; run -RebuildGraphics'
            }
        }
        if(@($evidence.sourceSha256.PSObject.Properties).Count -ne 30 -or @($evidence.assets.PSObject.Properties).Count -ne 30){throw 'Incomplete Renaissance kit evidence'}
    }
    if($needImport){RunDev @('import-renaissance-kit')}
    if(!(Test-Path $renaissanceReport -PathType Leaf)){throw 'Renaissance import evidence missing'}
}
RunDev @('dress-vertical')
$meshes=Join-Path $content 'Maskyr/Characters/GeneratedSocialV2'
$animations=Join-Path $content 'Maskyr/Animations/GeneratedSocialV2'
if((Test-Path $meshes) -xor (Test-Path $animations)){throw 'Incomplete GeneratedSocialV2 pack; preserve it and use a clean generated workspace'}
if(!(Test-Path $meshes) -and !(Test-Path $animations)){
    if(!$Blender){throw 'Set MASKYR_BLENDER to Blender executable to import the social pack'}
    & $dev import-character-pack -EngineRoot $EngineRoot -Blender $Blender -SocialCatalog
    if(!$? -or $LASTEXITCODE -ne 0){throw 'Social character import failed'}
}
# Refuse to cook stale generated assets even when all expected filenames exist.
$sourceNames=@('noble','alchemist','mercenary','phantom','merchant','scholar','artisan','pilgrim','social-motion')
$sourceHashes=@{}
foreach($name in $sourceNames){$sourceHashes["$name.gltf"]=(Get-FileHash (Join-Path $root "art/characters/$name.gltf") -Algorithm SHA256).Hash}
$validImport=$false
foreach($file in @(Get-ChildItem (Join-Path $root 'TestResults/Unreal/character-pack') -Filter import.json -Recurse -File -ErrorAction SilentlyContinue)){
    try{$e=Get-Content $file.FullName -Raw | ConvertFrom-Json -AsHashtable}catch{continue}
    if($e.artRevision -ne 2 -or $e.manifest.version -ne 2 -or !$e.sourceSha256){continue}
    $valid=$true
    foreach($name in $sourceHashes.Keys){if($e.sourceSha256[$name] -ine $sourceHashes[$name]){$valid=$false;break}}
    if($valid){$validImport=$true;break}
}
if(!$validImport){throw 'GeneratedSocialV2 source evidence missing or stale; preserve old assets and use a clean generated workspace'}
RunDev @('repair-character-materials')
# Optional CC0 Quaternius characters replace the procedural pack in the client when imported (fetch-maskyr-character-assets.ps1).
$characterTextures=Join-Path $root 'art/local/characters/textures/manifest.json'
$rcMeshes=Join-Path $content 'Maskyr/Characters/GeneratedRenaissanceV1'
$rcAnimations=Join-Path $content 'Maskyr/Animations/GeneratedRenaissanceV1'
$rcReport=Join-Path $root 'TestResults/Unreal/renaissance-characters/latest.json'
if(Test-Path $characterTextures){
    if((Test-Path $rcMeshes) -xor (Test-Path $rcAnimations)){throw 'Incomplete GeneratedRenaissanceV1 pack; use -RebuildGraphics'}
    if(!(Test-Path $rcMeshes)){
        if(!$Blender){throw 'Set MASKYR_BLENDER to Blender executable to import the Renaissance characters'}
        RunDev @('import-renaissance-characters')
    }
    if(!(Test-Path $rcReport)){throw 'Renaissance character evidence missing; use -RebuildGraphics'}
    $rc=Get-Content $rcReport -Raw | ConvertFrom-Json
    foreach($entry in @((Get-Content $characterTextures -Raw | ConvertFrom-Json).textures.PSObject.Properties)){
        if($rc.textureSha256.($entry.Name) -ine $entry.Value.sha256){throw 'Renaissance character textures are stale; use -RebuildGraphics'}
    }
    foreach($entry in @($rc.buildSha256.PSObject.Properties)){
        if((Get-FileHash (Join-Path $root $entry.Name) -Algorithm SHA256).Hash -ine $entry.Value){throw 'Renaissance character build scripts changed; use -RebuildGraphics'}
    }
    foreach($name in @('noble','alchemist','mercenary','phantom','merchant','scholar','artisan','pilgrim','keeper','shopwoman','lord','guard','preacher')){
        if(!(Test-Path (Join-Path $rcMeshes "$name/SK_$name.uasset"))){throw "Missing Renaissance mesh: $name"}
    }
    foreach($name in @('idle','walk','run','strike','hit','down','respawn','parry','climb','jump','jump_start','land','stun','talk_idle','talk_walk','work','browse','kneel','drink','roll','sit','sit_talk','stagger','sit_down','stand_up','hang','mantle','leap','fall','land_deep','down_forward','wall_climb')){
        if(!(Test-Path (Join-Path $rcAnimations "A_$name.uasset"))){throw "Missing Renaissance animation: $name"}
    }
}
foreach($family in @('Limestone','Timber','Textile')){
    if(!(Test-Path (Join-Path $content "Generated/Materials/M_Art2_$family.uasset"))){throw "Missing art material: $family"}
    foreach($channel in @('Color','Normal','Roughness')){
        if(!(Test-Path (Join-Path $content "Generated/Materials/T_Art2_$family$channel.uasset"))){throw "Missing art texture: $family$channel"}
    }
}
foreach($name in @('noble','alchemist','mercenary','phantom','merchant','scholar','artisan','pilgrim')){
    if(!(Test-Path (Join-Path $meshes "$name/SK_$name.uasset"))){throw "Missing mesh: $name"}
}
foreach($name in @('idle','walk','run','strike','hit','down','respawn','parry','climb','jump','stun','talk_idle','talk_walk')){
    if(!(Test-Path (Join-Path $animations "A_$name.uasset"))){throw "Missing animation: $name"}
}
foreach($name in @('Step0','Step1','Step2','Water','Wind','Market','Talk0','Talk1','Talk2','CueThreat','CueGain','CueLoss','CueSwing')){
    if(!(Test-Path (Join-Path $content "Generated/Audio/$name.uasset"))){throw "Missing audio: $name"}
}
foreach($name in @('noble','alchemist','mercenary','phantom','merchant','scholar','artisan','pilgrim')){
    if(!(Test-Path (Join-Path $content "Generated/Materials/PortraitsV2/T_Look_$name.uasset"))){throw "Missing target portrait: $name"}
}
$stageLayout=Join-Path $content 'Maskyr/Training/district.json'
New-Item (Split-Path $stageLayout) -ItemType Directory -Force | Out-Null
Copy-Item $layout $stageLayout -Force
New-Item $Output -ItemType Directory | Out-Null
& $uat BuildCookRun "-project=$project" -noP4 -unattended -utf8output -platform=Win64 -clientconfig=Development -build -cook -stage -pak -prereqs -archive "-archivedirectory=$Output" -map=/Game/Maskyr/Maps/HollowDistrictStudy
if($LASTEXITCODE -ne 0){throw 'Windows package failed'}
$game=Get-ChildItem $Output -Filter Maskyr.exe -Recurse -File | Where-Object {$_.Directory.Name -in @('Windows','WindowsNoEditor')} | Select-Object -First 1
if(!$game){throw 'Packaged Maskyr.exe missing'}
if(!(Get-ChildItem $Output -Filter district.json -Recurse -File)){throw 'Staged runtime layout missing'}
if(!(Get-ChildItem $Output -Filter '*.pak' -Recurse -File) -and !(Get-ChildItem $Output -Filter '*.utoc' -Recurse -File)){throw 'Cooked package missing'}
$metadata=@{version=$Version;configuration='Development';platform='Win64';commit=(& git -C $root rev-parse HEAD);trainingPort=8099}
$metadata | ConvertTo-Json | Set-Content (Join-Path $game.Directory.FullName 'Maskyr-build.json') -Encoding utf8
@'
MASKYR - Local MVP preview (Windows x64)
Host: start from the repository with scripts\start-maskyr.ps1 (add -Lan to play with friends on your network). It starts the server and then the game.
Friend: run Maskyr.exe and write the host's address under "Server address" on the start screen. Nothing else to install.
The game does everything itself: sign in or create an account (or play as a guest), choose a mode, play against the computer, or create a room and share its code.
In a match use WASD to walk, Shift to run, Space to jump or climb, C to drop from a ledge, E to strike and ESC to return to Home.
Training, alone or with friends, never awards XP or rating. The server is a development server for your own network: do not expose it to the internet.
This is a portable Development package, not a signed installer or production multiplayer release.
'@ | Set-Content (Join-Path $game.Directory.FullName 'README-PLAY.txt') -Encoding utf8
$zip="$Output.zip"
if(Test-Path $zip){throw "Archive already exists: $zip"}
Compress-Archive -Path (Join-Path $Output '*') -DestinationPath $zip -CompressionLevel Optimal
$hash=(Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $([IO.Path]::GetFileName($zip))" | Set-Content "$zip.sha256" -Encoding ascii
Write-Output "Packaged game: $($game.FullName)"
Write-Output "Archive: $zip"
