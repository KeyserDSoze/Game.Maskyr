# Local development

Current slice: .NET 10 API + PostgreSQL 17 in Docker Compose. Docker Desktop/Engine and Compose v2 required; Unity editor/client and local identity provider/headless server are not implemented yet.

From repository root (Linux/macOS):
```sh
bash scripts/start.sh
curl -f http://localhost:8080/health/live
curl -f http://localhost:8080/health/ready
bash scripts/status.sh
bash scripts/stop.sh
```

Windows: `./scripts/start.ps1`, `Invoke-WebRequest http://localhost:8080/health/ready`, `./scripts/status.ps1`, `./scripts/stop.ps1`. Data persists on stop. Both published ports bind to loopback. Default PostgreSQL port 5432, API 8080. Override MASKYR_DB_PASSWORD, MASKYR_DB_PORT, MASKYR_API_PORT consistently using environment variables. Default password is development-only; changing it on an existing volume requires updating the actual PostgreSQL role password. Never use development defaults in production.

Backend automated HTTP tests (requires .NET 10 SDK): `bash scripts/test.sh` or `./scripts/test.ps1`. Results in TestResults/. The HTTP tests use an injected test database probe. For real PostgreSQL outage/recovery testing, run `bash scripts/smoke.sh` (Bash, curl, Docker). It uses a unique temporary Compose project and volume, with ports 15432 and 18080 by default; override MASKYR_SMOKE_DB_PORT and MASKYR_SMOKE_API_PORT if busy. It stops/restarts only its own database and removes only its own volume on exit. CI runs both test paths.

Without Docker, launch the API using `dotnet run --project src/backend/Applications` with ConnectionStrings__Maskyr and optional Postgres__Password set; choose the URL from startup logs. Without a configured database, liveness stays healthy and readiness returns 503.

Migrations, local identity provider, Unity build/server, full gameplay and end-to-end stack remain tracked in #11, #12 and #30. No build/test execution was possible in the kickoff authoring environment; consult GitHub Actions for actual evidence.
