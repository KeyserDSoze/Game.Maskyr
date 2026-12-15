param(
    [string]$GameExe,
    [switch]$ServerOnly,
    [switch]$BuildPackage,
    [string]$EngineRoot=$env:UNREAL_ENGINE_ROOT,
    [string]$Blender=$env:MASKYR_BLENDER,
    [string]$Version='0.1.0-alpha.1'
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$compose=@('compose','-f',(Join-Path $root 'scripts/compose.yaml'),'-f',(Join-Path $root 'scripts/compose.identity.yaml'),'-f',(Join-Path $root 'scripts/compose.game.yaml'))
if(!$ServerOnly){
    if($BuildPackage){
        & (Join-Path $root 'scripts/package-maskyr.ps1') -EngineRoot $EngineRoot -Blender $Blender -Version $Version
        if(!$? -or $LASTEXITCODE -ne 0){throw 'Packaging failed'}
    }
    if(!$GameExe){
        $folder=Join-Path $root "dist/Maskyr-$Version-Win64"
        $GameExe=(Get-ChildItem $folder -Filter Maskyr.exe -Recurse -File -ErrorAction SilentlyContinue | Where-Object {$_.Directory.Name -in @('Windows','WindowsNoEditor')} | Select-Object -First 1).FullName
    }
    if(!$GameExe -or !(Test-Path $GameExe -PathType Leaf)){throw 'Supply -GameExe with the packaged Maskyr.exe or use -BuildPackage'}
    $GameExe=(Resolve-Path $GameExe).Path
}
& docker @compose up -d --build --wait --wait-timeout 180
if($LASTEXITCODE -ne 0){throw 'Docker Compose failed'}
$health=Invoke-RestMethod 'http://127.0.0.1:8099/health/training' -TimeoutSec 5
if(!$health.nativeClient -or $health.catalog -ne 'social-v2'){throw 'Training service not ready'}
Write-Output 'Maskyr local stack ready. Training service: 127.0.0.1:8099'
if(!$ServerOnly){Start-Process -FilePath $GameExe -WorkingDirectory (Split-Path $GameExe)}
