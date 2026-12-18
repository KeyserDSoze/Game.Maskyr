# ADR 0003 — Player identity and persistence

Status: implementation slice; CI verification pending.

A player is an internal UUID, associated with an exact OIDC issuer/subject pair, never with an email address. Store no email, name, access token or provider secret in this slice. PostgreSQL uniqueness and a transaction-scoped advisory lock serialize concurrent first sign-ins. Store creation time in UTC.

Accept signed JWT access tokens for a configured HTTPS OIDC authority and dedicated API audience; validate signature, issuer, audience, expiry and subject. Missing authority/keys fail closed. No client-supplied identity body, public development token endpoint, refresh flow or account linking yet. The initial bearer API is provider-neutral for JWT-compatible authorities; Google/Apple/etc. provider selection, OAuth authorization code/PKCE, token exchange for providers issuing opaque access tokens, revocation, secure sessions and Unity client remain separate work. Signed synthetic JWTs exist only inside automated tests.

Use versioned, transactional Npgsql SQL migrations rather than adding EF Core before the first persistence slice. Explicit one-shot migration command and Compose migration service; no automatic DDL on ordinary API start. A migration version is immutable after release. Revisit EF Core when aggregate persistence complexity warrants it. Local compose uses one development role; production provisioning must separate migration and runtime privileges.

The API endpoint POST /api/players/me derives identity solely from validated claims, returns internal id and createdAt, and is idempotent. Runtime DB outages are not authenticated successes. Initial production identity configuration must be reviewed before deployment. See #2, #13, #14, #11, #30.
