#!/usr/bin/env bash
set -euo pipefail
cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."
dotnet test Game.Maskyr.slnx -c Release --filter "Category!=Postgres" --logger trx --results-directory "$PWD/TestResults"
