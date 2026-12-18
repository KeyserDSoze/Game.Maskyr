# Native art revision 2 — client polish

The actual game remains the Unreal Win64 client. This increment changes art sources and local rendering/audio/UI only, not the authoritative backend, collision, role visibility or AI rules.

## Character artwork
All eight original appearances have more fitted garment details, cuff and boot seams, facial anatomy and differentiated facial hair. The nine glTF sources are regenerated deterministically; the 21-joint topology/bind positions and shared clip names remain unchanged. Mesh budgets are 5,579–6,276 vertices each (previously 3,357–4,054); all fit the existing character envelope. Each rotation track now uses 31 samples, including a revised strike preparation/extension/recovery. These are authored procedural models and motion, not scans, mocap, full blend-space transitions, IK or final cinematic assassinations.

The expanded editor import uses **GeneratedSocialV2** for meshes and animations; GeneratedSocial and GeneratedAlpha are not overwritten. Import creates material instances based on actual named glTF palettes; cloth uses a distinct textile graph, while skin/hair/leather/hardware retain plain PBR parameters. Material slot name correspondence is validated; an unrecognized or ambiguous imported slot fails instead of assigning the wrong palette. The report hashes all nine glTF sources; native package checks these hashes and required asset paths. Do not copy stale generated assets without the matching report.

## Surface and atmosphere
Three original tileable 256x256 families (limestone, timber, textile), each with color, normal and roughness PNGs, generated from periodic functions. Versioned material graphs and scalar UV tile parameters; the district overlay pass uses the stone/timber/fabric families. This is not a new city layout, photogrammetry, or physically calibrated real-world material capture. Existing 33 canonical boxes and 386 decorative overlays remain. Up to 24 short-lived instanced dust puffs respond to public grounded sprint strides; the low graphics preset disables them. No collision or hidden participant-role fields.

## HUD and options
The native main menu supports mouse clicks and keyboard input. Character arrows, palette, difficulty, Start, Options and Exit are shared responsive hit targets. O opens settings, where 1/2/3 select low/medium/high scalability, F cycles 30/60/120/unlimited FPS cap, V toggles VSync, M cycles mouse sensitivity and H toggles the controls legend. Escape returns. The menu shows the cursor and game-only input resumes after a successful start. Settings persist locally; default is high, 60 FPS and VSync on. A menu-only fill light and full-body three-quarter camera improve preview readability, but the procedural district and authored preview remain prototype art pending human visual approval. The HUD uses eight original software-rasterized portraits from the glTF rest meshes (160x192, not Unreal screenshots), preserving the target appearance clue. Private incoming-attack countdown is derived from the own authoritative deadline, not a guessed combat outcome. Added four original nonverbal short audio cues (incoming attack, score gain/loss, observed swing), bounded voice pools and visible spatial swing playback. No blood/gore or fabricated successful kills.

## Reproduce / package
```powershell
git pull origin main
.\scripts\start-maskyr.ps1 -BuildPackage -Version 0.1.0-alpha.3
```
Requirements unchanged (UE 5.9, Visual Studio, .NET 10, Python, Blender, Docker). Package generates materials/portraits/audio, applies the canonical dressing, imports the new pack and checks evidence. If manually importing, run generate-materials first and use a clean generated revision-two directory. Existing asset folders are never silently deleted or overwritten. If a generated pack predates the matching source-hash report, preserve it and use a clean generated workspace.

## Native capture gate
After packaging, run:
```powershell
.\scripts\capture-native-menu.ps1 -GameExe 'C:\Games\Maskyr\Windows\Maskyr.exe' -Resolution 1280x720
```
Repeat with -Resolution 1920x1080. The Development client supports an explicit local review-only capture flag, selects each character, waits for menu preview and writes a PNG. The script checks resolution, file signature, size, eight distinct hashes and executable hash. Capture evidence does not establish visual approval: inspect images, clipping, skin/fabric, read HUD, and play two full training sessions. Actual match screenshots still F9; frame-time profiling and GPU/CPU baseline still required.

Workflow test-native-client.yml is triggered only by a deliberately pushed test-client-* tag, not ordinary main commits and not a release. It runs native tests, packages the real executable, captures menus at two resolutions and uploads evidence. Requires configured Windows UE runner and working rendering display/GPU. No tag created here. Source checkpoint verifies generated glTF, materials, audio, portraits, paths and script syntax on Linux. Native compile, editor imports, packaged screenshots, gameplay and performance are unverified until real engine execution.


## Follow-up native review (#134, #137)
Public strike animation now samples the authored .66 extension at the observed nine-tick telegraph deadline, with a six-tick cosmetic recovery only after a normal-duration observed windup. A short cancellation, stun, hidden body, non-grounded motion or large frame gap resets it. There is no inferred victim role, hit or kill. This is timing alignment, not an Unreal blend-space, IK or cinematic finish. The explicit test-client-* workflow now additionally attempts two real training gameplay captures with validated acknowledgement/displacement and skinned-crowd evidence; see native-training-review.md. No actual packaged evidence is implied before the configured Windows runner executes.
