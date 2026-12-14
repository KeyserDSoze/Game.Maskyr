# ADR 0059 — Confirmed online respawn

MatchSession supports explicit physical placement confirmation, opt-in for authoritative online arenas only. Elimination records the minimum respawn time and awaiting-placement state. Pending actors remain logically dead; no survival reward, action or strike eligibility. Once the delay elapses, the owning world may place the hidden actor; only a successful placement followed by ConfirmRespawn at the current logical time restores life. Survival intervals start from confirmation rather than the earlier scheduled time. No confirmation after terminal, before due, for unknown or already live actor. Default domain/offline behavior remains automatic for compatibility.

No new public fields, score values, cooldown refunds or client authority. Native world placement, spawn fairness and full verification pending. See #70 #69 #17 #18 #30.

Follow-up #71: rank deduplicated preferred/authored spawn candidates by live smoke and capped visible-body clearance, keeping all candidates as fallback. Rotate ready-slot placement priority and delay failed retries by six ticks. World placement remains the only authority; no invulnerability or guaranteed safety.
