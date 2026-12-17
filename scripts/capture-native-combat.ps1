param(
    [Parameter(Mandatory)][string]$GameExe,
    [string]$Output=(Join-Path $PSScriptRoot '../TestResults/Unreal/native-combat'),
    [int[]]$Phases=@(20,50,66,82),
    [ValidateSet('noble','alchemist','mercenary','phantom','merchant','scholar','artisan','pilgrim')][string]$Character='noble'
)
# Review-only: renders the strike tableau (swing arc, fallen body, impact burst, leaning runner) at several strike phases.
$ErrorActionPreference='Stop'
$GameExe=(Resolve-Path $GameExe).Path
if([IO.Path]::GetFileName($GameExe) -ne 'Maskyr.exe'){throw 'Supply packaged Maskyr.exe'}
$Output=[IO.Path]::GetFullPath($Output)
New-Item $Output -ItemType Directory -Force | Out-Null
foreach($phase in $Phases){
    $png=Join-Path $Output "combat-$phase.png"
    if(Test-Path $png){throw "Preserve existing capture: $png"}
    $args=@('-MaskyrGame','-MaskyrCaptureMenu',"-MaskyrCharacter=$Character","-MaskyrReviewCombat=$phase",('-MaskyrCaptureFile="'+$png+'"'),'-windowed','-ResX=1280','-ResY=720','-nosound','-NoSplash','-unattended')
    $p=Start-Process -FilePath $GameExe -WorkingDirectory (Split-Path $GameExe) -ArgumentList $args -PassThru
    try{
        if(!$p.WaitForExit(90000)){throw "Combat capture timeout: $phase"}
        if($p.ExitCode -ne 0 -or !(Test-Path $png)){throw "Combat capture failed: $phase"}
    }finally{if(!$p.HasExited){Stop-Process -Id $p.Id -Force}}
}
Write-Output "MASKYR_NATIVE_COMBAT_CAPTURE_OK count=$($Phases.Count)"
