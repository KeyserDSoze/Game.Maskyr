# Unreal authored skeletal and navigation assets

The current instanced rigid study remains the active renderer. It is not replaced until real character meshes and animations are available and reviewed. Use original project-authored or appropriately licensed assets; provenance metadata is a requirement, not proof of license.

## Skeletal asset manifest v1

A local JSON file with keys version (1), skeleton (an Unreal object path), characters (noble, alchemist, mercenary, phantom), animations (idle, walk, run, strike, hit, down, respawn). Each character/animation record has asset (unique /Game/Maskyr/Characters/ or /Game/Maskyr/Animations/ object path), source and license (nonempty provenance text). Skeleton is also an object path under those roots. Example of one entry: {"asset":"/Game/Maskyr/Characters/SK_Noble.SK_Noble","source":"project authored","license":"project owned"}. This is a schema example, not a claim that the asset exists.

Run scripts/unreal-dev.ps1 validate-skeletal -AssetManifest <local JSON>. Portable validator checks exact catalog, path shape, uniqueness, provenance. The editor loads the real Skeleton, four SkeletalMesh objects, seven AnimSequence objects, verifies shared skeleton and positive bounded animation durations, writes counts and SHA256 of input to TestResults/Unreal/art/skeletal.json. No asset import/download, overwrite or automatic license/visual approval. Review deformation, root-motion policy, retargeting, gait and role-neutral playback in actual editor before wiring the skinned renderer. No assets supplied or checked in yet.

## Authored Recast map
Create a real /Game/Maskyr/Maps/HollowCourtyard map with floor, the eleven shared authored collision footprints, collision-enabled static geometry (visual review stage itself has no collision), navigation bounds and built Recast data. Use a capsule with 40cm horizontal radius and conservative clearance. Run scripts/unreal-dev.ps1 test-navmesh -NavMap /Game/Maskyr/Maps/HollowCourtyard. The dedicated native automation checks actual Recast default navigation data, exact-ish projection and six complete representative paths, rejecting partial paths and any segment intersecting the expanded authored boxes/outside bounds. Native geometry test separately covers straight-path acceptance, fountain crossing, clearance and bounds. This is a diagnostic only, not a new route authority. The native DLL still performs ABI v2 static C# graph audit, C# controls crowd decisions. Real path parity, dynamic collision, path budget, native integration and authored map creation remain pending.

Both gates are explicit local engine operations; no synthetic report is a replacement for the editor or actual assets.

### Canonical collision review generation
Use scripts/unreal-dev.ps1 generate-navigation to export the authoritative C# ArenaLayout via MatchHarness --unreal-layout and create a real collision-enabled review-map source in the editor. The generator creates 11 static collision boxes plus floor and four spawns, validates actual component bounds to 1cm, attempts to size the real navigation bounds volume, and refuses overwrites. The geometry evidence report binds counts to SHA256 of the exported layout; navigationBuilt is deliberately false. An empty volume brush requires manual editor authoring. Build Paths and run test-navmesh before claiming Recast acceptance. Generated .umap is local and not present in the repository. This is separate from the visual stage and managed runtime authority. #106.

The forthcoming vertical city needs selected accessible buildings with real interior geometry, stairs, windows/roof access, collision-enabled ledges and safe drops; current generated courtyard remains a planar review map. See docs/vertical-city-and-assassination.md. Do not use the existing planar Recast audit as proof of multilevel traversal.

## Vertical district geometry study
scripts/unreal-dev.ps1 generate-vertical creates /Game/Maskyr/Maps/HollowDistrictStudy from canonical C# --vertical-layout. 33 collision volumes, real bounds checked within 1cm, 16 directed traversal entry/exit markers, SHA256-bound evidence. No authored art, final boundary appearance, baked Recast or actual map file committed. Separate native spatial probes use identical canonical collision data, not the editor map. #111.
