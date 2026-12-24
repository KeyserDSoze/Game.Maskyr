# Character pipeline — alpha prototype

Exactly four original presentation archetypes match the backend alpha-v1 IDs: noble (level 1), alchemist (3), mercenary (6), phantom (10). The server remains the authority for unlocks; the client catalog's levels are reference metadata only. In offline practice the local human uses noble and three rivals use the other IDs. Every civilian cycles through the same four archetypes, with identical visual construction for the same ID. No player-only outfit, material, animation or collision dimensions. This does not yet prove role privacy in a networked match.

AvatarPresentation builds a rigid articulated prototype at runtime (torso, head, limb pivots, boots, belt, coat and archetype accessories). Noble has cap/collar; alchemist satchel/vials; mercenary leather shoulder/chest panels; phantom hood/mantle. All share body proportions, collision and motion. The existing PlaceholderAvatar entry point attaches the new component, preserving scene compatibility; legacy capsules are replaced at Play. Existing art-study walkers made by earlier versions can be upgraded with the editor menu. Deathmatch HUD shows the localized archetype name instead of only a color. Actual appearance must be reviewed in Unity.

GaitRules uses distance traveled per cycle, actual planar speed and bounded limb rotations; stationary actors use neutral limbs. This is rigid-transform motion, not humanoid skinning, IK, mocap, Animation Rigging, facial or cloth simulation. Runtime part colliders are disabled and removed; the existing CharacterController is authoritative. Death/respawn hides/restores all active renderers. Part objects are not pooled or LOD-batched yet; no high-density performance claim.

## Next visual gate
Create original/licensed high-quality four skinned meshes with common humanoid skeleton, UVs, PBR materials, hair/cloth, animation retargeting and LODs. Validate same-archetype NPC/player silhouettes at gameplay distances, locomotion clips with consistent speed, no role cues, accessible target portraits and renderer compatibility. Capture screenshots and profiler evidence with the pinned editor. No final art claim. See #7 #24 #25 #27 #30.

## Network character study 02
All four share a two-joint limb hierarchy (hips/knees, shoulders/elbows), bounded secondary body yaw/idle breathing and existing distance gait. Persistent cloth, fine linen, leather study, skin study and metal palette, with per-part tint. LODGroup drops small cuff/buckle/vial detail at a distance while preserving role-independent primary silhouettes. This does not constitute a skinned humanoid rig, realistic faces, IK or mocap; no actual Unity rendering/LOD/performance reviewed. See ADR 0022.

## Role-neutral idle gesture variation
All avatars use the same portable idle curve: seeded head yaw up to ±18°, body roll up to ±2.5°, shoulder pitch up to ±5°, smoothly fading to zero by 1.5m/s. Public entity ID decorrelates network actors, with no role or target inputs; offline actors use a local instance identity. The shared head pivot carries the head and archetype-specific cap/hood while preserving the original neutral dimensions. No collision, visibility, gameplay or protocol changes. This is procedural idle motion, not facial animation, skinning, mocap or measured visual indistinguishability (#59).

## Smooth locomotion transitions
A common exponential presentation filter (12/s response, idle snap below 0.015m/s) approaches actual speed continuously and drives the shared gait/gesture curves. It is not authoritative movement or a change to footsteps, collision or input. Visibility changes and position discontinuities reset visual speed/phase directly, preventing a hidden or teleported actor carrying stale gait. Network visibility, snapshots and role schema are unchanged. Native smoothness and frame-rate review pending (#60).

## Original skinned alpha pack (#118)
Four actual self-contained glTF 2.0 files now live in art/characters: noble, alchemist, mercenary, phantom. 14,973 vertices, 26,664 triangles, 21 shared joints, normalized weights, UVs and eight PBR scalar/color materials per model. The same 11 keyframed rotation clips are included in each: idle, walk, run, strike, hit, down, respawn, parry, climb, jump, stun. Original procedural geometry, no third-party source assets. This is a skinned low-poly alpha, not production character sculpting, cloth simulation, facial rig, textures or mocap. Direct structural readback checked buffers, normals, weights, indices and shared hierarchy. Full regeneration regression deferred. Blender FBX conversion, eight actual front/back preview renders, Unreal shared-skeleton import and opt-in vertical renderer added; none executed in editor yet. Final art, deformation, materials, animation retargeting/foot sliding, native performance and screenshot acceptance remain open. No role-specific presentation.

## Match-local appearance pool
#121 preserves each selected avatar and fills a 4/6/8 appearance cap with random available archetypes, then distributes civilian doubles. Four committed models currently cap actual variety at four. Adding two/four more original character assets and unlock/catalog entries is required before six/eight distinct appearances can be used. Group clothing/silhouette remains identical for human and civilian copies.

## Eight model source candidates — 2026-12-15

Additional project-owned sources: merchant (4,054 vertices), scholar (3,357), artisan (3,535), pilgrim (3,509). All are self-contained skinned glTFs with the same 21-joint hierarchy, eight material slots and eleven animations. Direct readback checked finite geometry, normalized normals/weights, skin/index bounds and motion quaternion normalization. The original four generator results were checked unchanged before publication. Preview pipeline now covers all eight front/back (16 images). Existing active FBX and Unreal import are deliberately unchanged until versioned catalog, unlocks, selection, protocol and rendering are ready; never introduce known NPC-only figures. No native render or deformation acceptance yet.

## Expanded social practice and gesture sources

#123 activates an opt-in eight-look local practice catalog, isolated from persisted unlocks and v1 ranked play. The separate GeneratedSocial import contains eight skinned meshes and thirteen shared clips; social-motion.gltf adds a stationary conversation and walking conversation while preserving the original sources. Fallback rigid rendering has eight distinct cloth palettes and silhouette details. Public proximity/pace/facing drive shared gesture selection; private role or membership does not enter the presentation. Native rendering, skeletal import/retargeting, root/foot motion and screenshot review are pending. The legacy four-model GeneratedAlpha import remains supported.

## Native art revision 2 (#133)
The current expanded asset root is GeneratedSocialV2 (previous GeneratedSocial preserved), with eight refined original meshes, 21 shared joints, 13 clips, 31 rotation samples per track, source-hash provenance and separate textile materials. Generate materials before import. Native menu graphics options, mesh-derived target portraits, private parry/audio feedback and bounded sprint dust are implemented in source. See docs/native-art-revision-2.md for packaging, options and actual native capture gate. No native render or performance acceptance implied.

## Renaissance characters from CC0 Quaternius packs (#154)

The procedural alpha characters are replaced in the native client by eight Renaissance identities built from CC0 Quaternius packs; the old pack remains as the fallback when `GeneratedRenaissanceV1` is not cooked.

1. `scripts/fetch-maskyr-character-assets.ps1` downloads the four free Standard packs into ignored `art/local/characters/` and runs `scripts/prepare-renaissance-characters.py` (textures resized to at most 2048 px, SHA-256 manifest).
2. `scripts/renaissance-characters.py` is the single plan: identities, outfit parts, tints, the twenty clip-to-action mapping and texture slots. `scripts/test-renaissance-characters.py` checks it.
3. `art/characters/renaissance/build_pack.py` (Blender, `-- OUTPUT [--preview PNG_DIR]`) assembles `SK_<name>.fbx` and `A_<clip>.fbx`. All Quaternius assets share one 65-bone rig, so no retargeting is required. Skin under outfit parts is deleted by dominant bone; hair is bound to the Head bone; four material slots (`Skin`, `Eyes`, `Hair1`/`Hair2`, `Outfit`) keep the draw-call count low.
4. `scripts/unreal-dev.ps1 import-renaissance-characters` builds the FBX files and runs `import_renaissance_characters.py`, which imports textures, creates `M_Char_*` base materials and per-identity instances, imports one shared skeleton and writes hash evidence. `package-maskyr.ps1` runs it when the texture manifest exists and refuses stale evidence; `-RebuildGraphics` clears the pack.
5. The client loads the pack from `MaskyrStudyStage::EnableSkinned` and plays clips through the same role-neutral selector. Walk and climb play rates use the pack's authored speeds. Climbing, takedown and drop poses are layered on these clips with inverse kinematics (ADR 0142).

The packs' "Light" and "Dark" skin textures differ only in underwear colour, so skin tone is a per-identity material tint. Phantom and pilgrim use hoods. No identity is reserved for NPCs or players.
