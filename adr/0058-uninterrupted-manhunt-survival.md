# ADR 0058 — Uninterrupted Manhunt survival intervals

Require the latest scheduled logical respawn time to be at or before the start of each completed 15-second runner interval. A runner eliminated during that interval cannot collect the existing +50 merely by being alive at its end. The checkpoint at halftime is owned by the preceding round, as before. Preserve catch-up and repeated-advance semantics, score values, strike/respawn rules and team winners. Other modes and ranked settlement are unchanged.

Logical life is still separate from successful physical respawn placement; a blocked spawn can remain hidden after its scheduled respawn. That is a known limitation requiring a separate authority policy, not covered by this refinement. Balance and native behavior remain provisional.

See #69 #18 #30. Source regressions authored first; verification deferred.

Follow-up #70 resolves the online limitation: explicit MatchSession placement confirmation is required after the delay, and survival eligibility starts at confirmation. Offline/default domain adapters retain automatic logical life. See ADR 0059.
