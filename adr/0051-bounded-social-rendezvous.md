# ADR 0051 — Bounded social rendezvous pairs

Assign a small number of deterministic initial pairs using existing civilian spawn ordinals. At most one pair per landmark, six pairs total and one pair per four civilians. Each member has a distinct clear adjacent anchor and a precomputed reverse distance map; normal world movement, congestion and smoke rules apply. Route search is bounded and group assignment is private. First arrival waits up to 60 ticks, second arrival may extend to 60 ticks after its arrival, never beyond tick 900. A blocked or smoke-affected visit cancels for both; expired/cancelled visits return to independent routines. No forced player/decoy movement, new public fields, score or XP changes. One startup visit per member, not continuous coordinated walking or a final social simulation. Behavioral tells and collision/performance must be evaluated in native playtests.

See #58 #8 #25 #26 #30; verification deferred.
