# ADR 0045 — Private rating history and lifetime standing

Extend the authenticated own-rating read model, not the settlement writer. History reuses the exact completed versioned scoped receipt visibility predicate. Order by durable played_after descending (not wall-clock timestamp); default 20, limit 1–50, exclusive positive beforePlayed cursor, one extra row to establish hasMore. Missing rows remain missing. No backfill or fabricated changes. Match UUID, close time and own rating values only.

The lifetime standing is a single SQL snapshot of own current elo-v1 rating, own peak (max of initial, current and recorded before/after), and aggregate placed population. Placement means at least ten rated matches. Position is null before placement; otherwise one plus the count of eligible players with strictly higher rating, with shared ties and gaps. No public leaderboard, other identities or other individual rating values. Rank is live, not a frozen season result. Current rating and history remain separate from XP and season points.

Unity profile extends the private rating page and adds a recent 20-entry scrollable history page, with EN/IT labels and strict wire bounds/order/cursor/rank checks. Older history is available through the API, not yet paged in the native UI. Optional read failures do not block admission. See #46 #47 #44 #27 #30.
