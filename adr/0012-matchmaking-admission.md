# ADR 0012 — Durable alpha matchmaking and one-time admission

Implement one FIFO Deathmatch queue (four players), serialized through a PostgreSQL transaction advisory lock; queue heartbeat by POST join, expiry 90s, cancellation before assignment. Stable private match/slot assignment, two-minute admission window and 15-minute lease. No actual game server allocation yet. No player-selected roster, player ID, XP, or result route. GET can establish a profile just as POST players/me does.

Generate 256-bit opaque tickets on demand, store SHA-256 digest only, expire in at most 45s, rotate unconsumed tickets and consume exactly once in an atomic transaction. Internal admission requires an explicit 64-hex machine key, no default; HTTP only in Development, private HTTPS elsewhere. Single trusted server pool for alpha, not per-server registration or allocation. Do not expose machine key to Unity client. A consumed admission cannot be reissued; reconnect, abandonment/lease cleanup and server allocation remain pending. A match lease can block requeue until expiry. No result or XP settlement enabled by this increment. Version alpha-v1 pinned as provisional constant; bind configuration versions before live rollout. Queue and tickets are not used in simulation ticks.

See #3 #15 #16 #30.

Superseded in part by ADR 0015: current admission is Development-only practice; terminal closure releases roster, partial admission expiry releases abandoned matches; ranked settlement is separately internal.
