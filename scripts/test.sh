#!/usr/bin/env bash
set -euo pipefail
cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."
dotnet test tests/backend/Domains.Tests/Domains.Tests.csproj -c Release --logger trx --results-directory "$PWD/TestResults/Domains"
dotnet test tests/backend/Applications.Tests/Applications.Tests.csproj -c Release --filter "Category!=Postgres" --logger trx --results-directory "$PWD/TestResults/Applications"
