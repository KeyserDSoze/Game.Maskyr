param(
    [Parameter(Mandatory)][string]$GameExe,
    [string]$Output=(Join-Path $PSScriptRoot '../TestResults/Unreal/native-home'),
    [ValidateRange(-1,13)][int]$Overview=-1,
    [string]$ExecCmds=""
)
$ErrorActionPreference='Stop'
$GameExe=(Resolve-Path $GameExe).Path
if([IO.Path]::GetFileName($GameExe) -ne 'Maskyr.exe'){throw 'Supply packaged Maskyr.exe'}
$Output=[IO.Path]::GetFullPath($Output)
New-Item $Output -ItemType Directory -Force | Out-Null
$png=Join-Path $Output $(if($Overview -ge 0){"overview-$Overview-1440x900.png"}else{'home-1440x900.png'})
if(Test-Path $png){throw "Preserve existing capture: $png"}
$extra=if($ExecCmds){@('--exec-cmds',$ExecCmds)}else{@()}
& python (Join-Path $PSScriptRoot 'unreal-menu.py') --game-exe $GameExe --capture-home $png --overview $Overview @extra
if($LASTEXITCODE -ne 0){throw 'Native Home capture launcher failed'}
if(!(Test-Path $png)){throw 'Native Home capture missing'}
$bytes=[IO.File]::ReadAllBytes($png)
function ReadUInt32BE([byte[]]$data,[int]$offset){
    return [uint64]$data[$offset]*16777216+[uint64]$data[$offset+1]*65536+[uint64]$data[$offset+2]*256+[uint64]$data[$offset+3]
}
if($bytes.Length -lt 4096 -or [Convert]::ToHexString($bytes[0..7]) -ne '89504E470D0A1A0A' -or
   (ReadUInt32BE $bytes 16) -ne 1440 -or (ReadUInt32BE $bytes 20) -ne 900){throw 'Invalid Home capture'}
@{resolution='1440x900';gameSha256=(Get-FileHash $GameExe -Algorithm SHA256).Hash;
    image=[IO.Path]::GetFileName($png);sha256=(Get-FileHash $png -Algorithm SHA256).Hash;bytes=$bytes.Length} |
    ConvertTo-Json | Set-Content (Join-Path $Output 'evidence.json') -Encoding utf8
Write-Output 'MASKYR_NATIVE_HOME_CAPTURE_OK 1440x900'
