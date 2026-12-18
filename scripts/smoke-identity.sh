#!/usr/bin/env bash
# Independent test stack; never removes normal developer volumes.
set -euo pipefail
cd -- "$(dirname -- "${BASH_SOURCE[0]}")"
export MASKYR_DB_PORT="${MASKYR_SMOKE_IDENTITY_DB_PORT:-25432}"
export MASKYR_API_PORT="${MASKYR_SMOKE_IDENTITY_API_PORT:-28080}"
export MASKYR_IDENTITY_PORT="${MASKYR_SMOKE_IDENTITY_PORT:-28081}"
export MASKYR_DB_PASSWORD="smoke-identity-${RANDOM}-${RANDOM}"
export MASKYR_IDENTITY_DB_PASSWORD="smoke-id-db-${RANDOM}-${RANDOM}"
export MASKYR_IDENTITY_AUTHORITY=""
export MASKYR_IDENTITY_AUDIENCE=""
export MASKYR_MATCH_SERVER_KEY="$(python3 -c 'import secrets; print(secrets.token_hex(32))')"
export Harness__Port="${MASKYR_SMOKE_HARNESS_PORT:-28090}"
export Harness__Crowd=24
# Flat by default; opt in to an explicitly built worker.
export Harness__SceneExecutable="${MASKYR_SMOKE_SCENE_EXECUTABLE:-}"
harness_pid=""
harness_log=""
project="maskyr-identity-smoke-$$-${RANDOM}"
compose=(docker compose -p "$project" -f compose.yaml -f compose.identity.yaml)
cleanup() {
  local result=$?
  trap - EXIT
  if [[ -n "$harness_pid" ]]; then kill "$harness_pid" 2>/dev/null || true; wait "$harness_pid" 2>/dev/null || true; fi
  if [[ -n "$harness_log" ]]; then if (( result != 0 )); then tail -80 "$harness_log" || true; fi; rm -f "$harness_log"; fi
  if (( result != 0 )); then "${compose[@]}" logs --tail=80 || true; fi
  "${compose[@]}" down -v --remove-orphans || true
  exit "$result"
}
trap cleanup EXIT
"${compose[@]}" up -d --build --wait --wait-timeout 240
python3 local-login.py --smoke

# Exercise the real control plane plus a separate native WebSocket process.
# Build explicitly so standalone script use cannot test stale harness binaries.
dotnet build ../src/tools/MatchHarness/MatchHarness.csproj -c Release
export ASPNETCORE_ENVIRONMENT=Development
export MatchServer__Key="$MASKYR_MATCH_SERVER_KEY"
export Harness__Api="http://127.0.0.1:${MASKYR_API_PORT}"
harness_log="$(mktemp)"
dotnet ../src/tools/MatchHarness/bin/Release/net10.0/Game.Maskyr.MatchHarness.dll >"$harness_log" 2>&1 &
harness_pid=$!
ready=0
for ((attempt=1; attempt<=30; attempt++)); do
  if curl -fsS --max-time 2 "http://127.0.0.1:${Harness__Port}/health/live" >/dev/null 2>&1; then ready=1; break; fi
  if ! kill -0 "$harness_pid" 2>/dev/null; then break; fi
  sleep 1
done
[[ "$ready" == 1 ]] || { echo "Local harness failed readiness." >&2; exit 1; }
env -u MatchServer__Key -u MASKYR_MATCH_SERVER_KEY python3 smoke-multiplayer.py
