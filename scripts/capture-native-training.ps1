param(
    [Parameter(Mandatory)][string]$GameExe,
    [string]$Output=(Join-Path $PSScriptRoot '../TestResults/Unreal/native-training')
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$GameExe=(Resolve-Path $GameExe).Path
if([IO.Path]::GetFileName($GameExe) -ne 'Maskyr.exe'){throw 'Supply packaged Maskyr.exe'}
$Output=[IO.Path]::GetFullPath($Output)
New-Item $Output -ItemType Directory -Force | Out-Null
if(@(Get-ChildItem $Output -File).Count){throw "Preserve existing training review evidence: $Output"}
$project=Join-Path $root 'src/tools/MatchHarness/MatchHarness.csproj'
& dotnet build $project -c Release
if($LASTEXITCODE -ne 0){throw 'Managed local review host build failed'}
$dll=Join-Path $root 'src/tools/MatchHarness/bin/Release/net10.0/Game.Maskyr.MatchHarness.dll'
$probe=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,8099)
try{$probe.Start()}catch{throw 'Training port 8099 is occupied; stop the existing local service before review.'}finally{$probe.Stop()}
$hostProcess=Start-Process -FilePath 'dotnet' -ArgumentList @(('"' + $dll + '"'),'--native-training','8099') -WorkingDirectory $root -PassThru
function ReadUInt32BE([byte[]]$data,[int]$offset){
    return [uint64]$data[$offset]*16777216+[uint64]$data[$offset+1]*65536+[uint64]$data[$offset+2]*256+[uint64]$data[$offset+3]
}
try{
    $ready=$false
    for($i=0;$i -lt 100;$i++){
        if($hostProcess.HasExited){throw 'Owned review host exited'}
        try{
            $health=Invoke-RestMethod 'http://127.0.0.1:8099/health/training' -TimeoutSec 2
            if($health.nativeClient -and $health.catalog -eq 'social-v2'){$ready=$true;break}
        }catch{}
        Start-Sleep -Milliseconds 100
    }
    if(!$ready){throw 'Owned host did not become ready'}
    $captures=@()
    $cases=@(
        @{width=1280;height=720;character='merchant';appearance=4;palette=6},
        @{width=1920;height=1080;character='pilgrim';appearance=7;palette=8}
    )
    foreach($case in $cases){
        $resolution="$($case.width)x$($case.height)"
        $png=Join-Path $Output "training-$resolution.png"
        $args=@('-MaskyrGame','-MaskyrCaptureTraining',"-MaskyrCharacter=$($case.character)","-MaskyrReviewPalette=$($case.palette)",('-MaskyrCaptureFile="'+$png+'"'),'-windowed',"-ResX=$($case.width)","-ResY=$($case.height)",'-nosound','-NoSplash','-unattended')
        $game=Start-Process -FilePath $GameExe -WorkingDirectory (Split-Path $GameExe) -ArgumentList $args -PassThru
        try{
            if(!$game.WaitForExit(90000)){throw "Packaged training capture timed out: $resolution"}
            if($game.ExitCode -ne 0){throw "Native client exited $($game.ExitCode): $resolution"}
            if(!(Test-Path $png) -or !(Test-Path "$png.json")){throw "Training capture or authoritative evidence missing: $resolution"}
            $bytes=[IO.File]::ReadAllBytes($png)
            if($bytes.Length -lt 4096 -or [Convert]::ToHexString($bytes[0..7]) -ne '89504E470D0A1A0A' -or
                (ReadUInt32BE $bytes 16) -ne $case.width -or (ReadUInt32BE $bytes 20) -ne $case.height){throw "Invalid PNG or resolution: $resolution"}
            $e=Get-Content "$png.json" -Raw | ConvertFrom-Json -AsHashtable
            if($e.Count -ne 12 -or $e.character -ne $case.character -or $e.appearance -ne $case.appearance -or
                $e.palette -ne $case.palette -or $e.bodies -ne 45 -or $e.skinned -ne $true -or
                $e.tick -lt 120 -or $e.tick -gt 600 -or $e.ack -lt 20 -or
                ![double]::IsFinite([double]$e.speed) -or $e.speed -lt 4.9 -or $e.speed -gt 5.1 -or
                ![double]::IsFinite([double]$e.facingX) -or $e.facingX -lt .99 -or
                ![double]::IsFinite([double]$e.facingZ) -or [math]::Abs([double]$e.facingZ) -gt .1 -or
                $e.clip -ne 2 -or
                ![double]::IsFinite([double]$e.distanceMetres) -or $e.distanceMetres -lt .3 -or $e.distanceMetres -gt 15){
                throw "Invalid native frame evidence: $resolution"
            }
            $captures+=@{resolution=$resolution;image=[IO.Path]::GetFileName($png);sha256=(Get-FileHash $png -Algorithm SHA256).Hash;frame=$e}
        }finally{
            if(!$game.HasExited){Stop-Process -Id $game.Id -Force}
        }
        Start-Sleep -Seconds 2
    }
    if(@($captures.sha256 | Sort-Object -Unique).Count -ne 2){throw 'Duplicate gameplay captures'}
    @{gameSha256=(Get-FileHash $GameExe -Algorithm SHA256).Hash;captures=$captures;world='managed-reference'} |
        ConvertTo-Json -Depth 6 | Set-Content (Join-Path $Output 'evidence.json') -Encoding utf8
    Write-Output 'MASKYR_NATIVE_TRAINING_CAPTURE_OK count=2'
}finally{
    if(!$hostProcess.HasExited){Stop-Process -Id $hostProcess.Id -Force}
}
