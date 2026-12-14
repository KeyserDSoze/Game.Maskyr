param([Parameter(Mandatory=$true)][ValidateSet('start','stop','status')][string]$Action)
$ErrorActionPreference='Stop'
$compose=@('compose','-p','maskyr-local-multiplayer','-f',(Join-Path $PSScriptRoot 'compose.yaml'),'-f',(Join-Path $PSScriptRoot 'compose.identity.yaml'))
switch ($Action) {
    'start' {
        $reconnect=0
        if ($env:MASKYR_RECONNECT_SECONDS -and (-not [int]::TryParse($env:MASKYR_RECONNECT_SECONDS,[ref]$reconnect) -or $reconnect -lt 0 -or $reconnect -gt 30)) {
            throw 'Reconnect grace must be 0–30 seconds.'
        }
        $env:MASKYR_RECONNECT_ENABLED=if($reconnect -gt 0){'true'}else{'false'}
        $env:Harness__ReconnectSeconds=$reconnect.ToString()
        $bytes=New-Object byte[] 32
        $rng=[Security.Cryptography.RandomNumberGenerator]::Create()
        try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
        $env:MASKYR_MATCH_SERVER_KEY=[BitConverter]::ToString($bytes).Replace('-','')
        docker @compose up -d --build --wait --wait-timeout 240
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        $env:MatchServer__Key=$env:MASKYR_MATCH_SERVER_KEY
        $env:ASPNETCORE_ENVIRONMENT='Development'
        $api=if($env:MASKYR_API_PORT){$env:MASKYR_API_PORT}else{'8080'}
        $port=if($env:MASKYR_HARNESS_PORT){$env:MASKYR_HARNESS_PORT}else{'8090'}
        $env:Harness__Api="http://127.0.0.1:$api"
        $env:Harness__Port=$port
        try { dotnet run --project (Join-Path $PSScriptRoot '../src/tools/MatchHarness') --no-launch-profile }
        finally {
            Remove-Item Env:MatchServer__Key -ErrorAction SilentlyContinue
            Remove-Item Env:MASKYR_MATCH_SERVER_KEY -ErrorAction SilentlyContinue
        }
    }
    'stop' { docker @compose down }
    'status' { docker @compose ps }
}
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
