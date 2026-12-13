$ErrorActionPreference = 'Stop'
docker compose -f (Join-Path $PSScriptRoot 'compose.yaml') ps
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
