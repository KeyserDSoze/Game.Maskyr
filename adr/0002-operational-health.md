# ADR 0002 — Operational health and local API

Status: accepted for this implementation slice, verification pending.

Expose anonymous GET /health/live (process only) and GET /health/ready (authenticated PostgreSQL SELECT 1). Readiness returns 503 if storage is missing, unavailable or misconfigured; return status only, not exception messages. Register a replaceable database probe port; use Npgsql's pooled data source in infrastructure. Separate local DB password from connection-string syntax. No user endpoints or application authentication are added in this slice. Health endpoints are operational, not localized game UI.

Build the API with .NET 10 SDK and ASP.NET runtime Docker images; run as the built-in non-root application user. Compose binds API and DB only to loopback. Tests first specify the HTTP contract; a separate temporary Compose project verifies real DB outage and recovery without touching developer data. Backend CI builds, runs tests, checks for nonzero execution and runs the Docker smoke test. Unity CI and full stack remain pending. See #11, #12, #30.
