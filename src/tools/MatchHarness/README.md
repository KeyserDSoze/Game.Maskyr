# Local transport harness

Separate .NET 10 development-only process, bound to 127.0.0.1:8090. This is not the production Unity dedicated server. It links the exact portable Unity Rules sources; flat test arena, 30 Hz tick, 10 Hz uniform snapshots over WebSocket/TCP. The control plane is called once per admission, not per tick.

Run the identity Compose stack with MASKYR_MATCH_SERVER_KEY set to 32 random bytes encoded as 64 hex characters. Set the same value as MatchServer__Key for this process, ASPNETCORE_ENVIRONMENT=Development, and Harness__Api=http://127.0.0.1:8080 (override the port if necessary). dotnet run --project src/tools/MatchHarness. Keep the key out of Git, logs and game clients. The process refuses non-development startup and does not listen on external interfaces. No UDP, TLS or production deployment support.

WebSocket ws://127.0.0.1:8090/match/{matchId}. First text JSON { "version":1,"ticket":"<opaque>" }. Send only { "version":1,"sequence":1,"x":0,"z":1,"strike":false }. Ticket validated through control plane; connection owns assigned slot. Four admitted connections start the arena; one disconnect aborts the room, no reconnect yet. Public entities share fields; own private state only. Bounded incoming frames, message rate, socket count, room count and outgoing latest-frame channel. Terminal rooms retained until lease expiry. No persistent XP or result submission, no actual Unity physics. See docs/multiplayer-foundation.md.

Convenience scripts: scripts/multiplayer.sh or multiplayer.ps1 start. The `--probe` path reads a local match UUID and four opaque tickets through stdin and validates four native sockets; it is only a smoke client. scripts/smoke-identity.sh prepares a disposable real OIDC/database stack and runs it. The harness never submits XP.

The terminal practice closure worker asynchronously releases the assigned roster, with lease expiry as fallback. It cannot call ranked settlement. See ADR 0015.

## Ranked control-plane adapter (not activated)
The ranked machine client is separate from the practice client. For local-only experiments, explicitly set `RankedWorker__Enabled=true` on the Development API and configure a distinct random 32-byte hex `RankedWorker__Key` on API and trusted harness process. The adapter uses `Harness__Api` (loopback only), never redirects, and does not send the key to Unity. Do not expose this port or store tokens in source/logs. Public sockets remain practice-only; no ranked CLI or production deployment is enabled.
