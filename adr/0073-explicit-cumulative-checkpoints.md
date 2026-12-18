# ADR 0073 — Explicit cumulative verification checkpoints

Keep existing tag triggers and add separate main-only path triggers for backend and licensed Unity test markers. Only update markers on explicit user request, never on ordinary feature pushes or build-only checkpoints. This supports connected tooling without tag writes. Preserve complete suites, real test-result gates, artifacts and licensed runner requirements. Report each suite independently; no green claim before actual execution. See #85 #30 #49 #84.
