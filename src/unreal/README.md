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
Build/publish UnrealWorker and the MaskyrLibrary target, stage the engine/project dependencies according to the actual build, check that the DLL exports UELibrary_InitW/Tick/Shutdown and Maskyr_ABI/Begin/End/AddBox/Register/Move/Place/Visible/Line (dumpbin /exports). Set absolute paths:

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

The launcher builds MaskyrEditor before obtaining credentials, authenticates the four disposable local OIDC identities through the existing PKCE helper, creates a private practice lobby, starts it as owner, verifies the same assigned match and four distinct slots, and launches four 640x360 windows. Each process receives only its own fresh ticket in its private environment; tickets are not CLI arguments or URLs. The client clears its ticket environment after reading, sends the hello only once, and accepts only loopback practice connections. Warm the editor and shader cache before the first match: the existing 45-second admission ticket lifetime is unchanged and a cold editor start may exceed it. Do not use real accounts or production endpoints. Closing a window or Ctrl+C terminates the launcher group; server closure/lease remains authoritative. The flat provider is sufficient for the first smoke. Explicitly configure the embedded provider as described above to exercise actual Unreal collision when its DLL has been validated.

Controls: WASD (world axes), E strike, 1–8 ability intent. Inactive windows send neutral input. Localized status shows score, clock, contract appearance and timer, or own Manhunt team/role/round. All public entities use shared instanced articulated prototype anatomy and four public appearance palettes; the camera follows the own entity without local authoritative movement. Smoke uses a public boundary and optional generated translucent study wisps, not a validated final occluding effect. No prediction, ranked, reconnect, complete skill HUD, in-editor OIDC UI, audio or final art. Rendering and actual native four-client play are still unverified.

The native report gate requires both Maskyr.Native.WorldCollision and Maskyr.Native.PracticeWire. The portable launcher contract tests are in scripts/test-unreal-local.py and run with the next backend suite. No native test was executed for this increment.

## Art and audio increment — V2 (#91–#94)
The live client and screenshot maps use AMaskyrStudyStage: instanced primitive meshes grouped by shape/material, no client collision, original four articulated rigid anatomy studies, speed-filtered gait, public-ID seeded idle gestures and distance hysteresis (11/14m). The courtyard includes 480 paving tiles, facade trim, decorative non-traversable arch panels, market counters and layered fountain. Generated materials provide color, roughness and metallic parameters; they are not final textured PBR maps. Built-in material fallback is a study only; smoke requires its translucent generated material. At most 12 wisps per public cloud; no owner or hidden role. The HUD uses private authoritative cooldowns and statuses; own reveal only. Audio synthesizes six original 24kHz mono WAV studies, three footstep variants and three non-vocal ambience loops. Spatial footsteps use rendered distance, reset on discontinuities, and nearest-first selection up to 12 concurrent voices. No measured audio/visual fairness claim.

    .\scripts\unreal-dev.ps1 generate-materials
    .\scripts\unreal-dev.ps1 generate-audio
    .\scripts\unreal-dev.ps1 generate-review
    .\scripts\unreal-dev.ps1 play-review
    .\scripts\unreal-dev.ps1 play-local -Mode deathmatch -Sound

Generate materials/audio before play for the intended studies; the audio option enables only the primary local window. The review maps are generated, not committed. The visual job is independent of the embedded DLL job, with strict warning rejection (including new baseline warnings). Native report requires WorldCollision, PracticeWire, ArtStudy and AudioStudy. Seven visual comparisons use shared live rendering code, fixed cameras and a deterministic 100-body study. This is not a measured 100-agent gameplay benchmark. See docs/unreal-presentation.md.

A separate Unreal compilation-only workflow is available on unique build-unreal-* tags or explicit .github/build-unreal-checkpoint.txt changes, once the self-hosted Windows runner is configured. The ordinary .NET checkpoint additionally syntax-compiles Python sources without executing tests. No native build evidence or reviewed images yet.
