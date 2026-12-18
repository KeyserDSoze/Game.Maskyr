param(
    [Parameter(Mandatory)][string]$GameExe,
    [string]$Output=(Join-Path $PSScriptRoot '../TestResults/Unreal/native-menu'),
    [ValidateSet('1280x720','1920x1080')][string]$Resolution='1280x720'
)
$ErrorActionPreference='Stop'
$GameExe=(Resolve-Path $GameExe).Path
if([IO.Path]::GetFileName($GameExe) -ne 'Maskyr.exe'){throw 'Supply packaged Maskyr.exe'}
$Output=[IO.Path]::GetFullPath($Output)
New-Item $Output -ItemType Directory -Force | Out-Null
$width,$height=$Resolution.Split('x')
$names=@('noble','alchemist','mercenary','phantom','merchant','scholar','artisan','pilgrim')
$evidence=@()
foreach($name in $names){
    $png=Join-Path $Output "$name-$Resolution.png"
    if(Test-Path $png){throw "Preserve existing capture: $png"}
    $args=@('-MaskyrGame','-MaskyrCaptureMenu',"-MaskyrCharacter=$name",('-MaskyrCaptureFile="'+$png+'"'),'-windowed',"-ResX=$width","-ResY=$height",'-nosound','-NoSplash','-unattended')
    $p=Start-Process -FilePath $GameExe -WorkingDirectory (Split-Path $GameExe) -ArgumentList $args -PassThru
    try{
        if(!$p.WaitForExit(90000)){throw "Native menu capture timeout: $name"}
        if($p.ExitCode -ne 0){throw "Native client exited $($p.ExitCode): $name"}
        if(!(Test-Path $png)){throw "Native capture missing: $name"}
        $bytes=[IO.File]::ReadAllBytes($png)
        if($bytes.Length -lt 4096 -or [Convert]::ToHexString($bytes[0..7]) -ne '89504E470D0A1A0A'){throw "Invalid PNG: $name"}
        function ReadUInt32BE([byte[]]$data,[int]$offset){
            return [uint64]$data[$offset]*16777216+[uint64]$data[$offset+1]*65536+[uint64]$data[$offset+2]*256+[uint64]$data[$offset+3]
        }
        if((ReadUInt32BE $bytes 16) -ne [int]$width -or (ReadUInt32BE $bytes 20) -ne [int]$height){throw "Unexpected capture resolution: $name"}
        $evidence+=@{character=$name;file=[IO.Path]::GetFileName($png);sha256=(Get-FileHash $png -Algorithm SHA256).Hash;bytes=$bytes.Length}
    }finally{
        if(!$p.HasExited){Stop-Process -Id $p.Id -Force}
    }
}
if(@($evidence.sha256 | Sort-Object -Unique).Count -ne 8){throw 'Duplicate native captures'}
@{resolution=$Resolution;gameSha256=(Get-FileHash $GameExe -Algorithm SHA256).Hash;captures=$evidence} | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $Output "evidence-$Resolution.json") -Encoding utf8
Write-Output "MASKYR_NATIVE_MENU_CAPTURE_OK $Resolution count=$($evidence.Count)"
