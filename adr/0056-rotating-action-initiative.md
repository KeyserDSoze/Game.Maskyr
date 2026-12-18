# ADR 0056 — Rotating authoritative action initiative

Keep the existing server-ordered roster, simulation clock and per-slot bounded input. The first slot for each action phase is (unsigned match seed modulo roster size + tick minus one modulo roster size) modulo roster size. Rotate through the roster once, with smoke/Silence before other ability casts, then due poison, then strike intents. Recheck alive and visibility; no mutual-hit trade rule. This avoids persistent low-slot action precedence without claiming latency or world-collision fairness. Movement remains ordered as before, public protocol and score values unchanged. No client-selected initiative. Practice and restricted ranked-preview share these rules.

See #66 #17 #20 #25 #30. Source regressions authored first; verification deferred.
