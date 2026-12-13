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
project="maskyr-identity-smoke-$$-${RANDOM}"
compose=(docker compose -p "$project" -f compose.yaml -f compose.identity.yaml)
cleanup() {
  local result=$?
  trap - EXIT
  if (( result != 0 )); then "${compose[@]}" logs --tail=80 || true; fi
  "${compose[@]}" down -v --remove-orphans || true
  exit "$result"
}
trap cleanup EXIT
"${compose[@]}" up -d --build --wait --wait-timeout 240
python3 local-login.py --smoke
