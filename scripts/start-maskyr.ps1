param(
    [string]$GameExe,
    [switch]$ServerOnly,
    # Lets friends on the same network reach this PC's server. Without it only this PC can.
    [switch]$Lan,
    [switch]$BuildPackage,
    [switch]$RebuildGraphics,
    [switch]$RebuildCharacters,
    [string]$EngineRoot=$env:UNREAL_ENGINE_ROOT,
    [string]$Blender=$env:MASKYR_BLENDER,
    [string]$Version='0.1.0-alpha.1'
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$compose=@('compose','-f',(Join-Path $root 'scripts/compose.yaml'),'-f',(Join-Path $root 'scripts/compose.game.yaml'))
if($RebuildCharacters -and !$RebuildGraphics){throw 'RebuildCharacters requires RebuildGraphics'}
# A package folder is never overwritten, so every build without an explicit -Version gets its own.
if($BuildPackage -and !$RebuildGraphics -and !$PSBoundParameters.ContainsKey('Version')){
    $Version='0.1.0-alpha.'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
    Write-Output "Building package $Version"
}
if($RebuildGraphics){
    if($ServerOnly){throw 'RebuildGraphics cannot be combined with ServerOnly'}
    if($GameExe){throw 'RebuildGraphics selects the newly packaged executable; do not supply GameExe'}
    if(!$PSBoundParameters.ContainsKey('Version')){
        $Version='0.1.0-graphics.'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
    }
    & (Join-Path $root 'scripts/prepare-maskyr-graphics.ps1') -RebuildCharacters:$RebuildCharacters
    if(!$? -or $LASTEXITCODE -ne 0){throw 'Graphics rebuild preparation failed'}
    $BuildPackage=$true
    Write-Output "Rebuilding graphics package $Version"
}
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
    # Windows keys firewall rules by program path; always run from one stable folder.
    $source=Split-Path $GameExe -Parent
    $stable=Join-Path $root 'dist\current\Windows'
    if((Resolve-Path $source).Path -ne [IO.Path]::GetFullPath($stable)){
        New-Item $stable -ItemType Directory -Force | Out-Null
        & robocopy $source $stable /MIR /NFL /NDL /NJH /NJS /NP /R:2 /W:1 | Out-Null
        if($LASTEXITCODE -ge 8){throw 'Unable to stage the package in dist\current'}
        $global:LASTEXITCODE=0
        $GameExe=Join-Path $stable 'Maskyr.exe'
    }
    $ruled=@(Get-NetFirewallRule -Direction Inbound -Action Block -Enabled True -ErrorAction SilentlyContinue |
        Where-Object {$_.DisplayName -like 'Maskyr local build - block inbound*'}).Count
    if($ruled -lt 2){Write-Warning 'First run: from an elevated PowerShell run scripts\setup-maskyr-firewall.ps1 once to stop Windows firewall prompts.'}
}
# The API and the training server share a key that lives only as long as these containers.
if(!$env:MASKYR_MATCH_SERVER_KEY){
    $bytes=New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $env:MASKYR_MATCH_SERVER_KEY=($bytes|ForEach-Object{$_.ToString('x2')}) -join ''
}
# Set both ways: the values of an earlier -Lan run stay in the PowerShell session.
$env:MASKYR_BIND=if($Lan){'0.0.0.0'}else{'127.0.0.1'}
$env:MASKYR_LAN=if($Lan){'true'}else{'false'}
& docker @compose up -d --build --remove-orphans --wait --wait-timeout 180
if($LASTEXITCODE -ne 0){throw 'Docker Compose failed'}
$health=Invoke-RestMethod 'http://127.0.0.1:8099/health/training' -TimeoutSec 5
if(!$health.nativeClient -or $health.catalog -ne 'social-v2'){throw 'Training service not ready'}
Write-Output 'Maskyr local stack ready. Training service: 127.0.0.1:8099'
if($Lan){
    Write-Output 'Friends on your network write one of these addresses on their start screen:'
    Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        Where-Object {$_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' -and $_.AddressState -eq 'Preferred'} |
        ForEach-Object {Write-Output ('  {0}  ({1})' -f $_.IPAddress,$_.InterfaceAlias)}
    if(!(Get-NetFirewallRule -DisplayName 'Maskyr local server - allow friends' -ErrorAction SilentlyContinue)){
        Write-Warning 'Once, from an elevated PowerShell: scripts\setup-maskyr-firewall.ps1 -Lan'
    }
    # The firewall permission covers private networks only.
    if(Get-NetConnectionProfile -ErrorAction SilentlyContinue | Where-Object {$_.NetworkCategory -eq 'Public'}){
        Write-Warning 'A network of this PC is marked Public, so friends cannot connect through it. If it is your home network, set it to Private in Windows Settings.'
    }
    Write-Warning 'Anyone on your network can now reach this development server, including the test account user1/user1.'
}
if(!$ServerOnly){
    # The game signs in by itself; it must not inherit the key shared by the two services.
    $arguments=@('-windowed','-ResX=1440','-ResY=900','-NoSplash')
    if($env:MASKYR_API_PORT){$arguments+="-MaskyrApiPort=$($env:MASKYR_API_PORT)"}
    $key=$env:MASKYR_MATCH_SERVER_KEY
    $env:MASKYR_MATCH_SERVER_KEY=$null
    try{Start-Process -FilePath $GameExe -ArgumentList $arguments -WorkingDirectory (Split-Path $GameExe -Parent) -Wait}
    finally{$env:MASKYR_MATCH_SERVER_KEY=$key}
}
