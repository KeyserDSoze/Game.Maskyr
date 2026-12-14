#!/usr/bin/env bash
# Separate developer project; never delete existing identity/backend volumes.
set -euo pipefail
cd -- "$(dirname -- "${BASH_SOURCE[0]}")"
compose=(docker compose -p maskyr-local-multiplayer -f compose.yaml -f compose.identity.yaml)
case "${1:-}" in
  start)
    export MASKYR_MATCH_SERVER_KEY="$(python3 -c 'import secrets; print(secrets.token_hex(32))')"
    "${compose[@]}" up -d --build --wait --wait-timeout 240
    export MatchServer__Key="$MASKYR_MATCH_SERVER_KEY"
    export ASPNETCORE_ENVIRONMENT=Development
    export Harness__Api="http://127.0.0.1:${MASKYR_API_PORT:-8080}"
    export Harness__Port="${MASKYR_HARNESS_PORT:-8090}"
    exec dotnet run --project ../src/tools/MatchHarness --no-launch-profile
    ;;
  stop) "${compose[@]}" down ;;
  status) "${compose[@]}" ps ;;
  *) echo "Usage: bash scripts/multiplayer.sh start|stop|status" >&2; exit 2 ;;
esac
