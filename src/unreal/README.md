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

Native test checks sweep, blocked placement, visibility and line trace in a real game world. The graphical generator creates versioned /Game/Generated/MaskyrReviewV1 with three ScreenshotFunctionalTest actors: overview, courtyard and four study silhouettes. It refuses to overwrite an existing generated map; regenerate only in a clean workspace or explicitly remove that disposable map. Graphical tests run with a real renderer, 1280x720, fixed camera/exposure settings; no NullRHI. The report gate requires actual successful named tests; a missing/failed report is not green.

First run generates candidate captures. Inspect them using Unreal Screenshot Comparison, approve only manually reviewed platform/RHI-specific ground truths, record engine version, GPU, driver, quality settings and commit. Store approved screenshot baselines as project source assets under the engine's expected comparison path (verify with the installed engine); never automatically accept a new image. Until a reviewed baseline exists, comparison acceptance remains pending. Save incoming/diff images and JSON reports. No visual, performance or native execution evidence exists yet. The workflow is opt-in via test-unreal-* / test-all-* or the explicit marker. Self-hosted runner: windows, unreal-maskyr, UE 5.9 source build, compiler and real GPU. Do not run graphical tests from a non-interactive service without GPU access.

Next: prove DLL lifecycle with real engine, native bridge integration and 100/200/300-agent profiling, implement Unreal OIDC/HTTP/WebSocket client and snapshot presentation, replace study geometry and character meshes with original/licensed assets, validate role privacy and latency. 

## Direct DLL probe and crowd measurement
After worker-build, set MASKYR_UNREAL_LIBRARY to the actual staged DLL and run `./scripts/unreal-dev.ps1 probe-library`. This is a separate one-shot managed process that really initializes Unreal, checks blocked movement/placement/line and visibility, pumps and shuts down the engine. `./scripts/unreal-dev.ps1 benchmark-library` launches three independent processes for 100/200/300 agents, with 60 warm-up and 300 timed ticks, reports p50/p95/max, ticks over 33.3ms and process working set. Timing includes engine pump, C# step and frame capture, excludes gateway transport; no target performance claim. The runner must set MASKYR_UNREAL_LIBRARY to the actual built/staged DLL. The full verification fails if that file or startup is missing. No test or benchmark executed yet.
