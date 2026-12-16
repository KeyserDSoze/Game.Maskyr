# Native art revision 4 — Hollow District market frontage (#147)

## Visual update

This pass adds four striped fabric awnings, timber brackets and two framed guild signs with contrasting emblems. It uses the existing generated UE cube mesh and project-authored color materials; no external model or texture is added. Every new piece is visual-only, bounded to the existing district and rejected if it has collision or falls outside the approved assembly list. The 33 canonical boxes, 16 traversal links, gameplay collision, character catalog and social presentation rules remain the source of truth.

The deterministic plan contains 426 details: the prior 386 surface ornaments plus 40 market components. Before reaching the editor, tests verify repeatable output, finite positive dimensions, rotated bounds, unique labels, valid placement, and absence of collision. Revision 4 retains the existing actor-per-detail generation path. Mesh merging is deferred until the UE 5.9 editor can run and verify the result; no actor-count or frame-time reduction is claimed.

## Regenerate and verify in Unreal Engine 5.9

On a Windows workstation with the project's UE 5.9 installation:

```powershell
python scripts/test-district-market.py
python scripts/test-district-art-contract.py
.\scripts\unreal-dev.ps1 -Action generate-vertical
.\scripts\unreal-dev.ps1 -Action dress-vertical
```

The dressing command preserves the canonical box roster, writes 426 visual-only actors, ensures collision and navigation are disabled, and records layout/source hashes plus `batchingDeferred` in `TestResults/Unreal/vertical/dressing.json`. Review the generated shopfronts from street and upper-floor viewpoints. The editor geometry merge, package/cook and CPU/GPU frame-time capture remain pending on a configured UE 5.9 workstation or runner.

## Rebuild and launch from a packaged workstation

For a complete local graphics refresh, close Unreal Editor and run:

```powershell
git pull origin main
.\scripts\start-maskyr.ps1 -RebuildGraphics
```

`RebuildGraphics` stops only a packaged `Maskyr.exe` launched from this repository's `dist` directory, then removes only ignored generated material/surface assets, the generated district map and evidence, cooked/staged output and Derived Data Cache. It does not delete source, `Binaries`, `Intermediate`, canonical art sources or the imported character pack. The command implies `-BuildPackage`, selects a timestamped package version by default, regenerates materials, geometry and dressing, cooks Win64, starts Docker and launches the new executable.

Preview the cleanup without changing files:

```powershell
.\scripts\prepare-maskyr-graphics.ps1 -DryRun
```

If character glTF sources or animations changed too, regenerate the skinned pack explicitly:

```powershell
.\scripts\start-maskyr.ps1 -RebuildGraphics -RebuildCharacters
```

The configured local wrapper also supports the same command:

```powershell
.\start-maskyr.local.ps1 -RebuildGraphics
```

Use an explicit `-Version` when a release version is required. Do not combine `RebuildGraphics` with `ServerOnly` or a manually selected `GameExe`; the rebuild must launch the executable it just produced.

## Portable test gate

```sh
python3 scripts/test-district-market.py
python3 scripts/test-district-dressing.py
python3 scripts/test-district-surfaces.py
python3 scripts/test-district-art-contract.py
python3 scripts/test-art-surfaces.py
python3 -m compileall -q scripts src/unreal/Editor
```

These tests inspect the planner and integration contract only. They do not execute Unreal Python, merge assets, render a frame, or build/cook the project. Issue #147 stays open until native review confirms the shopfront composition, repeatability and package references. Batching remains a separate native-gated follow-up within that issue.
