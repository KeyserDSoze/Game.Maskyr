# ADR 0055 — Bounded spatial footstep requests

Keep twelve reusable spatial AudioSources. Replace the growing pending list and full sort with a fixed twelve-request nearest-first buffer, ordered by squared listener distance, public entity ID and geometry/speed ties. Reject nonfinite or distant/invalid-speed requests, never interrupt already playing voices, clear pending state after flush/session cleanup. Use only visible common movement and public identity, no role or owner metadata. Preserve gain, cadence, sample variants, settings and public protocol. A request may be dropped under saturation. No measured audio quality or performance claim until native review.

See #64 #28 #25 #26 #30. Source regressions precede implementation; verification deferred.
