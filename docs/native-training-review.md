# Native training policies, terminal scorecard and review (#135–#137)

## Local game menu
Select one of eight appearances with Left/Right, 4/6/8 distinct looks with P and Beginner/Standard/Expert with D; Enter starts and O opens graphics settings. Appearance, palette and difficulty are local preferences in Maskyr.Training, not an account, unlock or entitlement. Captures ignore saved choices and use explicit review arguments.

During native training, authoritative locomotion is 2.2m/s walking and 5.0m/s running. The renderer derives clip play-rate and facing from actual interpolated displacement, ignores animation root motion, and only uses public authoritative facing when displacement is neutral. Space jumps normally and requests an explicit server-validated climb transition within 0.85m of an authored upward anchor; R remains the explicit traversal key for every nearby link.

The session pins difficulty at allocation. A bot can only parry a blow it saw start. Standard has a 30% chance to schedule a parry 6–7 ticks after the incoming clue; Beginner 15% after 7 ticks; Expert 50% after 5–7 ticks ([ADR 0144](../adr/0144-sight-to-parry-and-cpu-hunters.md)). These percentages are decision probabilities, not guaranteed defensive success. Strike retry cadence, public suspicion weighting and pursuit frequency also differ. Expert can approach authored climb/descend anchors with normal movement and request normal Traversal intents, with a 10-second bounded approach and 60-second ground excursion cooldown. It prioritizes incoming defense, legal strike and plausible public target behavior. No damage, scoring, collision, role visibility or server authority change. The legacy standalone diagnostic remains Standard.

## Terminal-only local scorecard
After the authoritative finished v2 frame, the packaged client issues GET /training/result/{matchId} using the local session ticket in Authorization (never a URL token). Before completion, for wrong/absent proof, or after an abandoned session, the result is 404. The directory uses monotonic admission expiry (30 seconds) and retains at most one completed session for 60 seconds after socket release. A new match is not blocked by a retained result. The four entries contain slot, character, score and bot flag; no live opponent identity/score or entity mapping is added to public frames. Tied first places and competition ranks are validated against the own terminal score/appearance. R retries a failed result up to three total requests; Enter returns to menu. No XP, ranked receipt, rating, cross-session records or persistent online leaderboard.

## Seeded benchmark
From repository root:
```powershell
dotnet run --project src/tools/MatchHarness -c Release -- --solo-training-benchmark
```
The fixed 3-seed x 3-difficulty matrix runs nine eight-minute matches with neutral human input, managed reference collision and the same 28-body roster. The JSON reports scores, distance excluding death transitions, windup/social ticks, positive/penalty score events, traversal/elevated ticks and maximum height for each bot. The targeted test-game-* workflow validates and uploads this report. These metrics do not measure human experience or prove stronger AI in every seed; use them to diagnose passive or reckless behavior.

## Packaged gameplay capture
After UAT packaging on Windows with UE 5.9 and .NET 10:
```powershell
.\scripts\capture-native-training.ps1 -GameExe 'C:\Games\Maskyr\Windows\Maskyr.exe'
```
The script refuses to reuse an occupied port or overwrite evidence, builds and starts its own loopback-only managed service, then launches two independent Development client processes. The review flag selects Merchant with six looks at 1280x720, then Pilgrim with eight at 1920x1080. During the first 90 authoritative ticks it sends ordinary movement inputs through the client's v2 command path, not injected snapshots or a fake result. Capture requires running tick 120–600, ack >=20, real displacement .3–15 metres, 45 bodies, matching selected appearance/palette and enabled skinned stage. PNG signature, resolution, hashes and a separate non-secret JSON frame receipt are checked. Only owned processes are stopped. This is a short transport/render review, not two completed human matches or a frame-time benchmark.

The host binds only 127.0.0.1 by default (--native-training). Docker alone uses --native-training-container; Compose publishes only 127.0.0.1:8099 and places training on a separate bridge. Both reject browser Origin and forwarded headers. The diagnostic standalone browser path remains unchanged. Do not expose the container mode publicly.

## Remaining acceptance
Native compile, UAT cook, actual gameplay/menu captures, visual/audio review, two full human matches, animation blend/IK/assassination choreography, controller accessibility and GPU/CPU profiling still require a configured interactive Windows UE runner. Online account sign-in, authenticated native lobby, durable progression and native spatial provider are separate. No release tag is created by these checks.
