# Maskyr original skinned alpha character pack

Four standalone glTF 2.0 sources. Each embeds its binary mesh/skin/motion data; no external texture or mesh dependencies. These are actual low-poly meshes with UVs, PBR material factors, and a common 21-joint weighted skeleton, not concept images. Original keyframe clips: idle, walk, run, strike, hit, down, respawn, parry, climb, jump, stun. No root-motion displacement. Clothes, faces and hands are stylized procedural studies, not final authored quality.

- noble.gltf — cap, collar, buttons, noble clothing
- alchemist.gltf — satchel, vials, cap
- mercenary.gltf — shoulder armor, chest panels
- phantom.gltf — hood and mantle

Reproduce: node art/characters/regenerate.mjs. Structural regression: node art/characters/test-model-pack.mjs (explicit full suite). All four generated files are sources under repository licensing; no third-party content. Blender and Unreal tools create local artifacts, never overwrite approved assets. Open glTF in a compatible model editor/viewer. See docs/character-pipeline.md for import and review gates.

## Additional candidate pack (#121)

Four distinct original skinned sources are staged: merchant (wide felt hat, double-breasted vest and travelling purse), scholar (tall cap, collar and folio), artisan (apron, rolled cuffs and close cap), pilgrim (mantle and scarf). All share the same 21-joint rig, eleven clips, eight PBR materials and alpha proportions as the original active four. The generator and structural regression cover all eight; the Blender front/back preview command now expects sixteen images. Existing four source models are byte-for-byte unchanged by the generator extension.

Candidates are **not selectable or spawned in a live match yet**. They must be enabled together with versioned trusted loadout selection, client validation, both rendering paths and engine acceptance. NPC-exclusive appearances would be a stealth information leak. Existing active FBX/Unreal import stays four. See #121 and #118.

## Expanded local practice pack

The eight source meshes are now eligible for explicit social-v2 local practice selection. Import with the separate GeneratedSocial root (eight meshes, shared 21-joint skeleton, thirteen clips). social-motion.gltf contains the noble rig with the original eleven clips plus talk_idle and talk_walk. The existing eight individual glTF sources and legacy import pack remain unchanged. Regenerate writes all nine source files; structural tests cover each. Actual native asset import and visual acceptance remain required.

## Native art revision 2 (#133)
The current expanded asset root is GeneratedSocialV2 (previous GeneratedSocial preserved), with eight refined original meshes, 21 shared joints, 13 clips, 31 rotation samples per track, source-hash provenance and separate textile materials. Generate materials before import. Native menu graphics options, mesh-derived target portraits, private parry/audio feedback and bounded sprint dust are implemented in source. See docs/native-art-revision-2.md for packaging, options and actual native capture gate. No native render or performance acceptance implied.
