# Unity client foundation

Open this folder in Unity Hub using Unity 6000.0.62f1. Install the editor and appropriate license. Package manifest declares HDRP 17.0.4, Input System and Test Framework. Allow import; enable the new Input System in Player Settings (restart if prompted). HDRP is not active yet; use HDRP Wizard to configure and validate graphics assets before committing the renderer settings. For the greybox, retain the default renderer until this is done.

Select **Maskyr > Create development courtyard**, then Play. WASD or left stick moves the placeholder character, camera follows, EN/IT toggles prototype text. Shift walks; the local blend indicator uses nearby pedestrians and actual movement speed. The courtyard now spawns 24 NPCs by default; change population and seed on CrowdDirector. For an existing generated scene use Maskyr > Add crowd to current development courtyard and save. The menu saves a generated scene and adds it to build settings; it opens an existing scene rather than overwriting it. This is a local offline prototype; no final map or character model or multiplayer.

Set UNITY_EDITOR to the licensed editor executable and run scripts/unity-test.sh or scripts/unity-test.ps1 from repo root. Twenty-four EditMode cases and six PlayMode cases are authored; execution pending. The editor will generate missing settings and package lock; review and commit those along with scene and metadata after first licensed import. See docs/art-direction.md and ADR 0006.

New scenes include local ability timer practice. Existing scenes: Maskyr > Add ability timers to current development courtyard. Q = disguise, F = smoke; timers only, no visual or combat effects. Portable Deathmatch and ability rules are covered by linked .NET tests; the offline practice match is now connected to the scene adapter. See docs/match-rules.md.

Existing scenes: Maskyr > Add crowd to current development courtyard, then Maskyr > Add offline Deathmatch to current courtyard. Save and Play. E / gamepad west attempts a strike; target color, score, time and result appear in EN/IT. Simple bots and placeholder colors only. See docs/deathmatch-practice.md.

Art study: Maskyr > Create Hollow City art study generates a separate scene with arch meshes, architecture, surface materials, and synthetic spatial fountain audio. It does not overwrite the gameplay scene or change render pipeline settings. See docs/hollow-city-art-study.md. Generated assets and actual editor screenshots remain pending review.

Character prototype: Play generates articulated rigid-part Noble, Alchemist, Mercenary and Phantom avatars for human, bots and civilians. Existing Deathmatch scenes upgrade via the runtime facade; for an old art study choose Maskyr > Upgrade current art study walker, save, then Play. Actual skinned meshes, humanoid rigs, animation clips and LODs are pending. See docs/character-pipeline.md.
