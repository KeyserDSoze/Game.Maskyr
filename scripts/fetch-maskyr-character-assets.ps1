param(
    [string]$Output=(Join-Path $PSScriptRoot '../art/local/characters')
)
# Downloads the free CC0 "Standard" Quaternius packs and the Mesh2Motion clips used for the Renaissance
# characters into ignored art/local/.
$ErrorActionPreference='Stop'
$Output=[IO.Path]::GetFullPath($Output)
New-Item $Output -ItemType Directory -Force | Out-Null
$packs=@(
    @{Slug='universal-base-characters';Upload=15861669;Zip='UniversalBaseCharacters-Standard.zip'},
    @{Slug='modular-character-outfits-fantasy';Upload=21360543;Zip='ModularOutfitsFantasy-Standard.zip'},
    @{Slug='universal-animation-library';Upload=17958403;Zip='UniversalAnimationLibrary-Standard.zip'},
    @{Slug='universal-animation-library-2';Upload=17958478;Zip='UniversalAnimationLibrary2-Standard.zip'}
)
$sources=@{}
foreach($pack in $packs){
    $zip=Join-Path $Output $pack.Zip
    if(!(Test-Path $zip)){
        $jar=Join-Path ([IO.Path]::GetTempPath()) ("maskyr-itch-"+[Guid]::NewGuid()+".txt")
        try{
            $base="https://quaternius.itch.io/$($pack.Slug)"
            $page=(& curl.exe -sL -c $jar -b $jar $base) -join "`n"
            $csrf=[regex]::Match($page,'name="csrf_token" value="([^"]+)"').Groups[1].Value
            if(!$csrf){throw "Cannot resolve itch CSRF token for $($pack.Slug)"}
            $reply=& curl.exe -s -c $jar -b $jar -X POST "$base/file/$($pack.Upload)?source=view_game&as_props=1&after_download_lightbox=true" --data-urlencode "csrf_token=$csrf"
            $url=($reply | ConvertFrom-Json).url
            if(!$url){throw "Cannot resolve download URL for $($pack.Slug)"}
            & curl.exe -sL -o $zip $url
            if($LASTEXITCODE -ne 0 -or !(Test-Path $zip) -or (Get-Item $zip).Length -lt 1MB){throw "Download failed: $($pack.Slug)"}
        }finally{Remove-Item $jar -ErrorAction SilentlyContinue}
    }
    $directory=Join-Path $Output ([IO.Path]::GetFileNameWithoutExtension($pack.Zip))
    if(!(Test-Path $directory)){Expand-Archive $zip $directory -Force}
    $sources[$pack.Slug]=@{source="https://quaternius.itch.io/$($pack.Slug)";license='CC0-1.0';
        licenseEvidence='https://creativecommons.org/publicdomain/zero/1.0/';zipSha256=(Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()}
}
& python (Join-Path $PSScriptRoot 'mesh2motion.py') (Join-Path $Output 'Mesh2Motion')
if($LASTEXITCODE -ne 0){throw 'Mesh2Motion download failed'}
& python (Join-Path $PSScriptRoot 'prepare-renaissance-characters.py') --source $Output --output (Join-Path $Output 'textures')
if($LASTEXITCODE -ne 0){throw 'Character texture preparation failed'}
$sources | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $Output 'sources.json') -Encoding utf8
Write-Output "MASKYR_CHARACTER_SOURCE=$Output"
