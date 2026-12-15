#!/usr/bin/env bash
# Separate developer project; never delete existing identity/backend volumes.
set -euo pipefail
cd -- "$(dirname -- "${BASH_SOURCE[0]}")"
compose=(docker compose -p maskyr-local-multiplayer -f compose.yaml -f compose.identity.yaml)
case "${1:-}" in
  start)
    reconnect="${MASKYR_RECONNECT_SECONDS:-0}"
    if [[ ! "$reconnect" =~ ^([0-9]|[12][0-9]|30)$ ]]; then echo "Reconnect grace must be 0–30 seconds." >&2; exit 2; fi
    export MASKYR_RECONNECT_ENABLED=false
    if (( reconnect > 0 )); then export MASKYR_RECONNECT_ENABLED=true; fi
    export Harness__ReconnectSeconds="$reconnect"
    export MASKYR_MATCH_SERVER_KEY="$(python3 -c 'import secrets; print(secrets.token_hex(32))')"
    export MASKYR_RANKED_ENABLED="${MASKYR_RANKED_ENABLED:-false}"
    export MASKYR_RANKED_RECONNECT_ENABLED="${MASKYR_RANKED_RECONNECT_ENABLED:-false}"
    if [[ ! "$MASKYR_RANKED_ENABLED" =~ ^(true|false)$ || ! "$MASKYR_RANKED_RECONNECT_ENABLED" =~ ^(true|false)$ ]]; then
      echo "Ranked flags must be true or false." >&2; exit 2
    fi
    if [[ "$MASKYR_RANKED_RECONNECT_ENABLED" == true && "$MASKYR_RANKED_ENABLED" != true ]]; then
      echo "Ranked reconnect requires ranked." >&2; exit 2
    fi
    export MASKYR_RANKED_KEY=""
    if [[ "$MASKYR_RANKED_ENABLED" == true ]]; then
      export MASKYR_RANKED_KEY="$(python3 -c 'import secrets; print(secrets.token_hex(32))')"
    fi
    export RankedWorker__Enabled="$MASKYR_RANKED_ENABLED"
    export RankedWorker__AutoDispatch="$MASKYR_RANKED_ENABLED"
    export RankedWorker__ReconnectEnabled="$MASKYR_RANKED_RECONNECT_ENABLED"
    export RankedWorker__Key="$MASKYR_RANKED_KEY"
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
