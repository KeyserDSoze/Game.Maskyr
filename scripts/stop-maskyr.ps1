$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
& docker compose -f (Join-Path $root 'scripts/compose.yaml') -f (Join-Path $root 'scripts/compose.identity.yaml') -f (Join-Path $root 'scripts/compose.game.yaml') down
if($LASTEXITCODE -ne 0){throw 'Docker Compose shutdown failed'}
