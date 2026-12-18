param([Parameter(Mandatory=$true)][ValidateSet('start','stop','status')][string]$Action,[switch]$Ranked,[switch]$RankedReconnect)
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
        if($RankedReconnect -and !$Ranked){throw 'RankedReconnect requires Ranked.'}
        function New-Key {
            $bytes=New-Object byte[] 32
            $rng=[Security.Cryptography.RandomNumberGenerator]::Create()
            try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
            return [BitConverter]::ToString($bytes).Replace('-','')
        }
        $env:MASKYR_MATCH_SERVER_KEY=New-Key
        $env:MASKYR_RANKED_ENABLED=if($Ranked){'true'}else{'false'}
        $env:MASKYR_RANKED_RECONNECT_ENABLED=if($RankedReconnect){'true'}else{'false'}
        $env:MASKYR_RANKED_KEY=if($Ranked){New-Key}else{''}
        $env:RankedWorker__Enabled=$env:MASKYR_RANKED_ENABLED
        $env:RankedWorker__AutoDispatch=$env:MASKYR_RANKED_ENABLED
        $env:RankedWorker__ReconnectEnabled=$env:MASKYR_RANKED_RECONNECT_ENABLED
        $env:RankedWorker__Key=$env:MASKYR_RANKED_KEY
        try {
            docker @compose up -d --build --wait --wait-timeout 240
            if ($LASTEXITCODE -ne 0) { throw 'Local stack startup failed.' }
        $env:MatchServer__Key=$env:MASKYR_MATCH_SERVER_KEY
        $env:ASPNETCORE_ENVIRONMENT='Development'
        $api=if($env:MASKYR_API_PORT){$env:MASKYR_API_PORT}else{'8080'}
        $port=if($env:MASKYR_HARNESS_PORT){$env:MASKYR_HARNESS_PORT}else{'8090'}
        $env:Harness__Api="http://127.0.0.1:$api"
        $env:Harness__Port=$port
            dotnet run --project (Join-Path $PSScriptRoot '../src/tools/MatchHarness') --no-launch-profile
        }
        finally {
            Remove-Item Env:MatchServer__Key -ErrorAction SilentlyContinue
            Remove-Item Env:MASKYR_MATCH_SERVER_KEY -ErrorAction SilentlyContinue
            Remove-Item Env:MASKYR_RANKED_KEY,Env:RankedWorker__Key,Env:RankedWorker__Enabled,Env:RankedWorker__AutoDispatch,Env:RankedWorker__ReconnectEnabled,Env:MASKYR_RANKED_ENABLED,Env:MASKYR_RANKED_RECONNECT_ENABLED -ErrorAction SilentlyContinue
        }
    }
    'stop' { docker @compose down }
    'status' { docker @compose ps }
}
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
