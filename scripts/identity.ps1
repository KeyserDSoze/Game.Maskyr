param([Parameter(Mandatory=$true)][ValidateSet('start','stop','status')][string]$Action)
$ErrorActionPreference = 'Stop'
$compose = @('compose','-p','maskyr-local-identity','-f',(Join-Path $PSScriptRoot 'compose.yaml'),'-f',(Join-Path $PSScriptRoot 'compose.identity.yaml'))
switch ($Action) {
    'start' { docker @compose up -d --build --wait --wait-timeout 240 }
    'stop' { docker @compose down }
    'status' { docker @compose ps }
}
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
