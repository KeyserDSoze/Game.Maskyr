#!/usr/bin/env bash
set -euo pipefail
cd -- "$(dirname -- "${BASH_SOURCE[0]}")"
compose=(docker compose -p maskyr-local-identity -f compose.yaml -f compose.identity.yaml)
case "${1:-}" in
  start) "${compose[@]}" up -d --build --wait --wait-timeout 240 ;;
  stop) "${compose[@]}" down ;;
  status) "${compose[@]}" ps ;;
  *) echo "Usage: bash scripts/identity.sh start|stop|status" >&2; exit 2 ;;
esac
