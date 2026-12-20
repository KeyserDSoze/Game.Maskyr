# Unity scene worker

The first dedicated worker uses a shared original courtyard collision blockout, one CharacterController per entity, and raycasts for strike occlusion. No avatar rendering, audio or InputSystem on server. Portable simulation owns 30Hz logical time, identities, movement intent, cooldowns and scores; Unity owns collision results and physical placement. The authored blockout is separate from the final Hollow City art study. Crowd uses a seeded obstacle-clear orthogonal navigation grid, unique spawn cells and blocked-waypoint reselection. Dynamic avoidance and performance review pending.

Private per-match bridge uses loopback TCP, length-prefixed bounded binary packets, versioned start config and random process handshake. Worker receives one batch of at most four authenticated slot intents per step and returns public entities, smoke and all four private views to the trusted gateway; only the gateway's own-slot projection reaches each client. No DB, API calls or credentials in the Unity worker. No production networking claim. Actual native dedicated build and scene execution require licensed Unity.

Gateway integration: configure Harness__SceneExecutable to the absolute native Unity server executable and optional Harness__Crowd (0–300, default 24). Each room starts a separate worker; gateway sends one bounded input batch per logical tick and never blocks on process/socket IO inside room lock. One exchange outstanding, startup timeout 60s, exchange timeout 3s, failures abort practice. Match closure stops worker. No silent fallback, no production performance claim. See ADR 0017.

## Build and visual client
Install the pinned Unity editor with Windows/Linux Dedicated Server build support and Mono. Set UNITY_EDITOR; run `bash scripts/unity-server.sh StandaloneLinux64` or `./scripts/unity-server.ps1`. Output is under src/unity/Builds/DedicatedServer. Set Harness__SceneExecutable to the absolute worker binary before starting the normal multiplayer script; omit it for the flat harness. Rebuild the desktop client too. The client now creates the shared collision blockout for map hollow-courtyard-v1, displays server-owned smoke volumes (opaque primitive placeholder), sends Q/F intents and shows private cooldowns. Unfocused windows keep receiving but do not send gameplay input. Unity build and visual results remain unverified. Unity 6 dedicated subtarget API: https://docs.unity3d.com/6000.0/Documentation/Manual/dedicated-server-build.html.

Eight practice skills now use portable server-side effects and cooldowns. The Unity client accepts number keys 1–8 (Q/F aliases), displays private cooldown/status and draws the reveal marker only on the owning client. Blink/respawn snap large position changes. Decoys use shared avatar construction. Smoke remains an opaque placeholder, silence affects reveal rather than real audio, and poison/morph effects need art and animation review. Private bridge version 2 requires rebuilding both components.

## Ranked worker adapter foundation
The local harness has a separate loopback-only ranked machine client and a frame adapter converting all four pinned private loadouts into restricted startup and terminal private scores into ordered settlement entries. It checks exact 14,400 terminal tick, zero remaining time, equipped masks, distinct private entities, bounded scores and Deathmatch winner consistency. The Unity child does not receive the ranked API key or run token. The public practice socket directory remains unchanged; no ranked connection is yet wired. See ADR 0036.

The terminal projection additionally rejects duplicate public entity IDs or missing private entities. A portable deterministic full-duration logical simulation is covered in test source, and a separate real PostgreSQL HTTP test uses a controlled clock to cover durable settlement. Neither is a native real-time match.

## Opt-in ranked room lifecycle
A separate local room directory owns the scoped grant and validates the four admitted pins. It polls worker readiness without stepping, waits for backend start acknowledgement before logical simulation advances, and stops advancing once the authoritative terminal frame is captured. A monotonic elapsed gate of 480 seconds after acknowledgement prevents accelerated settlement. Backend acknowledgement gates the finished snapshot; ambiguous failures are reported as unconfirmed and never converted into an abort. No API call is awaited while a room lock is held. Native scene executable remains optional; flat simulation is for local testing only. See ADR 0037.

## Local Unity ranked invitation and durable result
Launch an Editor or Development desktop client with `-maskyr-ranked-local` to expose the separate ranked invitation button. Sign in, save loadout before operator allocation, copy your own UUID, then paste the operator-delivered match UUID and one-use ticket. Authenticated read-only preflight checks ownership before the ranked socket handshake. The client never invokes practice admission/reconnect for ranked. It displays the restricted mask, suppresses unequipped inputs, waits during settling, and never derives XP from a socket outcome. Exact own closed receipt lookup (up to three attempts) gates the reward panel; uncertain results remain unconfirmed. Refresh progression and list content newly available since sign-in, not necessarily attributable solely to that match. Native playtest remains pending.

## Bounded native line queries (#74)
Each UnityArenaWorld owns one reusable 32-hit ray buffer on the simulation main thread. Line checks reject invalid/out-of-arena points, unknown/disabled endpoint controllers and degenerate segments. Only the two endpoint colliders are ignored; any other solid collider blocks, triggers are ignored as before. Saturated buffers fail closed because Unity does not guarantee complete results. Self-to-point checks for Blink/Decoy remain supported. Native PlayMode and profiler validation pending. Respawn candidate ordering also deduplicates near-identical cardinal positions within 0.0001m per coordinate (#71).

## Worker frame continuity (#77)
Decode rejects duplicate smoke IDs, expired/out-of-range smoke geometry, private/public position or alive/visibility disagreement and invalid private reveal references. The native gateway additionally checks exact next tick and logical remaining time, unchanged per-slot entity IDs and equipped masks, and acknowledgement monotonicity bounded by the sequence actually sent to the worker. Initial frames require zero score/acknowledgement, correct pinned or practice appearance, live actors and no effects/winners. Terminal frames require zero movement and no personal reveal/silence/poison indicators. Invalid frames fail the native simulation before replacing the last trusted observation. Binary layout/version unchanged; rebuild the native executable alongside the harness. Flat simulation and durable settlement contracts unchanged; native execution pending.

## Live input mailbox (#78)
The native gateway retains at most one unsent input per slot, with latest axes, first nonzero ability and accumulated strike. The sequence must be newer than the actual acknowledgement and accepted pending watermark, and at most 1024 beyond the acknowledged sequence. Each validated worker frame reconciles pending state; dead/terminal slots discard unsent inputs. Highest dispatched sequence remains a monotonic validation bound. Already dispatched commands cannot be revoked. Existing room detach and input expiry remain unchanged. No wire change or native execution claim.

## Detached input cleanup (#79)
Authenticated retained-room detach clears the slot's unsent native mailbox command. The worker may already have received an earlier batch; its movement expires under the existing eight-tick lifetime and resolved actions are not rolled back. No synthetic sequence, wire change or reset of acknowledged state. Flat simulation clears pending axes, strike and ability immediately, retaining its accepted sequence. Other slots and already established effects are unaffected.

## Unreal static clearance contract v2 (#95)
The per-room managed UnrealWorker loads ABI v2 and checks the conservative shared CrowdNavigationGrid cells and undirected edges against native static capsule queries before registering dynamic bodies. The engine is the physical clearance authority; any blocked expected edge or native failure stops startup. The C# route policy, crowd social routines and dynamic movement remain unchanged. This startup audit is not Recast/NavMesh generation or pathfinding; that requires an authored navigable world, native profiling and separate validation. See ADR 0077.

## Authored NavMesh acceptance
The separate Maskyr.Navigation.AuthoredMap automation checks six real Recast path queries and capsule-clearance segments against the courtyard footprint on an explicitly supplied authored map. It does not substitute paths into the C# simulation or alter ABI v2. No native map or executed audit yet. #103.

## Canonical navigation review export
MatchHarness --unreal-layout exports actual ArenaLayout static geometry and spawns in metres for editor-only generation. The collision review map generator checks actual bounds and reports source SHA256 before optional Recast bake/audit. No changes to native ABI or route authority. #106.

## Independent spatial ABI v1 (#111)
The experimental embedded worker optionally binds Maskyr_SpatialABI=1 before engine init; Maskyr_SpatialBegin selects a mutually exclusive scene mode. The existing Maskyr_ABI=2 planar functions stay unchanged for v1. New scalar C calls add 3D boxes, register/place foot positions, support, atomic swept capsule move, visibility and literal 3D LOS. Coordinates in metres X/Z/Height -> UE X/Y/Z cm; world owns actual collision, status 0 success/1 blocked/negative fault. Native adapter enforces owner thread, version, IDs and bounds. Two-house and integrated match probes use separate processes and require a staged native library; reference blockout is test-only and cannot be selected as fallback. No new private scene packet yet; worker v1 main loop unchanged.

## Experimental vertical worker transport (#116)
An explicit --vertical-worker mode starts a native spatial scene with four players and no crowd. A separate connection class launches the process, authenticates the loopback handshake with a fresh secret, exchanges bounded versioned binary commands and receives private JSON frames. The host checks clock, stable identities, own pose/visibility and acknowledgement continuity; only the requested own projection is returned. One exchange at a time, 60s startup and 3s exchange timeouts, fail closed. No public socket route, admission, client integration or fallback. This private projection is not the public v2 schema. Detach is permanent for the study. Native verification pending.

## Vertical live local study connection
The explicit vertical provider now starts the separate native worker with the common four-player/24-civilian roster. The room holds one exchange in flight, validates identity, appearance, clock, bounded geometry, deadlines and ack, and maps internal worker JSON into exact public v2 fields plus the requested own self. 60s startup, 3s exchange, fail closed. No simultaneous v1 endpoint in this harness instance, ranked, reconnect or score settlement; completion/abort closes the existing practice lease. No native run evidence yet. #113 #114 #116.

## Appearance and social initialization
The vertical admission client requests a trusted local-only saved character selection; each slot freezes at admission. Once four are present, reference/native factory receives the ordered choices and configured cap (4/6/8). Native worker reads private initialization values, returns selected appearances and private social membership in its internal frame; the room verifies selected appearances and matching civilian doubles at tick zero. No client-supplied appearance or public roster. #121 #122.

## Furnished rooms and residents

The district adds solid tables, benches, crates, barrels, workshop equipment and house furniture to its authoritative boxes. Table tops have authored climb and drop links. Ground-level baskets are neutral objects that can be pushed by a short horizontal body sweep. The basket moves only if both sweeps succeed, with walls, furniture, other baskets and visible bodies blocking it. Baskets cannot be chained or pushed in the air. Their positions use the existing public movable projection in every mode.

Residents visit shops and houses on deterministic circuits. Ground routes use a conservative grid derived from the same collision boxes. Authored links connect inhabited floors and covered passages. Residents pause inside, return on foot and vary their destinations between cycles. Designated social scenes and keepers retain their existing behavior. Congestion can delay or cancel a visit without teleporting the resident.

The managed build compiles the new regression tests. Running the test suite and reviewing native visuals remain separate checks. The Unreal client suppresses the pickup hint for neutral baskets.

## Social journeys

Piazza formations start with two, three, four or five people. The authoritative social aggregate alternates gathering, walking, conversation and shop browsing. Ground routes use the district clearance grid and are simplified into clear segments. Members follow a staggered trail and pause in supported positions. After browsing, a group returns through the shop entrance.

Groups can split into independent journeys. Five members divide into two and three. Joining adds a member, and a full group may split to make room. Leaving frees the place without a replacement reservation. A joined player follows automatically and can take over movement. Stalled members disengage without teleportation. Social membership is independent of appearance and role.

The match palette remains balanced within the configured four, six or eight looks. Formations include mixed appearances and recurring matching pairs. Native animation, audio and multi-client acceptance remain open.

## Social walking and formation width

On clear ground, social journeys use staggered pairs and a central leader for odd-sized groups. The route samples lateral clearance and narrows the formation ahead of doors and corners. The rear remains narrow until it clears the opening. Slot assignment minimizes crossings at formation changes.

Each participant follows the moving slot with a bounded speed, acceleration and braking profile. A velocity estimate keeps walkers moving through their target positions. Facing turns along the shorter arc at a bounded rate. Sweeps and support checks remain authoritative.

Regression tests cover formation width, movement limits, collision, turning and moving-slot tracking. Visual review in Unreal should include narrow doors, sharp turns, starts and stops, and walking conversations at several frame rates.

## Anticipating pedestrian traffic

Social walkers predict nearby bodies over a short horizon using a tick-start snapshot of positions and velocities. They may slow down or choose a lateral detour before contact. A short passing-side preference reduces repeated direction changes. The same geometry applies to every body on the same surface. Physical sweeps remain the final authority and manual player movement takes precedence.

Review opposing and crossing traffic, stationary crowds and narrow doors in Unreal. The prediction is a local approximation and can still wait when passages are congested.

## Social walking and conversation

Groups retain physical routes and collision sweeps. Conversation positions
have stable individual spacing, and walking slots vary smoothly within the
available corridor width. A single straggler in a larger group can catch up
without stopping everyone. Groups still slow when several members fall behind.

The bounded cohesion correction adapts the softened center-of-mass calculation
from [PySocialForce](https://github.com/Bonifatius94/PySocialForce/blob/f9d2005578ae11ff0e13886dc8981c43ad7d7ab0/pysocialforce/forces.py).
See the [MIT notice](third-party/pysocialforce-MIT.txt). The correction uses
only public physical positions and is applied before local avoidance and sweeps.

Conversational turns include quiet intervals and individual glances. Local
civilian initiatives have independent cooldowns and a per-pulse budget.
Players join or leave through the existing interaction. While joined, neutral
movement input follows the group automatically, including its stops, attention
and browsing destinations. Fresh movement input takes over immediately and
following resumes when released. Other deliberate actions disengage first.
Residents cannot enroll an unjoined player. Shop visits and authored resident
routines remain active. See [ADR 0127](../adr/0127-player-social-following.md).

Review the square and narrow streets in Unreal. Watch for groups of two through
five, stragglers, conversations near shops and player joins. Visual acceptance
requires a native build and play session.
