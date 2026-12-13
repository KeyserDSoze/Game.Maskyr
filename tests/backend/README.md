# Backend tests

`Domains.Tests` tests exact issuer/subject validation and equality. `Applications.Tests` tests health, actual signed synthetic JWT validation, player profile idempotence and rejection without creating a player. Synthetic signing keys exist only in the test process. Fast tests use in-memory ports. `Category=Postgres` contains three real PostgreSQL persistence/migration/concurrency tests; run using scripts/smoke.sh with its isolated database. Fast tests: scripts/test.sh or scripts/test.ps1. CI runs both paths and stores TRX. No external provider or credentials needed.

Progression and local identity configuration have additional domain and application tests. `scripts/smoke-identity.sh` runs the real local Keycloak PKCE flow and API/database integration separately. See docs/progression.md.
