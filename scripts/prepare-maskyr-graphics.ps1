param(
    [switch]$RebuildCharacters,
    [switch]$DryRun
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project=Join-Path $root 'src\unreal\Maskyr.uproject'
$dist=Join-Path $root 'dist'
$distPrefix=[IO.Path]::GetFullPath($dist).TrimEnd('\')+'\'

if(!$DryRun){
    $editors=@(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Where-Object {
        $_.Name -in @('UnrealEditor.exe','UnrealEditor-Cmd.exe') -and $_.CommandLine -like "*$project*"
    })
    if($editors.Count){throw 'Close the Maskyr Unreal Editor or commandlet before rebuilding graphics.'}
    foreach($process in @(Get-Process -Name Maskyr -ErrorAction SilentlyContinue)){
        $path=$null
        try{$path=$process.Path}catch{}
        if($path -and [IO.Path]::GetFullPath($path).StartsWith($distPrefix,[StringComparison]::OrdinalIgnoreCase)){
            Write-Output "Stopping packaged Maskyr process $($process.Id)"
            Stop-Process -Id $process.Id -Force
        }
    }
}

$targets=@(
    'src\unreal\Content\Generated\Materials',
    'src\unreal\Content\Generated\DistrictSurfaces',
    'src\unreal\Content\Generated\DistrictMeshes',
    'src\unreal\Content\Generated\RenaissanceKit',
    'src\unreal\Content\Generated\Piazza',
    'src\unreal\Content\Maskyr\Characters\GeneratedRenaissanceV1',
    'src\unreal\Content\Maskyr\Animations\GeneratedRenaissanceV1',
    'src\unreal\Content\Maskyr\Maps\HollowDistrictStudy.umap',
    'src\unreal\Content\Maskyr\Training\district.json',
    'TestResults\Unreal\vertical',
    'TestResults\Unreal\district-meshes',
    'TestResults\Unreal\renaissance',
    'src\unreal\Saved\Cooked',
    'src\unreal\Saved\StagedBuilds',
    'src\unreal\DerivedDataCache'
)
if($RebuildCharacters){
    $targets+=@(
        'src\unreal\Content\Maskyr\Characters\GeneratedSocialV2',
        'src\unreal\Content\Maskyr\Animations\GeneratedSocialV2'
    )
}
foreach($target in $targets){
    $path=Join-Path $root $target
    if(!(Test-Path $path)){continue}
    $item=Get-Item $path -Force
    if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){
        throw "Refusing to remove reparse point: $path"
    }
    Write-Output $(if($DryRun){"Would remove generated graphics output: $path"}else{"Removing generated graphics output: $path"})
    if(!$DryRun){Remove-Item $path -Recurse -Force}
}
Write-Output $(if($DryRun){'Graphics rebuild plan complete.'}else{'Graphics rebuild preparation complete.'})
