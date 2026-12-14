# Network visual and audio review

## Preparation

Open the pinned Unity 6000.0.62f1 project and resolve its manifest. For HDRP, run the HDRP Wizard and configure project resources/quality levels; the explicit Maskyr > Graphics > Apply selected configured HDRP asset menu only sets default/current quality. Do not mix Built-in generated materials with HDRP. Generated network assets live under Assets/Maskyr/GeneratedNetworkArt/BuiltIn-v1 or HDRP-v1. The network arena generator creates a new versioned scene without overwriting earlier scenes. No generated asset binaries have been committed in this increment.

Run scripts/unity-art-audit.sh (or unity-art-audit.ps1) with UNITY_EDITOR to generate and check asset structure. The audit compares collider count, centers, size and rotation to ArenaLayout, checks all visible material references, PBR map assignments, avatar palette, transparent smoke material and three ambient layers. This is not a render test and cannot approve shader quality.

## Manual capture

Select Maskyr > Graphics > Create network art review scene. This separate scene reuses the actual network courtyard prefab, palette and lighting, and places all four original procedural archetypes. Play with a graphical editor. Tab cycles five fixed cameras; F8 captures an image without the review overlay to Application.persistentDataPath/ArtReview. Wait for the on-screen path, which is shown only when the file exists. No login or match required.

Record renderer, Unity version, GPU/driver, resolution (start at 1920x1080), quality level, date, and scene/commit. Capture arrival, facade, market, fountain and characters. Compare Built-in and configured HDRP only as separate baselines. Review shader errors/pink materials, texture seams, normal orientation, exposure, shadows, geometry occlusion, silhouettes and LODs. Observe real network smoke; check density does not create unfair visibility discrepancies. Listen to water/wind/market rustle and shared footsteps with volume settings and no role-specific cues. Use a graphical runner and record Profiler/Frame Debugger evidence, not the headless audit. Review four real native clients and the dedicated worker before calling the visual slice playable.

No captures, GPU numbers or art approval yet. Current geometry and sounds are procedural study assets, not final AAA or Brotherhood/Revelations quality. See #7 #23 #24 #28 #30.

Latest network scene generator version: V6; art review scene V2. The review scene serializes the shared palette and the editor explicitly validates generated HDRP materials. Earlier generated scenes remain untouched. Re-run the audit after any manual material migration.

## Bounded spatial footstep requests
The existing twelve spatial voices now receive at most twelve pending requests per frame, selected by nearest squared listener distance and public entity ID (geometry/speed tie-break only). Nonfinite, out-of-range or invalid-speed requests are discarded. Already playing sources are not interrupted, and no new voice is created for dense crowds. Gain, distance cadence, volume preferences and original synthesized variants remain; no role-specific branch. Listen with 100/200/300-agent scenes and check source prioritization, voice dropouts and settings; no measured audio/performance approval (#64).

## Density-responsive market rustle
In a running network match, each authored market ambience source counts all visible bodies in a six-metre horizontal radius from validated snapshots. Gain interpolates from 35% of the authored market bed at zero bodies to 100% at twenty or more, with exponential local smoothing (2/s). This is only an original non-vocal rustle loop, not intelligible conversation or a role cue. Water/wind and audio preferences are unchanged; map/session exit resets the multiplier, and standalone art-review scenes retain authored gain. Listen and profile in a native match before approval (#65).

## Unreal V2 visual review
The current Unreal review uses MaskyrStudyStage, exactly the live client geometry/palette/pose code, not duplicate Python primitive layouts. Generate materials and two V2 maps using unreal-dev.ps1 generate-review. Seven named screenshots: overview, courtyard, characters, fountain, facade, crowd (100 fixed bodies), smoke. Separate graphical job runs even if native DLL job fails. First capture may be reported by Unreal as a warning; the gate rejects warnings and missing warning evidence, requiring manually approved ground truth. Use real GPU/RHI, record settings and compare incoming/diff images. Audio generation and -Sound primary-window launch permit listening review; no recorded results or final art approval.
