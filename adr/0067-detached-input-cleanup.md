# ADR 0067 — Detached input cleanup

Retained practice and ranked rooms cancel only the detached authenticated peer's pending intent under the existing room gate. Flat rules zero movement and queued actions without rewinding the accepted sequence or mutating resolved effects. Native bridge discards the unsent slot command without fabricating a sequence; already dispatched work remains governed by existing worker lifetime. No wire change, no invulnerability, no role metadata. Test sources committed first; build and full verification deferred. See #79 #16 #33 #48 #78 #30.
