$ErrorActionPreference = 'Stop'
docker compose -f (Join-Path $PSScriptRoot 'compose.yaml') up -d --wait
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
