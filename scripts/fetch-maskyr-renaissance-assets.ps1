param(
    [string]$Output=(Join-Path $PSScriptRoot '../art/local/renaissance')
)
$ErrorActionPreference='Stop'
$Output=[IO.Path]::GetFullPath($Output)
New-Item $Output -ItemType Directory -Force | Out-Null
$ambient=Join-Path $Output 'AmbientCG'
New-Item $ambient -ItemType Directory -Force | Out-Null

function Get-ItchSession(){
    $session=[Microsoft.PowerShell.Commands.WebRequestSession]::new()
    $page=Invoke-WebRequest 'https://quaternius.itch.io/medieval-village-megakit/purchase' -WebSession $session -UseBasicParsing
    $csrf=[regex]::Match($page.Content,'<meta name="csrf_token"\s+value="([^"]+)"').Groups[1].Value
    if(!$csrf){throw 'Cannot resolve itch CSRF token'}
    [pscustomobject]@{Session=$session;Csrf=$csrf}
}
function Get-Quaternius(){
    $zip=Join-Path $Output 'MedievalVillageMegaKit-Standard.zip'
    if(!(Test-Path $zip)){
        $resolved=Get-ItchSession
        $download=Invoke-RestMethod 'https://quaternius.itch.io/medieval-village-megakit/download_url' -Method Post `
            -WebSession $resolved.Session -Headers @{'X-CSRF-Token'=$resolved.Csrf} -Body @{csrf_token=$resolved.Csrf}
        $page=Invoke-WebRequest $download.url -WebSession $resolved.Session -UseBasicParsing
        $csrf=[regex]::Match($page.Content,'<meta name="csrf_token"\s+value="([^"]+)"').Groups[1].Value
        $file=Invoke-RestMethod 'https://quaternius.itch.io/medieval-village-megakit/file/12563480?source=game_download' -Method Post `
            -WebSession $resolved.Session -Headers @{'X-CSRF-Token'=$csrf} -Body @{csrf_token=$csrf}
        if(!$file.url){throw 'Cannot resolve Quaternius standard kit URL'}
        Invoke-WebRequest $file.url -WebSession $resolved.Session -OutFile $zip -UseBasicParsing
    }
    $kit=Join-Path $Output 'Quaternius'
    if(!(Test-Path $kit)){Expand-Archive $zip $kit -Force}
    $fbx=[IO.Path]::Combine($kit,'Medieval Village MegaKit[Standard]','FBX')
    if(!(Test-Path -LiteralPath $fbx -PathType Container)){throw 'Quaternius Standard FBX directory missing'}
    return $fbx
}

$fbx=Get-Quaternius
$ambientFiles=@(
    'PavingStones141_1K-PNG.zip',
    'PaintedPlaster007_1K-PNG.zip',
    'RoofingTiles014A_1K-PNG.zip'
)
foreach($file in $ambientFiles){
    $zip=Join-Path $ambient $file
    if(!(Test-Path $zip)){Invoke-WebRequest "https://ambientcg.com/get?file=$file" -OutFile $zip -UseBasicParsing}
    $directory=Join-Path $ambient ([IO.Path]::GetFileNameWithoutExtension($file))
    if(!(Test-Path $directory)){Expand-Archive $zip $directory -Force}
}
$textures=Join-Path $Output 'textures'
& python (Join-Path $PSScriptRoot 'prepare-renaissance-textures.py') --ambient $ambient --output $textures
if($LASTEXITCODE -ne 0){throw 'Renaissance texture preparation failed'}
@{
    quaternius=@{
        pack='Medieval Village MegaKit [Standard]'
        source='https://quaternius.itch.io/medieval-village-megakit'
        license='CC0-1.0'
        licenseEvidence='https://creativecommons.org/publicdomain/zero/1.0/'
        zipSha256=(Get-FileHash (Join-Path $Output 'MedievalVillageMegaKit-Standard.zip') -Algorithm SHA256).Hash.ToLowerInvariant()
        fbxDirectory=$fbx
    }
    ambientcg=@{
        assets=$ambientFiles
        source='https://ambientcg.com/'
        license='CC0-1.0'
        licenseEvidence='https://docs.ambientcg.com/license/'
        manifest=Join-Path $textures 'manifest.json'
    }
} | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $Output 'sources.json') -Encoding utf8
Write-Output "MASKYR_RENAISSANCE_KIT=$fbx"
Write-Output "MASKYR_DISTRICT_CC0_MANIFEST=$textures\manifest.json"
