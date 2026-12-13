# Quality and test strategy

Status: plan; no test execution claimed.

## TDD and evidence
For each behavior write a failing test, record failure, implement minimum change, record green, refactor and rerun. Keep issue acceptance criteria, actual commands, results, environment and commit IDs. No green claim without execution. A passing test run with zero tests is not evidence. Main-only workflow requires local verification before functional changes where possible; if unavailable, keep issue open and state blockers.

## Test matrix
- .NET: xUnit domain invariants, application use cases, HTTP contracts and integration using a real disposable PostgreSQL instance; fake local OIDC only in development/testing. Negative auth and authorization cases.
- Progression: positive win/loss XP and win > loss, thresholds, multiple levels, catalog unlocks, retries, concurrent duplicate settlement, rollback and forged result rejection.
- Unity: Unity Test Framework EditMode for pure C# rules, content validators and serialization; PlayMode for scenes, animation state transitions, movement, UI, camera, abilities, audio hooks and networking. Run with the pinned editor and properly licensed runner.
- Multiplayer: multiple clients and headless authoritative server; lobby, admission, reconnect, complete matches, packet loss/reordering/latency, score, role-data leakage and persistent settlement.
- Art/audio: screenshot baseline and perceptual tolerance per pinned renderer/hardware, asset validation, frame-time/CPU/GPU/RAM profiling, audio cue/subtitle smoke checks, manual visual and listening review. Automated tests cannot certify artistic quality.
- Localization: missing keys, fallback, plurals, text overflow, subtitles, Italian/English smoke paths. Accessibility: contrast, remapping, cues and subtitle readability.
- CI: .NET build/test and integration, Unity batchmode EditMode/PlayMode, artifacts, coverage and reports; scheduled load/visual jobs when configured. Establish baseline and ratchet coverage, target full coverage of critical domain behavior (not a misleading universal percentage). Report skipped tests explicitly.

Proposed acceptance targets: 60 FPS on agreed reference PC at agreed quality/resolution; 30 Hz server with p95 tick time within budget; benchmark 100/200/300 NPCs and 4/8 clients before fixing capacity. Targets are not measured results.
