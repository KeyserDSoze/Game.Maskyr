# Local development

Current slice: .NET 10 API + PostgreSQL 17 and a one-shot versioned schema migration in Docker Compose. Docker Desktop/Engine and Compose v2 required; An optional local Keycloak identity stack is available; Unity editor/client and headless server are not implemented yet.

From repository root (Linux/macOS):
```sh
bash scripts/start.sh
curl -f http://localhost:8080/health/live
curl -f http://localhost:8080/health/ready
bash scripts/status.sh
bash scripts/stop.sh
```

Windows: `./scripts/start.ps1`, `Invoke-WebRequest http://localhost:8080/health/ready`, `./scripts/status.ps1`, `./scripts/stop.ps1`. Data persists on stop. Both published ports bind to loopback. Default PostgreSQL port 5432, API 8080. Override MASKYR_DB_PASSWORD, MASKYR_DB_PORT, MASKYR_API_PORT consistently using environment variables. Default password is development-only; changing it on an existing volume requires updating the actual PostgreSQL role password. Never use development defaults in production.

Backend automated HTTP tests (requires .NET 10 SDK): `bash scripts/test.sh` or `./scripts/test.ps1`. Results in TestResults/. The fast tests use synthetic signed JWTs and an injected test database probe/store. For real PostgreSQL persistence/concurrency and outage/recovery testing, run `bash scripts/smoke.sh` (Bash, curl, Docker and .NET 10 SDK). It uses a unique temporary Compose project and volume, with ports 15432 and 18080 by default; override MASKYR_SMOKE_DB_PORT and MASKYR_SMOKE_API_PORT if busy. It stops/restarts only its own database and removes only its own volume on exit. The explicitly tagged backend CI runs both test paths; ordinary main pushes run no Actions.

Without Docker, launch the API using `dotnet run --project src/backend/Applications` with ConnectionStrings__Maskyr and optional Postgres__Password set; choose the URL from startup logs. Without a configured database, liveness stays healthy and readiness returns 503.

Unity build/server, real social-provider integration, full gameplay and end-to-end stack remain tracked in #11, #12 and #30. No build/test execution was possible in the kickoff authoring environment; consult GitHub Actions for actual evidence.

## Identity and schema
Compose runs a migration service before starting the API. Re-run safely with `docker compose -f scripts/compose.yaml run --rm migrate` after the database starts. For a non-Docker setup: `dotnet run --project src/backend/Applications -- --migrate` with the database environment configured. Do not edit applied migration versions.

Set MASKYR_IDENTITY_AUTHORITY (HTTPS) and MASKYR_IDENTITY_AUDIENCE to validate JWT access tokens issued by a compatible OIDC authority. They are optional for health checks. With no configured provider, POST /api/players/me must return 401; no fake credentials or provider are exposed by default. Local OAuth/PKCE browser flow is available via the opt-in overlay below. Automated identity tests work offline with per-test synthetic signed tokens; never reuse these keys or trust the test issuer outside the test process.

## Game accounts
The game stack (`compose.game.yaml`) enables local accounts and seeds `user1` / `user1`. `node scripts/smoke-rooms.mjs` checks a room shared by two players (`--full-match` also reads both saved results back); `start-maskyr.ps1 -Lan` and `setup-maskyr-firewall.ps1 -Lan` open the server to the home network (ADR 0149). With the stack running, `node scripts/smoke-accounts.mjs` checks the test player, account creation and the link from a training match to the account; `--full-match` also plays the eight minutes and reads the saved result back. The identity stack enables local accounts too, without `user1`. See ADR 0148.

## Local identity (optional, development only)
Stop the normal local stack before starting the separate identity project; default API and database ports overlap. Linux/macOS: `bash scripts/identity.sh start`; Windows: `./scripts/identity.ps1 start`. Use the same command with `status` or `stop`. The identity project has its own Maskyr PostgreSQL volume and a separate internal PostgreSQL database for Keycloak. The old H2 volume is no longer mounted (not deleted automatically); existing disposable local realm users from H2 are not migrated. Override MASKYR_IDENTITY_DB_PASSWORD consistently if needed. Keycloak is bound only to 127.0.0.1:8081 by default; override MASKYR_IDENTITY_PORT consistently if needed. No cloud account or credentials are required. Initial image pulls require network access.

Test accounts are disposable fixtures, not production users: `player-one` / `Maskyr-Local-One-Only!`, `player-two` / `Maskyr-Local-Two-Only!`. Use `python3 scripts/local-login.py` (Windows: `py -3 scripts/local-login.py`) to sign in through the system browser and print only the internal player UUID. The callback binds to 127.0.0.1:8765; free that port before starting. Browser login uses code + S256 PKCE and state checking. There is no password grant or public fake-token API. API validation accepts the local issuer only in Development and with the opt-in configuration; external authorities still require HTTPS. Do not expose the dev realm or copy these test accounts into production. To run the isolated automated check: `bash scripts/smoke-identity.sh` (Docker, Python 3, Bash), using independent temporary ports/volumes and no external provider. Keycloak may need a short startup before discovery becomes available; the login script checks readiness.

## Local multiplayer preview
Use `bash scripts/multiplayer.sh start` or `./scripts/multiplayer.ps1 start` after stopping existing stacks with overlapping ports. Separate project maskyr-local-multiplayer, random server-only key, four disposable users, foreground loopback .NET transport harness. Ctrl+C then `stop` to shut down containers without deleting volumes. The real four-socket smoke runs in scripts/smoke-identity.sh after the Release solution build. See docs/multiplayer-foundation.md. Unity headless physics server is not yet implemented.

## Local ranked lease recovery
After migrations, an operator can run `docker compose -p maskyr-local-multiplayer -f scripts/compose.yaml -f scripts/compose.identity.yaml run --rm --no-deps api --reconcile-ranked 100` in the local Development stack. Only eligible expired scoped ranked runs are aborted, with a maximum of 100 per invocation (1–100 accepted). Output contains only the count. It does not award XP, close practice, modify completed results or repair partial ledgers. Repeat explicitly when a batch is full. No production scheduler is enabled.
