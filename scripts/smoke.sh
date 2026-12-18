#!/usr/bin/env bash
# Isolated Compose project; removes only the temporary smoke-test volume.
set -euo pipefail
cd -- "$(dirname -- "${BASH_SOURCE[0]}")"
export MASKYR_DB_PORT="${MASKYR_SMOKE_DB_PORT:-15432}"
export MASKYR_API_PORT="${MASKYR_SMOKE_API_PORT:-18080}"
export MASKYR_DB_PASSWORD="smoke-local-${RANDOM}-${RANDOM}"
# Do not inherit a developer external identity provider in isolated tests.
export MASKYR_IDENTITY_AUTHORITY=""
export MASKYR_IDENTITY_AUDIENCE=""
project="maskyr-smoke-$$-${RANDOM}"
compose=(docker compose -p "$project" -f compose.yaml)
cleanup() {
  local result=$?
  trap - EXIT
  if (( result != 0 )); then "${compose[@]}" logs --tail=80 || true; fi
  "${compose[@]}" down -v --remove-orphans || true
  exit "$result"
}
trap cleanup EXIT
url="http://127.0.0.1:${MASKYR_API_PORT}"
expect_status() {
  local endpoint="$1" expected="$2" actual
  for ((attempt=1; attempt<=20; attempt++)); do
    actual="$(curl -sS --max-time 8 -o /dev/null -w '%{http_code}' "$url$endpoint" 2>/dev/null || true)"
    if [[ "$actual" == "$expected" ]]; then
      printf '%s -> %s\n' "$endpoint" "$actual"
      return 0
    fi
    sleep 2
  done
  printf 'Expected %s for %s; got %s\n' "$expected" "$endpoint" "$actual" >&2
  return 1
}
"${compose[@]}" up -d --build --wait --wait-timeout 180
expect_status /health/live 200
expect_status /health/ready 200
unauthenticated="$(curl -sS --max-time 8 -X POST -o /dev/null -w '%{http_code}' "$url/api/players/me")"
[[ "$unauthenticated" == "401" ]] || { echo "Expected anonymous player request to return 401, got $unauthenticated" >&2; exit 1; }
export MASKYR_TEST_POSTGRES="Host=127.0.0.1;Port=${MASKYR_DB_PORT};Database=maskyr;Username=maskyr;Password=${MASKYR_DB_PASSWORD}"
dotnet test ../tests/backend/Applications.Tests/Applications.Tests.csproj -c Release --filter 'Category=Postgres' --logger 'trx;LogFilePrefix=postgres' --results-directory "$PWD/../TestResults/Postgres"
unset MASKYR_TEST_POSTGRES
"${compose[@]}" stop postgres
expect_status /health/ready 503
expect_status /health/live 200
"${compose[@]}" up -d --wait --wait-timeout 120 postgres
expect_status /health/ready 200
echo 'PostgreSQL outage and recovery smoke test passed.'
