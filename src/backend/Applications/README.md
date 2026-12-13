# Applications

ASP.NET Core .NET 10 control plane entry point.

- GET /health/live — process health; independent of PostgreSQL.
- GET /health/ready — PostgreSQL authenticated connection and SELECT 1; returns 503 when unavailable.
- POST /api/players/me — authenticated, idempotent profile establishment; internal id and createdAt only. No identity fields accepted from the request body.

Configure ConnectionStrings__Maskyr and optionally Postgres__Password. Run the separate `--migrate` command before serving player requests (Compose does this automatically). Configure Identity__Authority (HTTPS OIDC) and Identity__Audience (dedicated API audience); absent keys/authority reject authentication. No default production credentials, public fake login endpoint or full OAuth/session flow. See ADR 0003.

Matchmaking, progression, social-provider adapters and Unity login UI remain pending.
