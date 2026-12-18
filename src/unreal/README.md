# Maskyr — Unreal Engine 5.9

New engine direction; Unity remains a reference until native parity is established. This is a C++ bootstrap, not a finished playable Unreal client.

## Local setup (Windows x64)
Install Unreal 5.9, Visual Studio with Desktop development with C++ / Game development with C++, .NET 10 SDK and Docker. Set UNREAL_ENGINE_ROOT to the engine directory; the Server and Library targets need an appropriate source engine build from Epic. Do not commit engine sources or binaries.

From repo root in PowerShell:

    $env:UNREAL_ENGINE_ROOT = 'C:\UE\UnrealEngine'
    .\scripts\unreal-dev.ps1 editor
    .\scripts\unreal-dev.ps1 build
    .\scripts\unreal-dev.ps1 worker-build
    .\scripts\unreal-dev.ps1 generate-review
    .\scripts\unreal-dev.ps1 play-review

The build action compiles editor, game, conventional server executable and experimental library. Source build, content cooking/staging, DLL exports and headless startup must be verified on a real engine installation. Do not load an ordinary server executable as a DLL. The UELibrary-based game DLL is a distinct target; Win64 only until verified otherwise. The review map uses built-in mesh studies, not final character art.

## Managed authoritative match worker
Build/publish UnrealWorker and the MaskyrLibrary target, stage the engine/project dependencies according to the actual build, check that the DLL exports UELibrary_InitW/Tick/Shutdown and Maskyr_ABI/Begin/End/AddBox/StaticClear/Register/Move/Place/Visible/Line (dumpbin /exports). Set absolute paths:

    $env:Harness__UnrealWorkerExecutable = '<published Game.Maskyr.UnrealWorker.exe>'
    $env:Harness__UnrealLibrary = '<source-built MaskyrLibrary DLL>'
    $env:Harness__UnrealProject = '<repo>/src/unreal/Maskyr.uproject'
    Remove-Item Env:Harness__SceneExecutable -ErrorAction SilentlyContinue
    .\scripts\multiplayer.ps1 start

The gateway starts one .NET worker per room with private v5 handshake and timeouts. Its main thread initializes UE as a library, invokes the C ABI for each IArenaWorld operation and keeps AuthoritativeArena in C#. Coordinates are metres over the ABI, translated to UE X/Y centimetres with Z up. No per-query network round trip, no native pointers exposed to C#, no DB/API keys in the engine worker. The existing public protocol remains compatible with the Unity reference client. No fallback if the selected provider fails; the flat and Unity providers remain available only by explicit independent configuration. The conventional Unreal server target is prepared but not wired as a substitute for the embedded worker.

Use the existing synthetic local accounts only. To debug attach Visual Studio to the managed worker (managed + native debugging) and gateway; C# breakpoints in UnrealArenaWorld / AuthoritativeArena, native breakpoints in MaskyrWorldABI. Native engine lifecycle cannot safely be assumed restartable; worker lifetime equals one match. A real Win64 source-engine test must verify initialization, hidden window/NullRHI, exports, world selection, collision parity, shutdown and memory overhead. The 60s startup and 3s exchange timeouts remain unchanged. No production networking or Linux embedding claim.

## Tests and visual review

    .\scripts\unreal-dev.ps1 test-native
    .\scripts\unreal-dev.ps1 test-visual

Native test checks sweep, blocked placement, visibility and line trace in a real game world. The graphical generator creates two versioned maps /Game/Generated/MaskyrReviewV2 and MaskyrCrowdReviewV2 with seven ScreenshotFunctionalTest actors: overview, courtyard, characters, fountain, facade, crowd and smoke. It refuses to overwrite an existing generated map; regenerate only in a clean workspace or explicitly remove that disposable map. Graphical tests run with a real renderer, 1280x720, fixed camera/exposure settings; no NullRHI. The report gate requires actual successful named tests; a missing/failed report is not green.

First run generates candidate captures. Inspect them using Unreal Screenshot Comparison, approve only manually reviewed platform/RHI-specific ground truths, record engine version, GPU, driver, quality settings and commit. Store approved screenshot baselines as project source assets under the engine's expected comparison path (verify with the installed engine); never automatically accept a new image. Until a reviewed baseline exists, comparison acceptance remains pending. Save incoming/diff images and JSON reports. No visual, performance or native execution evidence exists yet. The workflow is opt-in via test-unreal-* / test-all-* or the explicit marker. Self-hosted runner: windows, unreal-maskyr, UE 5.9 source build, compiler and real GPU. Do not run graphical tests from a non-interactive service without GPU access.

Next: prove DLL lifecycle with real engine, native bridge integration and 100/200/300-agent profiling, implement Unreal OIDC/HTTP/WebSocket client and snapshot presentation, replace study geometry and character meshes with original/licensed assets, validate role privacy and latency. 

## Direct DLL probe and crowd measurement
After worker-build, set MASKYR_UNREAL_LIBRARY to the actual staged DLL and run `./scripts/unreal-dev.ps1 probe-library`. This is a separate one-shot managed process that really initializes Unreal, checks blocked movement/placement/line and visibility, pumps and shuts down the engine. `./scripts/unreal-dev.ps1 benchmark-library` launches three independent processes for 100/200/300 agents, with 60 warm-up and 300 timed ticks, reports p50/p95/max, ticks over 33.3ms and process working set. Timing includes engine pump, C# step and frame capture, excludes gateway transport; no target performance claim. The runner must set MASKYR_UNREAL_LIBRARY to the actual built/staged DLL. The full verification fails if that file or startup is missing. No test or benchmark executed yet.

## First native practice client — local four-process play
This is a source-level standalone C++ prototype, not a verified packaged game. Start the existing local stack in one PowerShell window:

    .\scripts\multiplayer.ps1 start

With the engine path set, use a second terminal from the repository root:

    .\scripts\unreal-dev.ps1 play-local -Mode deathmatch
    # Alternatives: wanted, assassinate, manhunt

The launcher builds MaskyrEditor, starts four 640x360 windows with distinct readiness capabilities, and waits for all four to report initialization to an ephemeral loopback broker. Only then does it authenticate the four disposable local OIDC identities, create/start a private practice lobby and verify the same assigned match and four distinct slots. Each process claims its own one-use ticket from the broker; no admission ticket or capability is placed in CLI arguments or URLs. The existing ticket lifetime is unchanged. Readiness reduces cold startup risk but actual shader/GPU startup still needs verification. Do not use real accounts or production endpoints. Closing a window or Ctrl+C terminates the launcher group; server closure/lease remains authoritative. The flat provider is sufficient for the first smoke. Explicitly configure the embedded provider as described above to exercise actual Unreal collision when its DLL has been validated.

Controls: WASD relative to camera, left/right arrows orbit, Z/X zoom, E strike, 1–8 ability intent, Tab local menu, F3 diagnostics. The server receives normalized world axes; the menu does not pause the match. Inactive windows send neutral input. Localized status shows score, clock, contract appearance and timer, or own Manhunt team/role/round. All public entities use shared instanced articulated prototype anatomy and four public appearance palettes; the camera follows the own entity without local authoritative movement. Smoke uses a public boundary and optional generated translucent study wisps, not a validated final occluding effect. No prediction, ranked, reconnect, complete skill HUD, in-editor OIDC UI, audio or final art. Rendering and actual native four-client play are still unverified.

The native report gate requires WorldCollision, PracticeWire, ArtStudy, AudioStudy, ViewControls and GatewayFixtures. The portable launcher contract tests are in scripts/test-unreal-local.py and run with the next backend suite. No native test was executed for this increment.

## Art and audio increment — V2 (#91–#94)
The live client and screenshot maps use AMaskyrStudyStage: instanced primitive meshes grouped by shape/material, no client collision, original four articulated rigid anatomy studies, speed-filtered gait, public-ID seeded idle gestures and distance hysteresis (11/14m). The courtyard includes 480 paving tiles, facade trim, decorative non-traversable arch panels, market counters and layered fountain. Generated materials provide color, roughness and metallic parameters; they are not final textured PBR maps. Built-in material fallback is a study only; smoke requires its translucent generated material. At most 12 wisps per public cloud; no owner or hidden role. The HUD uses private authoritative cooldowns and statuses; own reveal only. Audio synthesizes six original 24kHz mono WAV studies, three footstep variants and three non-vocal ambience loops. Spatial footsteps use rendered distance, reset on discontinuities, and nearest-first selection up to 12 concurrent voices. No measured audio/visual fairness claim.

    .\scripts\unreal-dev.ps1 generate-materials
    .\scripts\unreal-dev.ps1 generate-audio
    .\scripts\unreal-dev.ps1 generate-review
    .\scripts\unreal-dev.ps1 play-review
    .\scripts\unreal-dev.ps1 play-local -Mode deathmatch -Sound

Generate materials/audio before play for the intended studies; the audio option enables only the primary local window. The review maps are generated, not committed. The visual job is independent of the embedded DLL job, with strict warning rejection (including new baseline warnings). Native report requires WorldCollision, PracticeWire, ArtStudy and AudioStudy. Seven visual comparisons use shared live rendering code, fixed cameras and a deterministic 100-body study. This is not a measured 100-agent gameplay benchmark. See docs/unreal-presentation.md.

A separate Unreal compilation-only workflow is available on unique build-unreal-* tags or explicit .github/build-unreal-checkpoint.txt changes, once the self-hosted Windows runner is configured. The ordinary .NET checkpoint additionally syntax-compiles Python sources without executing tests. No native build evidence or reviewed images yet.

## Navigation, local admission and parity increment (#95–#98)
The embedded worker now requires ABI v2 with Maskyr_StaticClear. Before registering any actor, the managed world checks every reachable C# navigation cell and every undirected graph edge against the native static capsule overlap/sweep. Failure aborts startup; no fallback or changes to crowd decision policy. Rebuild DLL and worker together; this is static clearance parity, not a Recast/NavMesh route implementation. Native collision probe reports audited cell/edge counts. Real engine geometry and performance remain unverified.

The local launcher uses an ephemeral 127.0.0.1 HTTP readiness broker. Four separate 256-bit capabilities are placed in child environments, cleared on client receipt, and accepted only for one POST /ready endpoint. A 202 response indicates waiting; a 200 response delivers that process's own ticket exactly once; invalid/claimed capabilities fail closed. No auth tokens or server secrets in the response. Launcher waits up to 240s for readiness; clients have a 600s readiness deadline. After allocation the existing room lease remains authoritative; no fabricated abort. Direct-ticket development path remains for manual debugging. Native HTTP/game-thread callback and local broker interaction require real end-to-end testing.

F3 displays local frame time, presentation CPU submission time, instance count and active component batches (not measured GPU draw calls). Tab is a local input-neutral menu only. HUD uses four columns on narrow windows. Native fixture suite generates 33 sequences from actual C# rules and the same UTF-8 serializer as the gateway (all modes/slots, redacted abort and 300-NPC dense first frame). `test-native` generates the file before Unreal tests and fails if missing. No production service or native acceptance claim.

## Local main menu, ranked play and resume (#99–#100)
With the ordinary local stack running, launch a single Unreal development client with a browser login:
    
    .\scripts\multiplayer.ps1 start
    # In a second terminal:
    .\scripts\unreal-dev.ps1 play-menu

For explicitly enabled ranked plus reconnect:
    
    $env:MASKYR_RECONNECT_SECONDS='15'
    .\scripts\multiplayer.ps1 start -Ranked -RankedReconnect
    # In a second terminal:
    .\scripts\unreal-dev.ps1 play-menu -Ranked -Resume

Launch four independent menu processes, sign in one at a time (the existing OIDC callback is fixed at port 8765), using four distinct disposable local identities, then enter the same queue. The original automated four-window practice launcher remains available. The companion process invokes the existing browser authorization-code PKCE helper, keeps OAuth tokens and refresh state in memory, and exposes only a capability-authenticated loopback POST /menu command surface. No machine endpoint or server key in client, no tokens in argv or URLs. The menu exposes own level/XP, unlocked characters/skills and saved one/two-skill selection. Enter signs in, C cycles character, 1–8 toggle unlocked skills, S saves, F1–F4 choose practice mode, P joins practice, R joins ranked only when opted in, Esc leaves queue, Enter after terminal/error returns to refreshed profile. Rank eligibility, queue reservation, rating spread, exposure limits, loadout pins, score and XP remain server-owned. Ranked dispatcher runs only under explicit opt-in with a distinct random machine key. No real accounts or production endpoints. The menu is a keyboard/Canvas prototype, not final UX. Ranked receipts/history UI is not complete.
    
For a retained running connection the client may request one scoped resume after transport loss, never after invalid protocol, never after settlement, and only when opted in. It preserves the match/own identity/mask/ack continuity and snaps the first resumed observation, neutralizes pending input, clears private feedback and stops audio. A failed/expired resume is not a recreated room. A ranked settling/unconfirmed frame is not a confirmed result. Actual reconnect behavior and browser/native interaction need engine and integration validation.
    
## Presentation, textures, authored assets and NavMesh (#101–#103)
    
    .\scripts\unreal-dev.ps1 generate-materials
    .\scripts\unreal-dev.ps1 benchmark-presentation
    .\scripts\unreal-dev.ps1 validate-skeletal -AssetManifest '<local manifest.json>'
    .\scripts\unreal-dev.ps1 test-navmesh -NavMap '/Game/Maskyr/Maps/HollowCourtyard'

Original stdlib PNG generator produces periodic 128x128 RGB color, roughness and normal detail maps. The generated material V3 uses these maps with existing tone, roughness and metallic inputs; falls back to V2 study material if absent. This is not a final textured environment or reviewed art. Private score/cooldown/status notifications derive only from successive valid own running snapshots, at most four, for 1.8s; no inferred victim, strike hit or public role cue.
    
The presentation benchmark uses the actual instanced stage, 30 warmup and 180 measured submissions at 100/200/300 bodies, p50/p95/max CPU submission ms, instance/batch counts and count over 16.67ms. NullRHI, no measured GPU/frame timing or acceptance target. Required report is saved under TestResults/Unreal/presentation/cpu.json. Full native test gate now includes MenuState, PresentationBenchmark, PrivateFeedback and NavigationGeometry as well as previous tests. The authored NavMesh test is separately opt-in and requires a real /Game/Maskyr/ map with floor, courtyard obstacle footprints, built Recast nav data and capsule clearance. It tests six paths, rejects missing/partial/off-map/blocked paths. The current C# deterministic route policy and ABI v2 are unchanged; no NavMesh route substitution or native path measurements yet.
    
The skeletal manifest gate requires an actual shared Unreal Skeleton, four distinct SkeletalMesh objects and seven AnimSequence assets (idle, walk, run, strike, hit, down, respawn), with provenance metadata and matching skeleton. It validates existing assets, not licensing or artistic quality. See docs/unreal-authored-assets.md. No skeletal meshes, animation binaries or authored map were supplied/generated by this increment. Native engine installation, art assets, rendering, actual OIDC and ranked end-to-end, and authored Recast map remain acceptance blockers.

## Private lobby, durable results and generated collision review (#104–#106)
In the local main menu, L creates a private practice lobby for the selected mode. The owner presses C to copy the 32-character invite to the clipboard and shares it with intended testers only. Other signed-in players copy the invitation and press J; only valid hex is accepted. The owner sees 1–4 members and can press Enter when all four are present; Esc leaves. Each client polls its own membership, then claims only its own expiring ticket from the existing authenticated matchmaking API. A completed handoff takes precedence over a stale UI command. No public player roster, machine key or ticket sharing. The clipboard intentionally contains only the owner-shared lobby invite, not an admission ticket. Native end-to-end testing pending.

Return after a match retrieves the exact own persisted receipt and, for completed ranked matches, the own rating change. H reads up to five recent matches; T refreshes the last receipt and profile. Missing receipt stays unconfirmed. No XP or MMR inferred from snapshots. No score for unscored legacy practice or aborted matches. Rating/XP shown only from validated API projections. The local menu remains keyboard/Canvas prototype, not final UX.

Generate the collision review map from the actual managed layout (no independently maintained obstacle manifest):

    .\scripts\unreal-dev.ps1 generate-navigation

The script compiles the editor, invokes MatchHarness --unreal-layout to export the 11 canonical obstacle dimensions and four spawns, validates metre-to-centimetre conversion, and uses Unreal editor scripting to place collision-enabled static geometry, floor, spawns and navigation bounds in /Game/Maskyr/Maps/HollowCourtyard. The generated geometry report includes source SHA256, counts, and navigationBuilt=false. It cannot replace an authored map. Build Paths in the editor, configure Recast agent clearance and run:

    .\scripts\unreal-dev.ps1 test-navmesh -NavMap '/Game/Maskyr/Maps/HollowCourtyard'

If the spawned navigation volume has no valid brush, the geometry is preserved but generation fails without the success report; author bounds in the editor. No map, navigation bake, runtime audit or native C++ execution claimed until actually run. C# route policy and ABI v2 unchanged.

## Exploration/combat direction and current controls (#107–#109)
WASD now walks, Shift runs; E (or gamepad bottom face button) strikes, Q/right thumbstick toggles local role-neutral target lock. Lock uses public figures and conservative footprint/smoke checks, releases when target disappears or is beyond retention range, adjusts camera focus only; it does not change server strike selection. HUD strike-in-range is advisory. Z/X zoom and arrow orbit remain. New portable 3D traversal, floor-aware contact and assassination/parry/stun references require a new versioned simulation/ABI/transport before live use; see docs/vertical-city-and-assassination.md. No actual parkour/interior map or native compilation yet. #110 theft later.

## Vertical district study (#111 #112)
Run the explicit managed reference scenario (no Unreal required):
    
    dotnet run --project src/tools/MatchHarness -c Release -- --vertical-probe
    
With UE editor installed, generate a separate actual collision blockout from the C# layout:
    
    .\scripts\unreal-dev.ps1 generate-vertical
    
With the staged Win64 engine DLL (MASKYR_UNREAL_LIBRARY) and published worker:
    
    .\scripts\unreal-dev.ps1 worker-build
    .\scripts\unreal-dev.ps1 probe-spatial
    .\scripts\unreal-dev.ps1 probe-spatial-match
    
Rebuild/stage the DLL to include Maskyr_SpatialABI=1. The first probe executes both street/roof/interior/exit routes; the second runs the same C# parry/counter/jump scenario on native collision. No gameplay client attached yet. Offline C# --vertical-wire-fixtures generates eight sequences; test-native runs the VerticalWire decoder against them. The generator creates 33 collision boxes and markers for 16 links, does not overwrite existing map or bake navigation. No native probe, map generation, screenshot or actual C++ compilation evidence yet. v1 play-menu/play-local remain unchanged.

## Local vertical multiplayer study (#113–#116)
Generate the district first with scripts/unreal-dev.ps1 generate-vertical. This produces the local .umap and SHA256-bound layout report. For explicit reference simulation (no native collision, intended for developer comparison only), in the local stack terminal:

    $env:Harness__VerticalProvider='Reference'
    .\\scripts\\multiplayer.ps1 start

For native spatial simulation use Unreal instead of Reference, and set Harness__UnrealWorkerExecutable, Harness__UnrealLibrary, Harness__UnrealProject to the existing published worker, staged engine DLL and .uproject. Native selection fails on missing files/ABI, never falls back. Do not enable ranked or reconnect. Start the generated-map four-client launcher from a second terminal:

    .\\scripts\\unreal-dev.ps1 play-vertical -Mode manhunt

The launcher checks the exclusive v2 health endpoint, map presence and layout hash evidence, waits for all four windows, then acquires four synthetic local identities and practice tickets via the existing browser/OIDC broker. No tokens on command line. WASD walk, Shift run, Space jump, R nearby authored link, Q target lock, E strike, F parry, arrows orbit, Z/X zoom, Tab neutral controls. HUD private telegraph, role and stagger; map geometry camera collision and public rigid motion pose. No abilities, ranked, persistent scores, reconnect, final art or free climbing in this study. Native compilation and actual execution remain pending.

## Skinned character pack (#118)
Four actual glTF alpha models and eleven shared motions are versioned in art/characters. To inspect without Unreal, set MASKYR_BLENDER to a local Blender executable and run `scripts/unreal-dev.ps1 preview-character-pack` (eight actual front/back renders). With Unreal configured run `scripts/unreal-dev.ps1 import-character-pack`; validate the printed manifest with `validate-skeletal -AssetManifest <path>`. Start the existing explicit vertical local stack and run `scripts/unreal-dev.ps1 play-vertical -Skinned`. The client refuses missing/incompatible meshes/clips and does not silently fall back in this mode. The 28-body study uses the same pooled skeletal component and public-state animation selection for NPCs and players; no private hints feed public pose. Current clips are rough original keyframe studies, no root motion or definitive production art. Native import/render/compilation not verified. For more detailed blockout material colors run generate-materials before generate-vertical on a fresh map; the collision geometry remains identical.

## Social stealth controls
In the experimental vertical study use Q to lock a nearby public figure and G to walk and talk, join/replace a group member or form a pair. G again disengages; manual movement or combat also releases the formation. Private HUD shows walk-and-talk/leave prompt. Same role-neutral membership rules for NPC automatic changes. Set Harness__CrowdAppearanceLimit=4, 6 or 8 before starting the local vertical host (default 6); the current available catalog still limits actual figures to four. Saved profile character choices are frozen at admission. Restart/rebuild v2 client and worker together; this increment extends the experimental v2 self schema.

## Expanded social catalog and conversation pack (#123 #124)

In the local vertical host terminal before startup:

```powershell
$env:Harness__VerticalProvider='Reference'
$env:Harness__VerticalCatalog='social-v2'
$env:Harness__CrowdAppearanceLimit='8'
```

Use Unreal provider instead for actual native spatial simulation. Keep ranked/reconnect disabled. In the launcher terminal (with the verified generated map, Unreal editor and local services):

```powershell
.\scripts\unreal-dev.ps1 import-character-pack -SocialCatalog
.\scripts\unreal-dev.ps1 generate-audio
.\scripts\unreal-dev.ps1 play-vertical -SocialCatalog -Skinned -Sound -Characters merchant,scholar,artisan,pilgrim
```

The first command requires Blender and creates a fresh GeneratedSocial root, preserving GeneratedAlpha. Validate its printed manifest with validate-skeletal -SocialCatalog -AssetManifest <path>. Without -Skinned, use the eight-look procedural renderer. Without -Characters, use the saved legacy selection for each authenticated account. All eight are eligible for temporary local practice choices, including duplicates; no progression or ranked unlock changes. The launcher validates host/catalog compatibility before requesting tickets. Default catalog and wire v1 stay unchanged; do not mix old clients into an expanded room. G joins or releases a group; manual movement cancels following. Talk0..2 are synthesized nonverbal ambience, not recorded dialogue. Engine import, native build, actual four-client play and visual/audio approval remain unverified.

## Solo training MVP (#127)

One person can now launch a local Deathmatch with three AI participants and 24 social civilians, without multiplayer services. For the simplest proof use `python scripts/solo-training.py --character merchant --palette 6` (browser, .NET 10 SDK). For native presentation after generating the vertical map, use `scripts/unreal-dev.ps1 play-training -TrainingCharacter merchant -TrainingPalette 6`; optionally add -Skinned -Sound after importing GeneratedSocial and audio. The standalone host uses managed reference collision, not the native spatial worker. See [solo training guide](../../docs/solo-training.md) for controls, constraints and verification.

## Native packaged game MVP (#129)
Use `scripts/start-maskyr.ps1 -BuildPackage` to prepare assets, cook/package Win64 Development, start the Compose stack and launch the actual game. Existing packaged binaries can be supplied with -GameExe; -ServerOnly starts just services. Training is selected inside Unreal's main menu and uses the managed authoritative training service on local Docker port 8099. See [native game MVP](../../docs/native-game-mvp.md) for prerequisites, controls and explicit release-game-v* tag workflow. Actual native package and human playtest remain required.

## Native presentation polish (#132)
After generating canonical vertical geometry, use `scripts/unreal-dev.ps1 dress-vertical` for audited surface-only district dressing. Packaging runs this step automatically. The native menu previews all eight selected appearances; the match uses mouse orbit/wheel zoom, contextual HUD, score feedback and common animation/footstep presentation. F9 requests a screenshot. See [native client presentation](../../docs/native-client-presentation.md) for required visual review; source changes are not a native render result.

## Native art revision 2 (#133)
The current expanded asset root is GeneratedSocialV2 (previous GeneratedSocial preserved), with eight refined original meshes, 21 shared joints, 13 clips, 31 rotation samples per track, source-hash provenance and separate textile materials. Generate materials before import. Native menu graphics options, mesh-derived target portraits, private parry/audio feedback and bounded sprint dust are implemented in source. See docs/native-art-revision-2.md for packaging, options and actual native capture gate. No native render or performance acceptance implied.
