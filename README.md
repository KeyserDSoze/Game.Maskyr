# MASKYR

**Trust no one.**

Maskyr is an original online social-stealth PvP game: blend into crowds, read behavior, deceive rivals and strike without exposing yourself.

Matches are played on the [Piazza del Pavone](docs/piazza-del-pavone.md).

## First playable vertical slice

- One original district and eight selectable original appearances in the local social-v2 study; four participants. Visual approval is still pending.
- Configurable crowd density; believable NPCs and indistinguishable presentation.
- Modular game modes and skills; Deathmatch is the proposed first mode.
- Social sign-in, matchmaking, authoritative matches and persistent player progression.
- Positive XP for completed wins and losses, with greater rewards for wins; levels unlock characters and skills.
- Italian and English from day one; immersive spatial audio, soundscape and accessible subtitles.
- Visual ambition comparable to Assassin's Creed-era reference quality, subject to explicit art reviews and performance validation; original/licensed assets only.

## Engineering

Unreal Engine 5.9 is the actual game client and native spatial-engine direction; Unity remains a reference prototype. ASP.NET Core **.NET 10** control plane; PostgreSQL; local Docker Compose. Unity's own supported runtime is separate from .NET 10. DDD repository layout inspired by [Rystem.CommunicationServices](https://github.com/KeyserDSoze/Rystem.CommunicationServices).

Read [AGENTS.md](AGENTS.md), [architecture](docs/architecture.md), [game design](docs/game-design.md), [testing](docs/testing.md), [ADR 0001](adr/0001-foundation.md) and [local development](scripts/README.md).

## Current playable target

The Win64 Unreal Development package is the intended game, with Docker-hosted one-human/three-AI Deathmatch training, a selectable 4/6/8-look crowd, three AI policies, native menu/graphics options and a terminal-only local scorecard. See [native Windows MVP](docs/native-game-mvp.md), [art revision 2](docs/native-art-revision-2.md) and [training policies and capture](docs/native-training-review.md). The managed reference simulation and transport have targeted CI coverage; actual Unreal compilation, packaging, screenshots, human playtest, integrated authenticated multiplayer and release approval remain gates. The browser overhead view is diagnostic only.

## Play Maskyr on Windows

Requirements: Windows 10/11 x64, Unreal Engine 5.9 (Epic Games Launcher), Visual Studio Build Tools 2026 with C++ and Windows 11 SDK plus .NET Framework 4.8 SDK, .NET 10 SDK, Python 3, Docker Desktop (running), Blender 4.5 LTS (for packaging), and the Pillow Python package (`py -m pip install pillow`).

Graphics card: bounced light and reflections (Lumen) need DirectX 12 with Shader Model 6, about a GeForce GTX 1070 or better. Older cards start on DirectX 11 without them ([ADR 0151](adr/0151-lumen-that-runs.md)).

Set the paths once per PowerShell session (adjust to your installs):

```powershell
$env:UNREAL_ENGINE_ROOT = 'C:\Users\<you>\Epic Games\UE_5.9'
$env:MASKYR_BLENDER = 'C:\Program Files\Blender Foundation\Blender 4.5\blender.exe'
```

Optional CC0 art (Quaternius and ambientCG, downloaded into the git-ignored `art/local/`; without them the project-authored baseline is packaged):

```powershell
.\scripts\fetch-maskyr-renaissance-assets.ps1
.\scripts\fetch-maskyr-character-assets.ps1
$env:MASKYR_RENAISSANCE_KIT = "$PWD\art\local\renaissance\Quaternius\Medieval Village MegaKit[Standard]\FBX"
$env:MASKYR_DISTRICT_CC0_MANIFEST = "$PWD\art\local\renaissance\textures\manifest.json"
```

Compile check only (editor and game client; the `MaskyrServer` target is not supported by the binary Unreal 5.9 install):

```powershell
.\scripts\unreal-dev.ps1 build
```

Build the package and start the local services, then open the game. Sign in with the test account `user1` / `user1`, create your own (no email), or choose the local test without an account. Add `-Lan` to play with friends on your network through a room code (see [docs/native-game-mvp.md](docs/native-game-mvp.md#playing-with-friends)):

```powershell
.\scripts\start-maskyr.ps1 -BuildPackage
```

Rebuild graphics (materials, audio, map, dressing, cooked output) after any presentation change:

```powershell
.\scripts\start-maskyr.ps1 -RebuildGraphics
```

The first graphics rebuild downloads the piazza's photographic surfaces (Poly Haven, CC0, about 50 MB) into `art/local/surfaces/`; without a connection it packages the plain ones. `$env:MASKYR_PIAZZA_SURFACES='baseline'` skips them.

It also downloads the piazza's 3D props (Poly Haven, CC0, about 30 MB) into `art/local/models/` and prepares them with Blender (`MASKYR_BLENDER`); `$env:MASKYR_PIAZZA_MODELS='baseline'` keeps the plain shapes. To look at the dressed piazza without the engine (approximate light and materials): `blender --background --factory-startup --python scripts/preview-piazza.py -- <layout.json> <output dir>`.

Add `-RebuildCharacters` only when the glTF character or animation sources changed. Start with an existing package instead of rebuilding:

```powershell
.\scripts\start-maskyr.ps1 -GameExe '.\dist\current\Windows\Maskyr.exe'
```

Stop the services with `.\scripts\stop-maskyr.ps1`. Packages are written under `dist/` with a unique version; an existing package is never overwritten.

## Foundation history

Engineering foundation in progress: ASP.NET Core health endpoints, PostgreSQL probe, local API/database Docker Compose, xUnit domain, HTTP and PostgreSQL integration tests and backend CI are committed. Build/test evidence is tracked in GitHub Actions and issues #11, #12 and #30. Player UUID persistence, versioned schema migration and JWT bearer validation are implemented; an opt-in local Keycloak OIDC stack and versioned progression rules are implemented; full social OAuth login, a playable Unity build and authoritative match-server integration remain pending. PostgreSQL XP ledger and authenticated progression read API are implemented; verification is tracked in CI.

### Run the current backend slice locally

- Linux/macOS: `bash scripts/start.sh`; Windows: `./scripts/start.ps1`.
- API: `http://localhost:8080/health/live` and `http://localhost:8080/health/ready`.
- .NET 10 tests: `bash scripts/test.sh` or `./scripts/test.ps1`.
- Isolated real PostgreSQL outage/recovery test: `bash scripts/smoke.sh`.
- [Backend CI](https://github.com/KeyserDSoze/Game.Maskyr/actions/workflows/backend.yml) records actual build, test and Docker results.

### On-demand GitHub Actions

Ordinary feature pushes to `main` do not start GitHub Actions. End each development session with an explicit build-only checkpoint: push a unique `build-*` tag or change `.github/build-checkpoint.txt` on main. Full test suites remain opt-in; when requested, change `.github/test-backend-checkpoint.txt` and/or `.github/test-unity-checkpoint.txt` on main (unique marker per run), or create and push a new test tag on the selected main commit:

```bash
git switch main
git pull --ff-only
git tag test-backend-001
git push origin refs/tags/test-backend-001
```

Use `build-001` for restore and compilation only (including .NET test assemblies, without running tests), `test-unity-001` for the licensed Unity suite, or `test-all-001` for both full suites. Choose a unique suffix for each verification checkpoint and push only the intended tag. Other tags do not start these workflows. The Unity runner still requires a trusted licensed editor. No test tag is created automatically. See [testing](docs/testing.md#on-demand-github-actions).

Track [features and stories](https://github.com/KeyserDSoze/Game.Maskyr/issues). Work directly on main, test first, record evidence, update issue tracking.

### Optional local identity provider
The game signs in with its own local accounts ([ADR 0148](adr/0148-local-accounts-start-screen-and-home.md)) and does not need this. To exercise OIDC sign-in, stop the normal local stack first, then run `bash scripts/identity.sh start` or `./scripts/identity.ps1 start`. Run `python3 scripts/local-login.py` (Windows: `py -3 scripts/local-login.py`) to exercise the real browser authorization-code + PKCE flow with the disposable test realm. See [local scripts](scripts/README.md) for accounts, ports and security boundaries. See [progression](docs/progression.md) for draft XP and unlocks.

### Unity foundation
Open `src/unity` in Unity Hub with editor 6000.0.62f1. See [Unity setup](src/unity/README.md), [art direction](docs/art-direction.md) and [ADR 0006](adr/0006-unity-bootstrap.md). The offline development courtyard is generated by an editor menu; final assets, HDRP activation, networking and Unity execution evidence are pending.

The development courtyard now includes a configurable seeded offline crowd and a local proximity/pace blending indicator. See [Crowd simulation](docs/crowd-simulation.md). Unity execution is not yet verified.

Portable Deathmatch score/target/timing rules and starter skill cooldowns are implemented; see [match rules](docs/match-rules.md). Offline practice HUD exercises timers only; no full match or real ability effects yet.

Offline Deathmatch practice scene adapter: one local player, three simple bots, role-agnostic strike selection, target-color hint, score, timer and respawn. See [practice](docs/deathmatch-practice.md). No playable build has been verified in Unity yet.

First original environment art-study generator: [The Hollow City](docs/hollow-city-art-study.md). Separate scene, procedural architecture and spatial fountain audio; generated assets, HDRP activation and visual verification pending licensed Unity execution.

Four original role-independent articulated avatar prototypes with distance-driven locomotion: [character pipeline](docs/character-pipeline.md). No final skinned models or verified Unity output yet.

### Local multiplayer foundation
Persistent four-player queue, one-use match tickets, 30 Hz portable simulation, separate development-only WebSocket harness and Unity native-client preview. Run `bash scripts/multiplayer.sh start` or `./scripts/multiplayer.ps1 start`; see [multiplayer foundation](docs/multiplayer-foundation.md). Not the production Unity dedicated server; no real XP from practice.

### Dedicated worker and skill sandbox
Dedicated Windows/Linux build scripts, shared collision world and crowd navigation graph, eight server-owned practice skill effects, localized profile and saved loadout UI, persistent authenticated loadouts. Practice remains non-rewarding, ranked admission not connected. See [scene worker](docs/scene-worker.md), [benchmark](docs/crowd-benchmark.md), ADRs 0016–0020. Unity editor/build and visual verification pending.

### Network visual presentation
Original geometry-aligned Hollow City network courtyard, procedural material maps, optional configured HDRP lighting, shared articulated avatars, spatial sound and smoke particles, local presentation settings and a separate art review scene. See [visual review](docs/visual-review.md). Native Unity import/build and visual/audio/performance approval pending.

### Practice mode expansion and history
Deathmatch, Wanted, Assassinate and two-round Manhunt, mode-isolated practice queues and private invite-code lobbies, bilingual mode selection, private recent match history and lifetime mode statistics with durable final practice scores, ranked loadout pinning preparation and seeded civilian dwell/pace. Practice never grants XP. Ranked remains closed to public allocation and result submission. Rebuild gateway and Unity worker for private bridge v4; native Unity verification pending.

### Competitive preparation and reconnection
Scoped internal ranked run grants, explicit start/terminal-tick proof, worker-restricted loadouts, immutable optional competitive season windows and private standing points. Ranked queue and result ingress remain disabled. Optional practice reconnect via `MASKYR_RECONNECT_SECONDS=15` before the multiplayer start script; default abort behavior unchanged. Rebuild gateway and dedicated worker for private bridge v5. See ADR 0030–0033.

## Unreal Engine 5.9 migration
Unreal is the new client/spatial-engine direction, with Unity kept as a reference. The managed UnrealWorker loads a source-built native Unreal DLL directly via a versioned C ABI behind IArenaWorld; the existing gateway starts one isolated managed process per room, retaining .NET rules, authenticated scene bridge v5, public protocol, API and database. Embedded Win64 native startup is experimental and not verified. See [Unreal setup](src/unreal/README.md) and [ADR 0074](adr/0074-unreal-embedded-worker.md). No playable Unreal client or final art claim yet.

### Local Unreal practice preview
See [Unreal README](src/unreal/README.md). With UE 5.9 configured and the existing local multiplayer stack running, `./scripts/unreal-dev.ps1 play-local -Mode deathmatch` builds the editor and launches four disposable OIDC practice clients. This is a source prototype; native compile and rendering acceptance remain pending.
