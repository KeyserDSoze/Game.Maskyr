# ADR 0014 — Local native-client network preview

Use a separate loopback-only .NET 10 WebSocket development harness until Unity headless physics integration exists. It uses exactly the portable Unity rules, 30 Hz fixed ticks and 10 Hz snapshots, no DB/HTTP inside ticks. Four consumed admissions start the room; disconnect aborts, no reconnect or XP. The first client message includes a scoped ticket; subsequent messages contain only sequenced intent. Limit message size/rate, connection/room counts and outgoing buffered frames. The harness is not a production server and cannot submit match results.

Unity desktop preview uses system browser authorization-code S256 PKCE, random state, fixed loopback callback, no redirect/proxy for API or token exchange, in-memory access token, queue heartbeat and one-time ticket. Native WebSocket client renders server snapshots using shared avatar presentation and interpolated positions. No prediction, physics, UDP, WebGL or production social login claim. Separate scene keeps offline Deathmatch and art study unchanged. Four local accounts are disposable test fixtures. Full process smoke uses actual Keycloak and PostgreSQL, native .NET sockets, no Unity license dependency; Unity execution remains a separate release gate.

See #3 #11 #13 #15 #16 #27 #30.
