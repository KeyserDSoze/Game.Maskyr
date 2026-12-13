# Applications

ASP.NET Core .NET 10 control plane entry point. The current slice exposes only operational probes:

- GET /health/live — process health; independent of PostgreSQL.
- GET /health/ready — PostgreSQL authenticated connection and SELECT 1; returns 503 when unavailable.

Configure ConnectionStrings__Maskyr and optionally Postgres__Password via environment or secret storage. No default production credentials. Compose provides development values. Health responses intentionally expose no detailed connection data. These are operational, not player-facing strings.

Identity, migrations, player endpoints, matchmaking and progression are not implemented yet.
