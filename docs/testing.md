# Quality and test strategy

Status: initial backend tests and CI implemented; execution evidence is tracked in the workflow and issues. Unity and broader gameplay suites remain planned.

## TDD and evidence
For each behavior write a failing test, record failure, implement minimum change, record green, refactor and rerun. Keep issue acceptance criteria, actual commands, results, environment and commit IDs. No green claim without execution. A passing test run with zero tests is not evidence. Main-only workflow requires local verification before functional changes where possible; if unavailable, keep issue open and state blockers.

## Current executable test scope
`Applications.Tests` specifies five HTTP cases for liveness, readiness, redacted failure details and unknown routes. `scripts/test.sh` / `scripts/test.ps1` run the .NET tests; `scripts/smoke.sh` creates an isolated API/PostgreSQL stack, checks health, stops PostgreSQL, verifies HTTP 503 with live API, restarts storage and verifies recovery. The `Backend CI` workflow requires at least five executed test cases and uploads TRX reports. Test source was committed before implementation in `cab72ba`; neither a red nor a green execution is claimed from the authoring environment, which lacks the SDK and Docker. Both commits were advanced to main together to avoid leaving main at a knowingly incomplete test-only commit.

## Test matrix
- .NET: xUnit domain invariants, application use cases, HTTP contracts and integration using a real disposable PostgreSQL instance; fake local OIDC only in development/testing. Negative auth and authorization cases.
- Progression: positive win/loss XP and win > loss, thresholds, multiple levels, catalog unlocks, retries, concurrent duplicate settlement, rollback and forged result rejection.
- Unity: Unity Test Framework EditMode for pure C# rules, content validators and serialization; PlayMode for scenes, animation state transitions, movement, UI, camera, abilities, audio hooks and networking. Run with the pinned editor and properly licensed runner.
- Multiplayer: multiple clients and headless authoritative server; lobby, admission, reconnect, complete matches, packet loss/reordering/latency, score, role-data leakage and persistent settlement.
- Art/audio: screenshot baseline and perceptual tolerance per pinned renderer/hardware, asset validation, frame-time/CPU/GPU/RAM profiling, audio cue/subtitle smoke checks, manual visual and listening review. Automated tests cannot certify artistic quality.
- Localization: missing keys, fallback, plurals, text overflow, subtitles, Italian/English smoke paths. Accessibility: contrast, remapping, cues and subtitle readability.
- CI: .NET build/test and integration, Unity batchmode EditMode/PlayMode, artifacts, coverage and reports; scheduled load/visual jobs when configured. Establish baseline and ratchet coverage, target full coverage of critical domain behavior (not a misleading universal percentage). Report skipped tests explicitly.

Proposed acceptance targets: 60 FPS on agreed reference PC at agreed quality/resolution; 30 Hz server with p95 tick time within budget; benchmark 100/200/300 NPCs and 4/8 clients before fixing capacity. Targets are not measured results.

## Identity increment
The previous foundation CI succeeded: https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49174514594. New test-first cases cover domain identity validation, case sensitivity, invalid JWT signature/issuer/audience/expiry/subject, anonymous rejection, idempotent identity and no email merging. Three real PostgreSQL cases cover repeatable migrations, persistence across store instances, concurrent creation and distinct issuer/case identities. Fast scripts exclude the explicit Postgres category; smoke executes it in a temporary Compose project. CI requires at least twenty fast test executions and three PostgreSQL test executions, uploads TRX, and verifies outage/recovery. New test execution is pending CI; no local red/green claim.

## Local identity and progression increment
Identity/persistence CI succeeded: https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49175116312. The previous vulnerability audit failure was fixed without disabling NuGet audit. New test-first cases cover strict local issuer/Development boundaries, external HTTPS configuration, progression threshold and overflow behavior, invalid rewards/definitions, starter unlocks and immutable policy inputs. A configuration test verifies actual alpha-v1 values. CI now expects at least 51 fast test cases and 3 PostgreSQL integration cases. The new isolated Keycloak smoke test exercises real authorization code + PKCE (including invalid verifier), two distinct synthetic players, stable UUID on repeat login and API rejection of an ID token. No real social account or token is used. New CI verification pending; no authoring-environment red/green execution claimed.

## Durable progression increment
Previous run 49175638979: 52 fast and 3 PostgreSQL test cases passed; Keycloak smoke failed during discovery startup. Retry handling was corrected separately. New tests specify authenticated private reads and no client reward route, real PostgreSQL persistence, concurrent replay and distinct-match settlement, conflicting outcomes, overflow, unknown identities and retention of recorded unlocks. CI gates require at least 53 fast and 10 PostgreSQL tests, plus both smoke scripts. Execution of the new tests is pending CI.

## Unity foundation increment
Run 49177071864 and subsequent run 49177711722 verified 53 fast and 10 PostgreSQL tests; the Keycloak smoke remains failing. Latest logs report cookie_not_found during local browser-form emulation. The local-only Python helper now allows Secure cookies to be sent to its exact configured HTTP loopback origin, without changing production/API token validation. Regression test added; CI verification pending. Root cause is a hypothesis pending smoke evidence.

Unity test source precedes runtime implementation. Nine EditMode and one PlayMode test are authored. Run scripts/unity-test.sh or scripts/unity-test.ps1 with UNITY_EDITOR set to a licensed 6000.0.62f1 editor. Missing/failed/skipped tests fail the scripts. Unity has not been imported or executed in the authoring environment; no Unity CI success claimed.

## Crowd increment
Backend run 49178175865 succeeded including Keycloak PKCE smoke and all 63 xUnit cases. Unity crowd tests were authored before implementation, adding 11 EditMode and one PlayMode case; 20 EditMode and 2 PlayMode total. Local scripts remove stale XML before each run and require the new minimum counts. Unity execution remains pending a licensed editor. No benchmark or visual quality claims.

## Portable game rules increment
Run 49179557226 succeeded. Added 12 xUnit cases compiling the same C# rule files used by Unity, raising fast test minimum to 65, plus two Unity EditMode smoke cases (22 EditMode + 2 PlayMode total). New execution pending CI; Unity remains unverified.

## Offline Deathmatch increment
Run 49180870692 succeeded (75 .NET cases). Added five xUnit selection cases and two Unity PlayMode cases; minimum fast .NET 70 + 10 PostgreSQL, Unity 22 EditMode + 4 PlayMode. Same shared selection code compiled by .NET tests. Unity import/execution and complete gameplay verification remain pending. Test source commit precedes implementation; red execution not verified.

## Art study increment
Run 49182105090 succeeded (80 .NET cases). Added 11 xUnit arch profile/audio generation cases and two Unity EditMode plus one PlayMode test. CI minimum 81 fast + 10 PostgreSQL, Unity minimum 24 EditMode + 5 PlayMode. Unity scene generation, screenshots, HDRP and audio listening not executed in authoring environment. Test source precedes implementation; red execution not verified.

## Avatar increment
Run 49182765284 succeeded (91 .NET cases). Added eight xUnit catalog/gait cases and one Unity PlayMode case for shared appearance, collider parity and death/respawn. Gates: 89 fast + 10 PostgreSQL; 24 EditMode + 6 PlayMode. Tests authored before implementation, red execution not verified. Unity import, animation review, rendering and performance remain pending.

## Extended multiplayer increment
Run 49238663493 succeeded (99 .NET cases). Added 18 fast cases (5 HTTP, 6 arena, 2 WebSocket TestServer, 5 interpolation), 3 PostgreSQL matchmaking cases and 2 Unity EditMode cases. Gates: 107 fast + 13 Postgres, 26 EditMode + 6 PlayMode. Initial builds 49249970505, 49250294194 and 49250832485 failed xUnit2031; corrected assertion without suppressing analyzer in 2bf3357, run 49251089649 succeeded (102 fast + 13 Postgres, including four TestServer sockets). The process-level smoke now covers actual OIDC users -> queue -> tickets -> four native WebSockets, replay rejection, movement and abort without XP; new CI verification pending. Unity native client/import, scene and physics server not executed. No complete TDD red/green claim for Unity.

## Practice lifecycle and ranked settlement
Added five real PostgreSQL cases for practice closure, exact-roster atomic ranked settlement, replay, version/practice rejection, ties and rollback; one additional HTTP auth case. Gates 108 fast + 18 PostgreSQL. Process smoke checks aborted practice releases roster and preserves XP. Ranked fixtures are synthetic direct DB allocation, no public ranked ingress. Actual new execution pending CI.

Two more PostgreSQL cases cover incomplete admitted roster and preexisting partial ledger rejection; overflow fixture now forces the failing player to be last in lock order. Migration 5 strengthens exact roster FK and non-draw total constraints without altering prior migrations. Gates 108 fast + 20 PostgreSQL (128 .NET), Unity 26 EditMode + 6 PlayMode (32). Added manual licensed Unity verification workflow and desktop build script; no runner configured/verification claimed. Earlier full process run 49251988826 completed green, including four real OIDC users and native sockets. Latest changes pending CI.

Latest run 49253370611 passed 108 fast + 20 PostgreSQL (128) but failed the final native socket smoke: intermittent reset before the remaining peer received the aborted terminal frame. Changed socket lifecycle to flush terminal snapshot, send close output and allow bounded close acknowledgement before canceling pending receive; both TestServer and native probe now assert the terminal snapshot is followed by a close frame. New verification pending. Identity smoke explicitly rebuilds the harness to avoid stale local binaries.

## Scene worker and navigation
Run 49256275791 passed 117 fast + 20 PostgreSQL tests and native flat-process smoke. Added four grid/initial spawn cases, one Unity wire case, dedicated build scripts and client map/effect adapter. Gates 121 fast + 20 PostgreSQL; 27 EditMode + 7 PlayMode. Native Unity worker not built or executed. See ADR 0018.

## Extended skill and profile increment
Run 49258581008 passed 121 fast + 20 PostgreSQL tests, and run 49259399412 passed 127 fast + 20 PostgreSQL, including all prior native smoke. Added four fast loadout cases and two PostgreSQL cases; gates 131 fast + 22 PostgreSQL (153 total), Unity 29 EditMode + 7 PlayMode (36). Real process smoke now saves and rejects loadouts through authenticated API and verifies ownerless smoke/private cooldown through two actual sockets. Optional dedicated process smoke uses MASKYR_SMOKE_SCENE_EXECUTABLE. New benchmark CLI and manual licensed workflow exercise 100/200/300 NPCs after the real server build. All Unity and benchmark execution pending; see docs/crowd-benchmark.md. Test source precedes domain and persistence implementations; not a verified full Red-Green cycle.

Added three positive regression cases: private reveal expiry, delayed correct poison and delayed wrong-rival penalty. Poison and normal strike share role-neutral geometry selection; Blink keeps the physical position even on a sub-threshold movement. Gates 134 fast + 22 PostgreSQL (156 total). New execution pending.

## Network visual presentation increment
Prior run 49260737713 passed 134 fast + 22 PostgreSQL and full four-user socket smoke. Added seven portable surface-relief cases (periodic channels, normals and mortar), three articulated gait cases, six audio/cadence cases and two smoke/preferences cases; final gate 152 fast + 22 PostgreSQL (174 .NET). Runs 49262572976 and 49264106432 completed successfully through the material and audio increments. Unity PlayMode sources add map switching, camera obstruction, bounded footstep pool and smoke particles (29 EditMode + 11 PlayMode). Editor art audit and fixed camera review scene with manual capture are prepared. Native graphics/editor/audio execution still pending. Test-first source commits precede portable implementations, not a fully verified Red-Green cycle. See docs/visual-review.md.

Run 49264639285 passed 152 fast + 22 PostgreSQL (174 actual .NET tests), including full four-user real process smoke. Added three Unity EditMode cases for rejecting unknown map IDs and bounding entity/smoke population and malformed spatial fields before presentation. Unity gates now 32 EditMode + 11 PlayMode (43), not executed. Art audit deletes any previous log before validation.

## Practice mode and history increment
Run 49270425760 passed 160 fast + 24 PostgreSQL cases including three parameterized four-socket TestServer modes. Earlier 49269820759 failed after a fixture generated different expiration per admitted slot; corrected with a fixed match lease and restored mode cases. Run 49270783480 failed compile due to incomplete closure-client signature update; corrected closure interfaces/callback and mode-preserving heartbeat. Latest authored gates 164 fast + 26 PostgreSQL, 34 EditMode + 11 PlayMode. Native process smoke now exercises all three modes, private recent history and no XP; verification pending for latest commits.

Run 49271160516 completed successfully: 164 fast + 26 PostgreSQL = 190 tests and real OIDC, loadout, queue, three modes with four native sockets each, private history, smoke and unchanged XP. Added ranked pre-admission loadout pinning case and three civilian routine cases. Final authored gates 167 fast + 27 PostgreSQL = 194; Unity 34 EditMode + 11 PlayMode = 45 not executed. See ADRs 0023–0027.

## Manhunt, lifetime stats and invite lobby increment
Run 49271970858 fully green (194 .NET, three native socket modes). Manhunt adds six portable team/round cases, two outcome cases, fourth four-socket TestServer case and PostgreSQL team-result integration. Run 49274442211 failed compilation due to namespace qualification in a conformance test; fixed 2187664. Run 49274801005 green (176 fast + 28 PostgreSQL = 204, four native socket modes). Private per-mode statistics adds one HTTP and one PostgreSQL case; run 49275156386 green (177+29=206, four native modes). Private lobby adds five auth and two PostgreSQL cases; native smoke now uses a real invite lobby for Manhunt, verifies stats/history and no XP. Latest authored gates 182 fast + 31 PostgreSQL = 213 .NET; Unity 37 EditMode + 11 PlayMode = 48 not executed. See ADR 0028/0029. Actual Unity worker/native build, full eight-minute playtest and visual review pending.

## Scoped ranked runs, restricted loadouts, reconnect and seasons
Run 49276383982 fully green (213 .NET). Run 49278247824 green (182+33=215), scoped ranked credential/start/abort/settlement. Runs 49278679623 and 49279250762 failed compile due to old worker startup call; corrected in 0a49825. Run 49279554826 green (187+34=221), restricted loadouts including unequipped Blink, scoped resume tickets and same-room WebSocket reconnect. Four-mode real process smoke remains default immediate-abort; reconnect test uses TestServer plus real PostgreSQL ticket integration, not real native Unity. Added season boundary/standing integration and authenticated season route case; authored gates 188 fast +35 PostgreSQL=223. Unity 39 EditMode +11 PlayMode=50 authored, not executed. Season CLI and client/token refresh not yet native-tested. See ADRs 0030–0033.

## Competitive profile input hardening
Added ten portable standings cases (including overflow, invalid keys and absent rank) and two Unity EditMode cases for invalid wire totals, season windows and bilingual unranked/participant labels. Validation runs before rendering the private season data; zero completed matches and no active season remain distinct. Test sources precede implementation in Git history. Execution pending; no verified Red/Green cycle claimed.

## Competitive season archive
Added two HTTP authorization cases, extended the existing real PostgreSQL season fixture with a second scoped run across consecutive seasons, and added two Unity EditMode cases for bounded unique ordered historical views and localization. Source tests precede implementation; actual execution and native review pending. See #35.

## Ranked recovery and practice isolation
Two real PostgreSQL regression cases cover admission and lease cutoffs, bounded/idempotent reconciliation, ticket clearing, private aborted history, busy isolation, completed replay and preservation of practice/legacy/partial ledger rows. One Unity EditMode source checks generic busy wire and EN/IT label. Tests precede implementation in Git history; execution pending (#36).

## Local ranked worker bridge
Run 49282721660 completed successfully for the previous recovery increment. New test-first HTTP cases cover disabled/production absence, practice-key rejection on all six routes, and scoped endpoint contract; a frame case covers restricted pins, terminal tick, winner and mask validation. These are HTTP tests with fake ports, not a native timed ranked match or PostgreSQL HTTP end-to-end. Execution pending (#37).

Additional regression sources exercise the complete opt-in HTTP flow with the real PostgreSQL allocator/admission/start/settlement ports and a controlled clock, including ticket replay, too-early/wrong-proof settlement, durable 100/40 XP, idempotent finish and rejected post-completion abort. A separate flat portable arena executes the full logical tick count and projects its actual terminal frame; no fabricated result in that test. This is not a real-time or native Unity match. Terminal projection now also requires unique public entity IDs and all four private IDs present. Execution pending.

## Ranked room orchestration
Previous CI 49284480993 failed compilation on two xUnit2031 assertions; corrected in d414de9 without weakening analyzers. New test-first room cases cover delayed start/settlement acknowledgement, monotonic minimum elapsed time, pin rejection, duplicate admission, disconnect abort, ambiguous settlement without abort, and separate opt-in four-socket admission with private masks. The deterministic unit simulation advances directly to a terminal frame to test orchestration, not gameplay. The socket case uses a flat real arena and fake control-plane port, not a native timed four-player match. Execution pending (#38).

Ranked room CI 49294006046 failed build on namespace resolution (CS0234); corrected with explicit global namespace, without changing analyzer policy. Additional regression sources check a transient settlement retry with the identical frame, durable acknowledgement observed at expiry, startup appearance validation and missing opt-in routes. Previous analyzer correction CI 49293218224 completed successfully.

The ranked operator status/abort regression additionally verifies redacted status, admission/connection counts, idempotent abort and refusal after terminal capture. For a real local four-client run, enable the ranked bridge on both API and harness, allocate four existing idle disposable players using the harness operator route, issue all four tickets, connect the four ranked sockets within the admission window, and monitor operator status. Exercise one early disconnect (aborted, no XP), then allocate a new roster/run and complete a full 480-second session (settling then finished only after durable acknowledgement). Check private match history and standings for the actual outcome; an unconfirmed result requires history/reconciliation, not an operator abort. Keep the dedicated key and tickets out of logs. Native build, genuine timed run and client experience remain pending.

## Local ranked client and receipt contracts
Previous orchestration run 49294519411 completed successfully. New PostgreSQL invitation regression checks wrong owner/match/token, rotation, read-only replay, consumption and expiry; exact result reads check other-player and absent match isolation and persisted XP. HTTP cases check missing opt-in/identity and exact receipt authentication. Unity EditMode sources check strict invitation format, ranked-only terminal states and receipt identity/outcome/XP invariants. Native UI and timed four-client ranked validation remain pending (#39).

Additional authenticated HTTP test uses two synthetic signed JWT subjects and verifies query/body playerId overrides cannot access another player's invitation or exact receipt; no mutation route exists. Additional Unity cases cover stable private identity and equipped mask, non-regressing time, frozen terminal score and EN/IT result labels. Client tolerates bounded receipt/profile transport failures without fabricating XP or changing a valid receipt into an error. Native Unity execution pending.

## Ranked allocation exposure and candidate selection
Previous ranked client CI 49297073064 completed successfully (backend and smoke gates; not native Unity). Test-first domain sources verify deterministic ordered backtracking and bounded pools; PostgreSQL sources cover unordered pair limit, aborted grants, concurrent allocation, direct grant issuance guard, exact expiry boundary, per-player limit and skipping busy/unknown/capped candidates. HTTP tests cover machine-key isolation, bad pool rejection and selected roster; harness test checks no run proof/loadouts in operator response. New CI pending (#40). No native timed playtest or measured production fairness.

## Local ranked intent queue
Allocation guard/candidate selection run 49298591643 completed successfully. New PostgreSQL regression sources cover FIFO refresh, exact lease expiry, ranked/practice exclusion, cancellation after allocation, concurrent claims and selected-intent cleanup by manual allocation. HTTP JWT ownership and machine-key route tests, operator response redaction and Unity queue wire tests added. Native UI heartbeat/controls and timed four-client ranked run still pending (#41).

## Ready-gated ranked delivery
Queue increment CI 49299699034 completed successfully. New test-first PostgreSQL sources cover manual exclusion, wrong scoped proof, readiness replay, concurrent own claims, nonmember/consumed/expired/revoked denial, replacement at ticket expiry and no XP. HTTP tests cover machine-key isolation, ready proof and signed JWT ownership; harness tests cover queued readiness and failed acknowledgement abort. Unity wire validation rejects malformed or expired/overlong tickets; native client and timed match still pending (#42).

Additional hosted dispatcher regression verifies explicit enablement and that the room is visible in the directory before its readiness acknowledgement, with a bounded wait for the real local dispatch loop. The absence/authorization matrix also includes own ticket delivery. No native real-time match is asserted.

## Managed match XP boundary
Test-first PostgreSQL sources verify managed practice/unscoped/scoped/completed IDs cannot use the legacy per-player XP writer, while standalone legacy replay and whole-roster replay still work. Explicit SQL fixtures inject partial ledger and draw result rows to test denial of grant/start/abort/reconcile; no production writer is used to construct corruption. New CI pending (#43).

## Versioned ranked rating
Previous managed XP boundary CI 49301633522 completed successfully. New domain cases cover equal ratings, ties, upset, bounds, order independence and tiers. PostgreSQL cases cover scoped version pin, four private changes, concurrent replay, early rejection, draws, abort, legacy and unversioned runs. HTTP JWT ownership and Unity wire validation added. Native profile/result review and competitive calibration remain pending (#44).

## Rating-balanced queue
Test-first domain cases cover exact wait boundaries, maximum spread, all-selected wait, exposure-cap precedence and deterministic skip/order. PostgreSQL cases seed controlled current ratings and exercise incompatible candidate skipping, renewal and expansion at 60 seconds, and manual allocation compatibility. No production calibration or native timed playtest yet (#45).

Rating transaction regression deliberately forces a played-counter overflow after XP/result writes and verifies rollback of all changes. A deleted historical rating receipt on a completed rated match causes settlement replay to fail closed without modifying XP or current rating. These are isolated corruption fixtures, not a repair mechanism.

## Rating history and private standing
Previous final rating/rollback CI 49304321991 completed successfully. New PostgreSQL regression plays eleven logical completed scoped matches across exposure windows and checks placement, shared ranks, peak, newest-first pagination, cursor boundaries, abort and nonmember exclusion. HTTP JWT tests verify authentication, identity overrides and bounded query arguments; Unity EditMode validates history order/cursor, duplicate match rejection and standing invariants. Native UI review remains pending (#46 #47).

## Ranked reconnect
Rating archive/standing CI 49309466789 completed successfully. New PostgreSQL cases cover pre-start rejection, wrong scope/membership, concurrent ticket claim/consume, immutable original pin, exact expiry, no reopen and abort cleanup. Room tests cover continued ticking, stale peer rejection, same slot, second disconnect, deadline and terminal settlement. Signed JWT/opt-in HTTP tests and Unity ticket wire validation added. Native same-process disconnect and timed four-client ranked playtest remain pending (#48).

The local WebSocket transport regression now also exercises opt-in reconnect against a fake scoped control plane: four connected sockets, original ticket rejection after detach, resumed private entity and equipped mask unchanged, second disconnect aborts. This is a transport test, not a Unity or real PostgreSQL-to-socket reconnect playtest.

## On-demand GitHub Actions

Ordinary feature pushes to main, pull requests, schedules and ordinary manual dispatch do not start workflows. Since #84, each development session ends with an explicit build-only checkpoint (unique `build-*` tag or a dedicated `.github/build-checkpoint.txt` change on main). Full suites remain explicit opt-in (#49, ADR 0047); #85 adds separate main-only test checkpoint marker paths for tools without tag creation. The following explicit tag pushes are configured:

| Tag pattern | Backend CI | Licensed Unity verification |
| --- | --- | --- |
| `build-*` | compilation only; no tests | no |
| `test-backend-*` | yes | no |
| `test-unity-*` | no | yes |
| `test-all-*` | yes | yes |

Select a tested or test-ready commit on main. For example, from an up-to-date main checkout:

```bash
git switch main
git pull --ff-only
git tag test-backend-001
git push origin refs/tags/test-backend-001
```

Use a fresh unique tag per checkpoint. Do not move or reuse tags, push all tags indiscriminately, or create a test tag automatically while developing. The tag selects the exact commit and its workflow definition; old revisions may contain the old trigger policy. All existing test commands, execution-count gates, reports, Docker/OIDC smoke and Unity licensed runner requirements remain intact. Unity tags require an available trusted self-hosted `unity-maskyr` runner and configured licensed editor; request backend-only verification when Unity is unavailable. Continue writing tests before implementation, run local checks where possible, and keep acceptance pending until actual evidence is recorded. No CI run is expected for ordinary development commits. The last pre-change reconnect run 49311405100 completed successfully; native Unity remains unverified.

### Build-only checkpoints (#50)
Use `git tag build-001` and `git push origin refs/tags/build-001` on the selected main revision to restore and build the complete .NET solution in Release, including test assemblies. No test execution, Docker, OIDC, Unity or artifact-producing smoke jobs. Warnings-as-errors and dependency restore checks remain enabled. `build-*` never triggers either full suite. End every development session with a build-only checkpoint and record its actual result. For tag-limited tooling, commit a unique marker value to `.github/build-checkpoint.txt` on main: only Build only listens to that path; normal feature pushes still trigger nothing. Accumulate many features before requesting full validation; build evidence is not acceptance evidence. The licensed Unity editor/compiler is not covered by this .NET build.

## Deferred crowd journey checks
Test-first portable navigation sources cover all 300 seeded spawn cells against every landmark, strict progress on clear adjacent edges, invalid index/unreachable rejection, independent route/dwell streams and blocked-edge replanning. Full suites remain deferred under the explicit tag policy (#51 #50); no red/green execution or native performance claim.

Deferred congestion regression sources check visible-position counting independent of identity/appearance, hidden body exclusion, pace bounds and gradual recovery, least-congested equal-progress route choice, deterministic 300-agent snapshots and public schema privacy. No suite or benchmark executed (#52).

Deferred social feedback cases cover public-only distance/pace/appearance boundaries, hidden/missing own entity, input permutation, duplicate IDs and invalid values. No score or server protocol changes; Unity native review and full tests pending (#53).

Deferred routine style source tests exercise seeded reproducibility, all three styles, style-specific pace/dwell bounds and landmark probabilities, alongside existing independent route and congestion checks. No execution (#54).

Deferred smoke route cases exercise live crossing avoidance, adjacent-only geometry, lower exposure from inside the cloud, deterministic selection, invalid edge rejection and exact expiry. No full test or native run (#55).

Deferred moving-decoy cases cover deterministic displacement in flat geometry, unchanged owner position/score, stable identity/appearance, expiry and cooldown, and a blocking world that refuses movement. Existing schema/privacy and ability cases remain. Full tests and Unity execution deferred (#56).

Deferred navigation optimization cases cover fixed occupancy boundaries/clear/self exclusion, deterministic reference-equivalent shortest-edge selection over 300 spawn cells and six goals, nearest-cell tie order and blocked fallback, nonfinite coordinates and signed-zero hash equality. No test/build run (#57).

Deferred social-pair source regressions check bounded/disjoint assignments, distinct reachable adjacent anchors, strict path progress, arrival/wait/cancel/deadline boundaries and deterministic 100-civilian public frames. No test execution or native validation (#58).

Deferred idle animation regressions check deterministic identity-seeded samples, distinct phase variation, bounded rotations, walking fade and invalid values, plus native source checks for a shared head pivot. No actual Unity execution (#59).

Deferred locomotion filter sources cover equivalent 30/120Hz one-second response, no overshoot, exact zero-time behavior, idle snap and invalid values. Unity PlayMode source covers shared head pivot, equal seeded setup, hide/show speed reset and unchanged collider radius. No build or test run (#59 #60).

Deferred Morph privacy regressions cover a player-only scene, copying current disguise, decoy appearance, no nearby body, blocked world line, cooldown and expiry. No test/build execution (#61).

Deferred smoke/dwell regressions cover inclusive boundary, exact expiry, invalid geometry, live segment occlusion, interruption and deterministic dwell random draws. No execution (#62).

Deferred lifecycle regression sources exercise active-window cancellation without cooldown refund or cross-actor changes, immediate death/respawn clearing of Silence and poison, and Manhunt role-swap clearing of disguise/Silence while public smoke persists. No build or test run (#63).

Deferred audio budget tests check 300 requests in forward/reverse order against a nearest-first reference, tie ordering, fixed capacity, invalid and distant requests, clearing, and a Unity source test for bounded pending requests/voice lifecycle. No suite or audio listening run (#64).

Deferred market ambience sources cover visibility, radius and finite geometry, bounded gain and 30/120Hz smoothing equivalence, reset, unaffected water and one existing source per ambience component. No Unity listening or test run (#65).

Deferred initiative regressions cover seeded rotation for 2/4/8 slots, same-tick opposed strikes under reversed input submission and smoke-before-Morph in both priority orders. No test/build execution (#66).

Deferred shared-blend regressions exercise exact distance, pace, appearance, hidden/self/nonfinite exclusion and a synthetic world fixture with four matching restricted player appearances and no civilians; an ordinary authoritative hit receives the existing blended score. No execution (#67).

Deferred streaming selection regression compares the portable incremental comparator with an ordered reference over mixed visibility, distance and alignment, including negative offline keys. Authoritative selection uses the same predicate before world occlusion, with no role input. Native and performance evidence pending (#68).

Deferred Manhunt source regressions exercise respawn inside an interval, exact start boundary, duplicate advance, catch-up over halftime and adjusted team totals. Added an instrumented synthetic-world strike regression that verifies dominated/behind candidates skip line checks and a blocked leading candidate falls back. No build, test or native execution (#68 #69).

Deferred confirmed-respawn regression sources cover minimum delay, blocked physical placement across Manhunt checkpoints, exact confirmation time, repeated/unknown/terminal confirmation rejection and command rejection while hidden. No execution (#70).

Deferred placement sources cover deduplication, smoke and crowd ranking, stable authored ties, hidden bodies, bounded retry frequency and eventual successful placement without accepting commands while blocked. No performance or native execution (#71).

Deferred contract-effect regressions cover Wanted rotation with active Reveal and Poison, preserved cooldowns and Disguise, no later stale damage, and a Deathmatch hit that changes target while Reveal is active. No suite execution (#72).

Deferred terminal regressions cover active pending Poison, Reveal, smoke, queued terminal movement/cast rejection, zero public speed, retained score/cooldowns and exact smoke/decoy expiry at the final tick, plus stable later frames. No test/build execution (#73).

Deferred native line regression sources cover clear paths, self-to-point checks, unknown/hidden endpoints, nonfinite and degenerate geometry, triggers versus solid blockers, dense blockers and reopening after removal. Additional portable respawn test covers nearly equal cardinal coordinates. No Unity execution or profiler evidence (#74 #71).

Deferred machine HTTP regressions cover unauthorized malformed/oversized bodies, authorized malformed and known/unknown-length oversized bodies, Origin rejection, no-store, no port invocation and existing valid contracts. No execution (#75).

Deferred WebSocket sources cover duplicate/unknown and missing hello fields with ticket reuse, valid fragmented hello, and duplicate or missing input fields causing existing disconnect/abort behavior. Further binary, oversize and fragment-limit regressions accompany this boundary. No execution (#76).

Deferred scene bridge regression sources cover actual portable frames, wrong sent acknowledgement bounds, swapped private slots, incorrect logical clock, private/public mismatch and duplicate smoke identity. Native continuity, failure handling and terminal validation require licensed worker regression. No execution (#77).

Deferred mailbox sources cover coalescing, acknowledgement-relative gap bounds (including merged jumps), duplicate sequence rejection, unsent action clearing on death and later live input. Additional socket regressions cover empty, binary and oversized messages without ticket consumption. A bounded body-binding failure is converted to the ordinary HTTP error status if no response has started. No execution (#78 #76 #75).

Deferred detach regressions cover native unsent slot isolation, no invented acknowledgement, flat movement/action cancellation with retained sequence, fresh input after reconnect, practice room detach before a step, and ranked stale peer/duplicate detach. Native in-flight input and existing eight-tick expiry are unchanged. No build/test execution (#79).

Deferred practice grace regressions independently move UTC forward/backward by two minutes and advance monotonic time: resume at 14.999s, reject at exactly 15s and abort on the next step. No build/test execution (#80).

Deferred Unity EditMode observation cases cover practice/ranked projection mismatch, nonfinite geometry, duplicate entities, dropped and repeated ticks, clock/identity/map/ack regressions, explicit resume baseline and empty/terminal state shapes. No test/build execution (#81).

Deferred client input window source tests cover the last legal increment, neutral duplicate at saturation, progression after a real acknowledgement, out-of-window refusal and integer limit. No native or network latency measurement; no test/build execution (#82).

Deferred portable pose interval regression sources check one-to-six-tick duration, exact clamping, 30/120Hz equivalence, distance/gap discontinuities and invalid time. Native visual review and jitter measurements pending (#83).

## Mandatory build-only session checkpoint (#84)
The Build only workflow retains its build-* tags and additionally supports a main-only push that changes .github/build-checkpoint.txt. The marker is an explicit verification request, not a feature push; backend and Unity test triggers are unchanged. Record the workflow result for the final session revision. No dotnet test is invoked by this workflow. The first checkpoint includes the accumulated deferred changes through #83.

Build-only run [49403793826](https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49403793826) restored successfully but failed compilation on xUnit2017 in ArenaSkillTests.cs (collection membership assertion). Replace Assert.True(Contains(...)) with Assert.Contains without changing the asserted behavior or analyzer settings; request another build-only checkpoint. No tests executed.

## Explicit cumulative verification (#85)
An explicit user request may update .github/test-backend-checkpoint.txt for the existing backend suite, .github/test-unity-checkpoint.txt for the existing licensed Unity suite, or both for a cumulative run. Ordinary feature and build-only marker changes do not trigger either suite; tag triggers remain supported. No suite steps or minimum execution gates changed. The first cumulative request follows successful build-only run 49403976445 on 783b9a4; report actual results separately and do not infer native acceptance from backend tests.

### Cumulative checkpoint result — 2026-12-14
[Backend CI 49407234850](https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49407234850) completed successfully on `a12c3b65cde16912452dff9a15cfa6b3a73893db`: Release solution build (0 compiler warnings/errors), 247 domain tests, 124 non-Postgres application tests, 53 real PostgreSQL integration tests (424 total, zero failed/skipped), actual execution-count gates, PostgreSQL outage/recovery, local login helper and full OIDC/four-WebSocket smoke in Deathmatch, Wanted, Assassinate and Manhunt. Backend test coverage grew from 317 executed in the previous green run 49311405100 to 424 (+107). No regression repair required in this run. [Licensed Unity run 49407234870](https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49407234870) remained queued at inspection; licensed native compilation, Unity EditMode/PlayMode, scene benchmark and visual/audio review are not verified. Earlier deferred portable/backend results are superseded by this run; native acceptance remains separate. This evidence-only documentation update does not modify executable code or trigger another workflow.

## Unreal native and graphical verification (#86–#88)
Managed adapter contract tests are linked into Domains.Tests (ABI version, layout, native positions, blocked versus failure, invalid values, thread and disposal). Native Unreal automation exercises the world collision ABI on a game world; graphical functional tests use three fixed cameras in a generated review map with UE screenshot comparison. No generated map, screenshot baseline or engine binaries are checked in. First captures require manual approval with platform/RHI/GPU/driver/engine metadata; do not auto-approve new or changed images. `test-unreal-*`, `test-all-*` or explicit `.github/test-unreal-checkpoint.txt` invokes the self-hosted Win64 `unreal-maskyr` workflow. Native compilation and screenshots require a source-built 5.9 editor, compiler, staged engine dependencies and a GPU-enabled runner; no native results claimed from .NET builds. See src/unreal/README.md.

The first managed build checkpoint [49413639901](https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49413639901) succeeded on ada8da8 (including UnrealWorker and test assemblies), zero compiler warnings/errors. A separate real DLL probe and 100/200/300-agent benchmark are wired into the Unreal workflow; no execution yet. The initial prototype uses sweep/overlap/trace, not NavMesh or full character movement parity.

## Unreal practice client and local launcher (#89–#90)
Test sources precede implementation: native wire tests cover observation continuity, exact clock, own public/private consistency, mode hints, bounded sequence and neutral saturation, public schema role-leak rejection and ownerless smoke. Python launcher tests cover shared assignment, unique slots and per-process credentials. The backend suite now includes the launcher tests, the native report gate requires PracticeWire in addition to WorldCollision. No test execution in this increment; .NET compilation does not validate C++ or screenshots. Actual four-window play, focus/keyboard, shader startup within ticket lease, client visual parity and embedded DLL integration remain native acceptance work.

## Unreal art, audio and HUD increment (#91–#94)
Regression sources precede implementation: native ArtStudy covers gait frame-rate invariance, bounded pose, distance hysteresis, part counts and courtyard footprint; PracticeWire covers private cooldown bounds, reveal reference and status types; AudioStudy covers stride/reset and nearest-first capped requests. Portable Python audio tests cover deterministic PCM and loop endpoints, report tests reject missing/duplicate/failed tests and unapproved baseline warnings. The backend cumulative suite executes the portable tests when explicitly requested. Visual V2 generates two maps with seven named comparisons using the same stage as play, including a fixed 100-body crowd and smoke. Missing baseline warnings are not success. Separate native and visual jobs; no full suites triggered. The Build only workflow now syntax-compiles scripts and editor Python sources as well as .NET. A separate opt-in Unreal build-only workflow is ready for a configured Windows runner. Native compilation, screenshot approval, audio listening and profiler evidence still pending.

## Unreal navigation, readiness, controls and cross-engine fixture parity (#95–#98)
Managed/native static clearance audit tests require ABI v2; each C# graph cell and undirected edge checked exactly once before dynamic bodies. No native fallback. Portable loopback broker tests cover four readiness capabilities, no-store, exact one-shot ticket delivery, cancellation and invalid routes. Native controls test covers yaw, camera-relative normalized axes, zoom clamps and neutral menu/focus. Real gateway fixtures generated by MatchHarness --unreal-wire-fixtures <output> and consumed by native GatewayFixtures automation: 33 sequences, all modes and own slots, smoke input, skipped ticks, half/terminal, redacted abort, dense 300-NPC case. Fixture export is deterministic and contains no credentials. All new tests are deferred until explicit cumulative run. Native compiler, graph query execution, launch timing, controls and screenshot/audio acceptance still pending.

## Unreal menu, ranked, surface detail, native benchmark and authored assets (#99–#103)
Portable regression sources cover menu state, locked loadout, one-shot admission/resume, ticket expiry, explicit ranked, deterministic RGB PNGs, periodic normals, benchmark report structure and skeletal manifest provenance. Native tests cover MenuState, ranked private mask/settling/unconfirmed transitions, PrivateFeedback, NavigationGeometry, PresentationBenchmark and GatewayFixtures. Gateway fixtures now include 41 real C# projected sequences (33 existing practice + 8 restricted ranked terminal sequences). Native performance samples are actual game-thread instance submission, NullRHI, no GPU performance claim. The optional authored-map Recast test requires six real complete paths on an actual built navmesh; separate report gate. Skeletal validation requires actual local assets with matching skeleton and provenance, and emits a manifest-bound evidence report. Both authoring gates remain explicit, not default full CI. No native or full test results claimed for this increment. All normal pushes still avoid test workflows; explicit final managed and native build-only markers request compilation.

## Private lobby, own durable result and canonical geometry increment (#104–#106)
New regression sources: portable result validation (identity, score/XP/rating consistency, legacy unscored practice, duplicate history), private lobby owner/member/create/join/start/leave behavior, one-shot admission precedence over stale commands, canonical layout conversion and invalid/blocked spawn rejection. Native MenuState automation extended for lobby capability ownership and strict own receipt/rating validation. Managed UnrealLayoutExportTests verifies the export against ArenaLayout.Obstacles/Spawns. Portable tests added to explicit backend test workflow, no ordinary push test trigger. Generated navigation review requires actual Unreal geometry bounds evidence tied to the C# export SHA256, then a separate Recast bake and six-route audit. All cumulative and native verification deferred. Native build from previous increment remains queued; do not enqueue repeated native builds while runner unavailable. Final managed compilation checkpoint requested separately.

## Vertical exploration and assassination reference increment (#107–#109)
Test sources specify distinct roof/interior heights, traversal swept progress and interrupted no-teleport state, walk/run bounds/support, blocked/invalid links, 3D strike geometry and locked candidate no fallback, jump trajectory, 9-tick windup, reactive parry and counter, 150-tick runner stun, detach/round cleanup and occlusion recheck. Native ViewControls test extended for walk/run, role-neutral lock, occlusion/range release and bounded camera focus. Managed build checkpoint only; no full tests or Unreal compile claimed. Current v1 integration covers local pace/lock/range hint only, no live 3D traversal or parry. Previous native build remains queued; no duplicate request unless runner available.

## Vertical district and integrated study increment (#111 #112)
New regression sources cover both house routes, walls/floors/boundary, role-neutral obstruction, spatial adapter status/failure/version, integrated parry/counter/Manhunt stun, supported jump and ack/detach/expiry, v2 input allowlist, canonical export and private snapshot separation. Native VerticalWire automation requires eight actual C# study sequences (generated by test-native). Separate explicit probe-spatial and probe-spatial-match exercise real embedded engine; --vertical-probe uses managed reference world only. generate-vertical requires actual editor collision bounds report tied to source SHA256. These probes and full suites have not run in this increment. Native runner remains queued. Build-only checkpoint compiles managed/test assemblies and launcher syntax; no actual native compilation or visual acceptance.

## Authenticated vertical study (#113–#116)
Added regression sources for four-peer room lifecycle/private projection, real TestServer WebSockets in Deathmatch/Manhunt with authoritative jump and redacted abort, one civilian multilevel circuit, interrupted swept fall, redacted v2 waiting/abort decoder and launcher layout hash. The existing managed/native build gates remain opt-in. Full suites, actual native engine compile, map generation, four real client sessions and crowd/parry performance/latency acceptance not executed in this increment. Previous build 49594488316 on 067d025 passed managed and syntax checks; native 49509166265 still queued.

## Vertical frame integrity and reactive defense (#117)
All four recipient projections are checked before broadcast: tick/clock, canonical map and mode, stable ordered body IDs and appearances, identical public projection, distinct stable owners, monotonic ack, own pose and visibility. Regression sources reject repeated ticks and duplicate recipients. Parry supersedes a queued ordinary edge, while a later ordinary edge cannot replace it. The native client pins a strike target/traversal link at keypress and cancels if the selection changes before sending. No native execution or complete test suite claimed.

## Original skinned glTF pack (#118)
Actual model source files structurally checked after publication: embedded buffer sizes, unit normals, weight sums, index bounds and identical joint hierarchy. Node regression sources check regeneration parity and clip keyframes and are wired only to explicit full backend tests; build-only adds JavaScript syntax parsing and Python art script compilation. Native SkeletalPose automation covers public-state selection and rates. Blender preview, FBX conversion/import, actual UE renderer and screenshots have not run. Previous #117 build failure was test namespace/overload compilation, repaired in 49e9b39. Full tests deferred.

## Match appearance palette and social groups (#121 #122)
Regression sources: configurable 4/6/8 capacity with synthetic larger catalogs, repeated selections and civilian doubles, role-neutral pair/seat replacement and physical return, occlusion and unavailable bodies, integrated player social locomotion/disengage and stable identities, canonical homogeneous/mixed groups, four trusted selections pinned in slot order, managed and native social intent encoding. Full suites remain opt-in. No native compile, actual playtest or measured crowd performance claimed.


## Build evidence — 2026-12-15
[Build only 49613384442](https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49613384442) completed successfully on `82f882eb5f6a21746f834cd13ab5534401ab8404`: managed solution and test assemblies compiled (0 warnings/errors, 9.18s); Python/Bash/PowerShell/JS syntax checks passed. Direct readback of the four newly committed candidate glTFs passed mesh/skin/motion structural checks. Full tests and native Unreal compilation, FBX/import, actual preview images, four-client playtest and visual acceptance were not run. Issues remain open.


## Build evidence — 2026-12-15
[Build only 49621951994](https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49621951994) succeeded on `dbd2dd07686c81d99867f5f7e4d03540244f4209`. Managed solution and test assemblies compiled (0 warnings/errors, 9.38s); Python/Bash/PowerShell/JS syntax checks passed. Direct generator/readback verified byte-for-byte regeneration of all nine glTF source files, stable eight original meshes, and valid time/quaternion tracks for talk_idle and talk_walk (13 channels each). Full regression suites not executed. Prior [Unreal build 49509166265](https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49509166265) still queued; no native compilation, FBX conversion, actual import/render/audio listening or four-client acceptance claim. Issues remain open.


## Solo training verification — 2026-12-15
[Targeted CI 49630402038](https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49630402038) succeeded on 0ad2635757ab1045371b3e3bfa846909fb9d23b6: managed build zero warnings/errors; six bot domain tests, two training application tests and three launcher tests passed. Actual local WebSocket/asset smoke confirmed human movement/ack, 28 bodies, eight appearances, replay rejection and no private bot data. Full headless Deathmatch finished 14,400 ticks with neutral human: scores [0,-700,-800,-900], bot distance metres [624.23,497.97,620.02], positive score events [0,2,8], penalty events [7,10,17], group membership ticks [584,491,728]. This shows active but imperfect competitors, not balanced difficulty. First checkpoint failed xUnit2031 and was corrected; subsequent initial and refined checkpoints succeeded. Full backend/native suites, actual browser human play and Unreal compile/import/render are not claimed. Native run 49509166265 remains queued at inspection. #128 tracks human playtest, navigation and bot refinement.


## Native local stack verification — 2026-12-15
[Explicit local game CI 49632445542](https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49632445542) succeeded on fa103902f12292fb417b8c5cac50fe83ca9c2adb: managed build zero errors/warnings, 6 bot domain tests and 3 application tests passed, legacy standalone WebSocket smoke passed; PowerShell package/start/stop scripts parsed; merged Compose configuration validated; real training image built and container healthy; native protocol smoke allocated a session, received 28 bodies, acknowledged input, disconnected and allocated another match. Browser Origin rejected, one-session allocation and one-use tickets checked. Only training container was started by this CI, not every service of the full stack. Native Unreal compile, cook, Windows executable, actual visual/audio play and release not performed. Previous UE runner build 49509166265 remains queued. No release tag created.


## Native presentation verification — 2026-12-15
[Explicit source checkpoint 49635857144](https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49635857144) succeeded on 3b65dd75a91da7c671fe4aed362936c97174aa04: managed build zero errors/warnings, actual C# canonical layout exported; 2 dressing tests and 2 original audio tests passed, 386 planned non-colliding surface overlays validated against 33 boxes; all nine glTF source model/rig/motion regeneration checks passed (8 appearances, 21 joints, shared 13-clip social source); editor Python and PowerShell scripts parsed. First checkpoint failed relative path export and was corrected. No native Unreal compilation, scene generation/import, rendered screenshots, frame-time evidence or human playtest. Existing native run 49509166265 still queued at inspection. No release tag created.


## Art revision two source verification — 2026-12-15
[Final presentation checkpoint 49642147451](https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49642147451) succeeded on e7f9bc3329a443b1bea4f66bd70d9a1f8a070ea6. Managed solution 0 errors/warnings; 13 portable Python unit tests, all nine original glTF regeneration/rig/mesh/motion checks, 386 overlays against 33 canonical boxes, material and audio source generation, packaging path contract and Python/PowerShell syntax passed. Eight 160x192 software-rasterized original model portraits generated and uploaded as [source preview artifact](https://github.com/KeyserDSoze/Game.Maskyr/actions/runs/49642147451/artifacts/16928835883). Previous source checkpoint 49641251979 also succeeded; final revision corrected inconsistent GeneratedSocialV2 path references and added a cross-file regression. Native compile/import/cook, actual menu captures, human gameplay, audio listening, actual crossfade/IK, GPU frame time not verified; prior native runner job 49509166265 remains queued. New test-client-* workflow not triggered and no release created. #134 tracks acceptance.
