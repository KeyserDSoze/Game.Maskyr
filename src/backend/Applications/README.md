# Applications

ASP.NET Core .NET 10 control plane entry point.

- GET /health/live — process health; independent of PostgreSQL.
- GET /health/ready — PostgreSQL authenticated connection and SELECT 1; returns 503 when unavailable.
- POST /api/players/me — authenticated, idempotent profile establishment; internal id and createdAt only. No identity fields accepted from the request body.

Configure ConnectionStrings__Maskyr and optionally Postgres__Password. Run the separate `--migrate` command before serving player requests (Compose does this automatically). Configure Identity__Authority (HTTPS OIDC) and Identity__Audience (dedicated API audience); absent keys/authority reject authentication. Optional local Keycloak OIDC is enabled only in Development via the explicit compose overlay; no default production credentials or public fake login endpoint. The browser test client lives in scripts/local-login.py. See ADR 0003.

The alpha-v1 progression policy is loaded from appsettings.json. Persistent per-player XP settlement is implemented as an internal port; no grant endpoint is exposed. GET /api/players/me/progression returns the authenticated player's current snapshot. Trusted match-server submission, matchmaking, social-provider adapters, session lifecycle and Unity login UI remain pending.
