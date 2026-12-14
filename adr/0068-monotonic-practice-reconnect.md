# ADR 0068 — Monotonic practice reconnect grace

Use TimeProvider elapsed timestamps for relative retained practice disconnect grace, evaluated consistently at attach and tick. Keep absolute UTC admission and match lease checks, existing configuration and same-room ticket policies. The room accepts an injectable clock for deterministic independent UTC/monotonic tests, defaulting to TimeProvider.System. No wire or persistence change. Test sources committed first; execution deferred. See #80 #16 #33 #48 #30.
