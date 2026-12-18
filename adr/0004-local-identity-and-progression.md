# ADR 0004 — Local identity and versioned progression rules

Status: implementation slice; CI verification pending.

Use Keycloak 26.8.2 as an opt-in Docker development OIDC provider. A public native client requires authorization code + S256 PKCE, with exact loopback callback. No password grant, implicit grant or production fake-token endpoint. The dev realm contains disposable test accounts and is not a production configuration. The API accepts local issuer only in Development, with a fixed internal metadata address and exact external loopback issuer; all external authorities still require HTTPS. The local overlay has its own Compose project and volumes. The real provider, browser flow and persistent sessions in Unity remain future work.

Reference: https://www.keycloak.org/server/hostname and https://www.keycloak.org/server/importExport.

Progression is a pure domain policy with a version, positive victory/defeat rewards (victory > defeat), strictly increasing cumulative XP thresholds, stable unlock IDs and validated starter content. The alpha-v1 application configuration proposes 100/40 XP, 10 levels and four character/eight skill IDs. These values and names are provisional, not balanced. A snapshot is computed from cumulative XP, with no mutable catalog state. No public client endpoint can grant XP. Persistent settlement, immutable reward ledger, policy migration/retention, authenticated match-server results, anti-farming and unlock UI are still pending. Before changing an active version, define historical reward and permanent unlock retention semantics.

See #2 #6 #11 #14 #21 #22 #30.
