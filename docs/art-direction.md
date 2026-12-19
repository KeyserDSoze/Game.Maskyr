# Art direction — first vertical slice

Proposed original setting: a late-Renaissance Italian market district, working title The Hollow City. The development courtyard is a greybox, not the release map. Four provisional playable archetypes remain Noble, Alchemist, Mercenary, Phantom. No final art assets are present.

Visual priorities: believable stone/plaster/wood, layered cloth and leather, coherent warm sunlight and cool shadow, human-scale alleys and arcades, crowd silhouettes that do not disclose player identity, restrained UI. HDRP is the candidate desktop pipeline; configure its asset and global settings in the licensed editor using HDRP Wizard, then commit generated settings and verify material compatibility. Do not treat package installation as active HDRP. Target quality is Brotherhood/Revelations-era richness or better, subject to screenshot review and performance capture. Define reference PC before claiming 60 FPS.

Next art milestone: one finished representative courtyard corner, PBR materials, lighting, one rigged character, animation, crowd and spatial ambience. Original or redistributable assets only; inventory author, source, license and modifications. No copied Assassin's Creed assets. Art review and audio listening review required alongside automated tests.

## Art study 01
Original procedural courtyard study generator, reusable arch mesh, albedo materials and spatial fountain sound source are implemented in code. See [art study](hollow-city-art-study.md) and [asset inventory](asset-inventory.md). HDRP activation, screenshots, final art, rigged avatars and measured performance remain pending.

## Character study 01
Four role-independent articulated avatar prototypes and distance-driven gait are implemented in source. See [character pipeline](character-pipeline.md). These are not final skinned characters or realistic animations; actual Unity review remains required.

## Network courtyard and sound study 02
The network presentation is generated from shared authoritative geometry: facades, market counters, fountain, batched paving and distant scenery, renderer-specific procedural material maps and an opt-in HDRP global volume. Four avatars share a richer rigid hierarchy and palette. Water, wind and non-vocal market rustle are original synthetic spatial loops; footsteps use a shared 12-voice pool and observed locomotion only. No final art/audio or role-cue review. See ADR 0021/0022.

## Unreal art study V2
Unreal is the active engine direction; Unity remains a reference. New live/review stage groups original primitive geometry into instanced shape/material batches, with four articulated rigid avatars, distance gait, idle gestures, two detail levels, 480 paving slabs, layered fountain, facades, decorative arches and market counters. Generated color/roughness/metallic study materials, warm directional/sky lighting and bounded translucent smoke. Original synthesized footsteps and water/wind/market beds. These are first art studies, not final skeletal meshes, photorealistic textures, mocap, Lumen performance measurements or a visually approved game. See docs/unreal-presentation.md.

## Native district polish
The active Unreal Windows client now has a deterministic, audited visual overlay over the 33 canonical district boxes, warmer lighting/fog, third-person mouse camera, character preview and responsive role-neutral HUD. All are source increments, not visual acceptance. See [native client presentation](native-client-presentation.md) and ADR 0092.

## Native art revision 2 (#133)
The current expanded asset root is GeneratedSocialV2 (previous GeneratedSocial preserved), with eight refined original meshes, 21 shared joints, 13 clips, 31 rotation samples per track, source-hash provenance and separate textile materials. Generate materials before import. Native menu graphics options, mesh-derived target portraits, private parry/audio feedback and bounded sprint dust are implemented in source. See docs/native-art-revision-2.md for packaging, options and actual native capture gate. No native render or performance acceptance implied.

## Native art revision 5 — the first Italian city square (#148)

The Hollow District presentation now has a named Piazza del Mercato, four surrounding street bands, four differently colored townhouse facades, doors, shutters, roof trim, balconies, a fountain and four lamps. Stone, plaster, paving and roof trim use original procedural masonry/paving base-color, normal and roughness maps tinted by the facade palette; fabric, iron and water use project material instances. Geometry uses Unreal BasicShapes. The 33 canonical collision boxes, 16 traversal links, crowd routes and character presentation remain unchanged. The deterministic plan contains 640 visual-only static details, including 48 projecting stone window-frame pieces; batching and frame-time claims await measurement. See [native art revision 5](native-art-revision-5.md). Unreal screenshots, in-game character review and cook validation remain pending.

The current district facade pass uses original procedural plaster and architectural trim, with neutral daylight and localized warm lanterns. See [District facades and lighting](district-facades-and-lighting.md) for regeneration and visual review.

## Inhabited Renaissance district

The piazza adds original classical column mouldings and friezes. Taller
buildings have additional walkable storeys, timber stairs and oak floors.
The [district review](renaissance-district-review.md) records the current
movement assessment and the native visual acceptance work.

