# ADR 0005 — Durable XP settlement and private progression

Status: implementation slice; CI verification pending.

Add migration 2 without editing migration 1. Store a nonnegative bigint XP projection on the player row, an append-only application ledger keyed by (match_id, player_id), and earned content IDs keyed by (player_id, kind, content_id). Each award is a single PostgreSQL transaction: lock the player row, look for a prior receipt, calculate from the server policy, update XP, insert receipt and persist earned unlocks. Same-result retries return the original historical receipt even if the current policy changed; conflicting outcome retries fail. Independent matches for one player serialize, while different players can progress concurrently. No SQL update/delete path for ledger entries is provided. Production privileges and administrative correction/retention policies remain future work.

Persist the original policy version and awarded XP. Preserve content IDs recorded at settlement when thresholds change, merging them with current-policy eligibility on reads. The current level derives from the active thresholds; a version change can change the displayed level. Starter content and newly eligible but not yet recorded content require a dedicated catalog migration before a live rebalance. Never reuse IDs; catalog retirement and grant migration need their own ADR.

Expose authenticated GET /api/players/me/progression. A missing player returns 404; establish a profile first via POST /api/players/me. No client-supplied player ID or XP is accepted. Settlement is an internal business port only, with no public HTTP endpoint. A trusted game-server match authority, roster/outcome verification, version pinning at match start, multi-player finalization and anti-farming are prerequisites to enabling real awards. This slice is per-player atomicity, not whole-match atomicity or production authentication of match submissions.

No player-facing UI strings are added; IDs are localization keys for the future en/it client.

See #6 #21 #22 #30.
