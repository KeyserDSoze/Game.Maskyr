# Unity client foundation

Open this folder in Unity Hub using Unity 6000.0.62f1. Install the editor and appropriate license. Package manifest declares HDRP 17.0.4, Input System and Test Framework. Allow import; enable the new Input System in Player Settings (restart if prompted). HDRP is not active yet; use HDRP Wizard to configure and validate graphics assets before committing the renderer settings. For the greybox, retain the default renderer until this is done.

Select **Maskyr > Create development courtyard**, then Play. WASD or left stick moves the placeholder character, camera follows, EN/IT toggles prototype text. The menu saves a generated scene and adds it to build settings; it opens an existing scene rather than overwriting it. This is a local offline prototype; no final map or character model, combat or multiplayer.

Set UNITY_EDITOR to the licensed editor executable and run scripts/unity-test.sh or scripts/unity-test.ps1 from repo root. Nine EditMode cases and one PlayMode case are authored; execution pending. The editor will generate missing settings and package lock; review and commit those along with scene and metadata after first licensed import. See docs/art-direction.md and ADR 0006.
