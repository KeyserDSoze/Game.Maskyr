# Maskyr — native Windows MVP

The actual game is the Unreal Win64 client. The overhead browser prototype remains only a diagnostic for gameplay rules; it is not Unreal or the release target. The packaged game opens on a sign-in screen with local accounts (no email, no browser) and an account-free Local Test. It does everything itself: no companion program. All five modes (Deathmatch, Contract, Wanted, Assassinate, Manhunt) are played in the Renaissance Hollow District, against three AI opponents or with up to three friends in a room.

## Build and launch locally

Prerequisites for building from source: Windows x64, Unreal Engine 5.9, Visual Studio C++ toolchain supported by UE, .NET 10 SDK, Python 3, Blender, and Docker Desktop/Compose v2. After a successful build, players using the portable game archive do not need Unreal Editor, Blender or a C++ compiler. They still need the local server stack for this MVP.

```powershell
git pull origin main
$env:UNREAL_ENGINE_ROOT = 'C:\Epic Games\UE_5.9'
$env:MASKYR_BLENDER = 'C:\Program Files\Blender Foundation\Blender 4.5\blender.exe'
.\scripts\start-maskyr.ps1 -BuildPackage
```

Set the paths to the actual local installations. This prepares materials, audio, the generated map, eight skinned meshes and thirteen clips; packages Win64 Development using UAT; archives the build and SHA-256; starts the full local Compose configuration; and opens Maskyr. Package generation deliberately refuses to overwrite an existing output or conflicting generated assets. Use a fresh version/output or clean generated workspace if necessary. Actual engine packaging must succeed before a game executable is available.

The optional CC0 presentation pass is enabled when `MASKYR_RENAISSANCE_KIT` points to the locally downloaded Quaternius Standard FBX directory and `MASKYR_DISTRICT_CC0_MANIFEST` points to the generated ambientCG manifest. `scripts\fetch-maskyr-renaissance-assets.ps1` prepares both under ignored `art/local/renaissance/`; the public repository contains no third-party binary payload. If either is not configured, packaging follows the original project-authored baseline and fails closed when evidence becomes stale.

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
docker compose -f scripts/compose.yaml -f scripts/compose.game.yaml up -d --build --wait --wait-timeout 180
```

The stack includes PostgreSQL, migrations, the `user1` test account, the API, and a dedicated training simulation service on 127.0.0.1:8099. The training service has its own Compose bridge and shares one internal network with the API, only to save finished matches. To save them when starting Compose by hand, set `MASKYR_MATCH_SERVER_KEY` to a random value of at least 32 characters first; `start-maskyr.ps1` creates one. Training does not require an account. The authenticated multiplayer match harness remains its existing separate development workflow; it is **not** yet a packaged-menu option. This game server is local by default: Docker publishes on the host loopback, uses a dedicated network, rejects browser Origin and forwarded headers, and admits players only with expiring one-use tickets. Playing with friends opens it to your own network with `-Lan` (below). Never expose it on the internet or treat it as an authenticated public server.

## Playing with friends

```powershell
# Once, from an elevated PowerShell, so friends' PCs can reach this one on a private network.
.\scripts\setup-maskyr-firewall.ps1 -Lan
# Then start the server and the game.
.\scripts\start-maskyr.ps1 -Lan
```

The script prints this PC's addresses. A friend only needs the packaged game (the `.zip` under `dist/`): they run `Maskyr.exe`, write that address under **Server address** on the start screen, then sign in, create an account or play as a guest. On the Play screen one player presses **Create a room** and tells the code; the others write it and press **Join**. The host chooses mode, difficulty and looks and presses the start button; each player chooses their own character. The computer plays the empty seats and takes over from anyone who leaves. After the match the room stays open.

Without `-Lan` only this PC can reach the server, and running `setup-maskyr-firewall.ps1` without `-Lan` removes the firewall permission. The connection is plain HTTP and the test account `user1` / `user1` works for anyone on the network: use it on your home network only, never on public Wi-Fi or forwarded to the internet. See [ADR 0149](../adr/0149-standalone-game-and-friend-rooms.md). With the stack running, `node scripts/smoke-rooms.mjs` checks a room with two players; `--full-match` plays the eight minutes and reads both saved results. Set `MASKYR_SERVER` to the PC's network address to check the way a friend connects.

## In-game flow

`start-maskyr.ps1` opens the start screen. Sign in (`user1` / `user1`), create an account (name of 3 to 20 letters, digits, dot, dash or underscore; password of 8 to 64 characters), or play the local test without one. The home has Play, Profile, Statistics, History, Settings and Account; a guest has Play, Settings and Account. Change language from the start screen or with L in Settings. A signed-in player's finished matches appear in Statistics and History, without XP. The game signs in to the server itself; the session token stays in its memory and is revoked on sign-out and when the game closes. See [ADR 0148](../adr/0148-local-accounts-start-screen-and-home.md). A match contains four players (people or AI), 24 street civilians, 15 shopkeepers and the existing social mechanics. WASD moves, Shift runs, Space jumps or climbs, C drops from a ledge, R uses any nearby traversal link, E strikes and F parries. ESC during play returns to Home, as does Enter on the end screen. At completion the native client requests the matching terminal four-slot scorecard; tied ranks are explicit and a failed lookup never invents scores (R retries up to three requests). Running `Maskyr.exe` directly is the normal way to play; the Python companion (`scripts/unreal-menu.py`) is only for the editor's development menu and the home capture script. See [training policies and capture](native-training-review.md).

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
Packaging can apply the deterministic facade/paving pass plus the collision-free Quaternius Renaissance layer: two accessible houses, connected perimeter facades, roofs, chimneys, balconies, shutters, market props and visible traversal anchors. Authoritative collision remains the original 33 boxes and 16 links. The native menu previews the selected character; mouse orbit, wheel zoom, contextual climb/drop HUD, phase-continuous locomotion, bounded strike camera framing and spatial footsteps are implemented in source. F9 requests a local screenshot. See [native client presentation](native-client-presentation.md) for reproduction and visual acceptance gates. Actual native compilation/cook/playtest remains required.

## Native art revision 2 (#133)
The current expanded asset root is GeneratedSocialV2 (previous GeneratedSocial preserved), with eight refined original meshes, 21 shared joints, 13 clips, 31 rotation samples per track, source-hash provenance and separate textile materials. Generate materials before import. Native menu graphics options, mesh-derived target portraits, private parry/audio feedback and bounded sprint dust are implemented in source. See docs/native-art-revision-2.md for packaging, options and actual native capture gate. No native render or performance acceptance implied.
