# Maskyr — native Windows MVP

The actual game is the Unreal Win64 client. The overhead browser prototype remains only a diagnostic for gameplay rules; it is not Unreal or the release target. The current native menu provides Training (Deathmatch, one human and three AI opponents) in the Hollow District. Other online modes are not exposed in this packaged menu yet.

## Build and launch locally

Prerequisites for building from source: Windows x64, Unreal Engine 5.9, Visual Studio C++ toolchain supported by UE, .NET 10 SDK, Python 3, Blender, and Docker Desktop/Compose v2. After a successful build, players using the portable game archive do not need Unreal Editor, Blender or a C++ compiler. They still need the local server stack for this MVP.

```powershell
git pull origin main
$env:UNREAL_ENGINE_ROOT = 'C:\Epic Games\UE_5.9'
$env:MASKYR_BLENDER = 'C:\Program Files\Blender Foundation\Blender 4.5\blender.exe'
.\scripts\start-maskyr.ps1 -BuildPackage
```

Set the paths to the actual local installations. This prepares original materials, audio, generated map, eight skinned meshes and thirteen clips; packages Win64 Development using UAT; archives the build and SHA-256; starts the full local Compose configuration and opens the packaged Maskyr.exe. Package generation deliberately refuses to overwrite an existing output or conflicting generated assets. Use a fresh version/output or clean generated workspace if necessary. Actual engine packaging must succeed before a game executable is available.

After a graphics change on `main`, use the explicit clean graphics path:

```powershell
.\scripts\start-maskyr.ps1 -RebuildGraphics
```

It implies packaging, uses a unique timestamped version when `-Version` is omitted, and rebuilds generated materials/surfaces, the district map, cooked output and Derived Data Cache without deleting `Binaries`, `Intermediate`, source or authored assets. Add `-RebuildCharacters` only when glTF character/animation sources changed. `.\scripts\prepare-maskyr-graphics.ps1 -DryRun` shows the cleanup plan without changing files.

If the package already exists (or was downloaded from a release):

```powershell
.\scripts\start-maskyr.ps1 -GameExe 'C:\Games\Maskyr\Windows\Maskyr.exe'
```

Start services alone / stop services:

```powershell
.\scripts\start-maskyr.ps1 -ServerOnly
.\scripts\stop-maskyr.ps1
```

Equivalent Compose command from root:

```powershell
docker compose -f scripts/compose.yaml -f scripts/compose.identity.yaml -f scripts/compose.game.yaml up -d --build --wait --wait-timeout 180
```

The stack includes PostgreSQL, migrations, API, local Keycloak and its database, plus a dedicated training simulation service on 127.0.0.1:8099, isolated on its own Compose bridge. Training does not require an account or persistence, but the other services are available for the ongoing multiplayer integration. The authenticated multiplayer match harness remains its existing separate development workflow; it is **not** yet a packaged-menu option. This training service is intentionally local-only: Docker publishes on the host loopback, uses a dedicated network, rejects browser Origin and forwarded headers, and allocates only one session with an expiring one-use ticket. Do not expose it on a public interface or treat it as an authenticated remote server.

## In-game flow

Open Maskyr.exe, use Left/Right for character, P for 4/6/8 distinct looks, D for Beginner/Standard/Expert, O for options and Enter to launch Training. Local choices persist (not account unlocks). The match contains three AI players, 24 civilians and the existing social mechanics. ESC during play leaves the match; Enter on the end screen returns to the main menu. Start again without restarting Docker. At completion the native client requests the matching terminal four-slot scorecard; tied ranks are explicit and a failed lookup never invents scores (R retries up to three requests). Multiplayer login/lobby and persistent competitive leaderboard remain subsequent work. See [training policies and capture](native-training-review.md).

The client is Unreal, while the Docker-hosted authoritative simulation currently uses the existing managed reference collision world; native Chaos simulation in a Linux server container is not implemented. The previous native Windows worker remains a separate verification path.

## Package and release

Local packaging only (does not start containers):

```powershell
.\scripts\package-maskyr.ps1 -Version 0.1.0-alpha.1
```

Output under dist/Maskyr-0.1.0-alpha.1-Win64 plus .zip and .zip.sha256. UAT includes the runtime prerequisite installer when available; the ZIP is a portable Windows distribution, not a signed MSI or Setup.exe.

GitHub Actions workflow release-game.yml runs only on a push of a tag matching release-game-v*. It requires a trusted self-hosted Windows runner labeled unreal-maskyr with UE 5.9, Blender, Python, .NET and Visual Studio configured. It packages and uploads a ZIP/checksum, then creates a **draft prerelease** for manual review. No tag or release is created by ordinary main commits. Once the native build and playtest are accepted, explicitly create a tag, e.g.:

```powershell
git tag -a release-game-v0.1.0-alpha.1 -m "Maskyr first Windows preview"
git push origin release-game-v0.1.0-alpha.1
```

Do not tag just to run tests: use test-game-* or .github/test-game-checkpoint.txt for the dedicated local service verification. Native tests and release packaging are separate from that managed/Docker checkpoint.

## Future web target

UE 5.9 has experimental Wasm/WebGPU support, requiring a compatible source build and browser renderer/toolchain. This is a separate future portability investigation (static hosting for packaged assets, HTTPS and suitable isolation headers, backend networking). Pixel Streaming instead runs UE remotely on a GPU. Neither replaces the Win64 MVP.

## Presentation increment
Packaging also applies the deterministic facade/paving dressing pass. The native menu previews the selected character; mouse orbit, wheel zoom, contextual HUD, phase-continuous locomotion and spatial footsteps are now implemented in source. F9 requests a local screenshot. See [native client presentation](native-client-presentation.md) for reproduction and visual acceptance gates. Actual native compilation/cook/playtest remains required.

## Native art revision 2 (#133)
The current expanded asset root is GeneratedSocialV2 (previous GeneratedSocial preserved), with eight refined original meshes, 21 shared joints, 13 clips, 31 rotation samples per track, source-hash provenance and separate textile materials. Generate materials before import. Native menu graphics options, mesh-derived target portraits, private parry/audio feedback and bounded sprint dust are implemented in source. See docs/native-art-revision-2.md for packaging, options and actual native capture gate. No native render or performance acceptance implied.
