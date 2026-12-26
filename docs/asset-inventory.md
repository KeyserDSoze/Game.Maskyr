# Asset inventory

Public repository: original or redistributable assets only. Optional externally acquired art is downloaded under ignored `art/local/`, pinned by content hash and rebuilt into generated Unreal content; source binaries are not committed.

| Asset | Origin | License / provenance | Status |
|---|---|---|---|
| Arch geometry | Maskyr ArchProfile/ArchMesh procedural source | Original project-generated; subject to repository licensing | Prototype |
| Paving/facades/stalls/fountain | Maskyr HollowCityScene editor generator; Unity primitives | Original layout and generated scene; Unity engine primitives; combined paving meshes | Prototype |
| Masonry/plaster textures | Maskyr SurfaceTexture seeded generation | Original project-generated | Prototype albedo only |
| Fountain ambience | Maskyr AmbientLoop generated samples | Original project-generated; no external samples | Prototype |
| Avatar capsule | Unity primitive | Unity engine primitive | Editor preview / legacy |
| Four articulated avatar prototypes | AvatarPresentation original layout, Unity primitives, procedural gait | Project-generated geometry layout; no imported meshes or animations | Prototype |

For every future imported asset record source URL, author, license/version, redistribution permission, attribution and modifications; do not commit paid/nonredistributable source assets to this public repository. Commit reviewed Unity .meta files alongside assets and follow Git LFS policy for large binaries.

| Network courtyard v3 and paving | NetworkCourtyardArt original geometry | Project-generated, no imported assets | Prototype |
| Albedo, tangent normals, AO/smoothness mask | SurfaceRelief / NetworkSurfaceLibrary | Original procedural maps | PBR-style material study |
| Shared avatar joints and palette | AvatarPresentation / ArticulatedGait | Original rigid geometry and motion | Prototype |
| Stone step and water/wind/market rustle | FootstepSound / SoundscapeSound | Original synthesis; market bed has no vocals | Prototype |
| Smoke puff alpha texture | SmokePuffShape / NetworkSurfaceLibrary | Original procedural alpha map | Particle preview |

| Unreal V2 courtyard and avatar studies | MaskyrArtStudy / MaskyrStudyStage original geometry using engine primitives | Project-authored transforms, no imported third-party assets | Procedural prototype |
| Unreal generated material graphs | generate_materials.py | Original project-authored parameters; no external texture samples | Material study |
| Unreal synthetic PCM | scripts/unreal-audio.py / generate_audio.py | Original deterministic synthesis; no samples, speech or music | Audio study |
| Unreal smoke wisps | MaskyrStudyStage generated translucent material | Original geometry/material study | Prototype |
| Music, voices and effects added by the project owner | audio/ ([rules](../audio/README.md)) | None added yet; record source, tool and plan, date and licence per file | Empty |

| Unreal V3 periodic detail maps | scripts/unreal-materials.py and generate_surface_detail.py | Original deterministic RGB PNG generation, no external samples | Material study; generated assets not checked in |
| Unreal skeletal asset manifest | scripts/unreal-skeletal.py and validate_skeletal_assets.py | Required provenance and shared skeleton check; actual mesh/animation assets not supplied | Validation tooling only |

| Four original skinned glTF alpha characters | art/characters/generate-models.mjs and four .gltf sources | Project-authored generated geometry, weights, materials, motion; repository licensing applies, no external samples | Source assets committed, engine import/visual review pending |

| Unreal Piazza del Mercato study, revision 5 | `scripts/district-dressing.py`, `dress_vertical.py`, generated masonry/paving base-color, normal and roughness maps, Unreal BasicShapes | Original deterministic geometry and project-authored procedural PBR maps; no external art | Source implementation, 640 visual-only details including 48 dimensional window frames; UE 5.9 review pending |

| Renaissance district upgrade, art revision 6 | Quaternius, [Medieval Village MegaKit Standard](https://quaternius.itch.io/medieval-village-megakit); 19 selected FBX modules | Quaternius; CC0 1.0, evidenced by `https://creativecommons.org/publicdomain/zero/1.0/`; local-only source | Imported as collision-free `/Game/Generated/RenaissanceKit` meshes; two accessible houses and four connected perimeter facades. The source ZIP and extracted FBX remain ignored under `art/local/`. |
| District PBR CC0 pack | ambientCG `Plaster002`, `PavingStones141`, `RoofingTiles014A` 1K PNG | Lennart Demes / ambientCG; CC0 1.0; `https://docs.ambientcg.com/license/` | Color and DirectX normal maps retained; grayscale roughness converted to RGB 8-bit. `prepare-renaissance-textures.py` writes a hash-pinned local manifest and exact asset URLs. Generated Unreal textures are ignored. |
| Piazza del Pavone surfaces (#323) | Poly Haven [white_plaster_02](https://polyhaven.com/a/white_plaster_02), [medieval_blocks_03](https://polyhaven.com/a/medieval_blocks_03), [cobblestone_floor_08](https://polyhaven.com/a/cobblestone_floor_08), [clay_roof_tiles_02](https://polyhaven.com/a/clay_roof_tiles_02), [brick_floor](https://polyhaven.com/a/brick_floor), [wood_table_worn](https://polyhaven.com/a/wood_table_worn), 2K color, DirectX normal and roughness | Rob Tuytel, Amal Kumar, Dimitrios Savva, Rico Cilliers / Poly Haven; CC0 1.0; `https://polyhaven.com/license` | URLs and SHA-256 pinned in `scripts/pavone-surfaces.lock.json`; downloaded by `scripts/pavone-surfaces.py` into ignored `art/local/surfaces/`; maps unmodified. Without them the project-authored surfaces are packaged. |
| Piazza del Pavone 3D props (#324) | Poly Haven [wine_barrel_01](https://polyhaven.com/a/wine_barrel_01), [wooden_crate_01](https://polyhaven.com/a/wooden_crate_01), [wooden_crate_02](https://polyhaven.com/a/wooden_crate_02), [treasure_chest](https://polyhaven.com/a/treasure_chest), [WoodenTable_01](https://polyhaven.com/a/WoodenTable_01), [gallinera_chair](https://polyhaven.com/a/gallinera_chair), [gallinera_table](https://polyhaven.com/a/gallinera_table), [GothicBed_01](https://polyhaven.com/a/GothicBed_01), [GothicCabinet_01](https://polyhaven.com/a/GothicCabinet_01), [wooden_bucket_02](https://polyhaven.com/a/wooden_bucket_02), [planter_pot_clay](https://polyhaven.com/a/planter_pot_clay), [gothic_statue](https://polyhaven.com/a/gothic_statue), [marble_bust_01](https://polyhaven.com/a/marble_bust_01), glTF geometry with 1K color, DirectX normal and roughness/metal maps | Amal Kumar, Benny Weimer, Ethan Place, James Ray Cock, Jurita Burger, Kirill Sannikov, Rico Cilliers, Ulan Cabanilla / Poly Haven; CC0 1.0; `https://polyhaven.com/license` | URLs and SHA-256 pinned in `scripts/pavone-models.lock.json`; downloaded by `scripts/pavone-models.py` into ignored `art/local/models/`. `scripts/prepare-pavone-models.py` (Blender) joins, lightens to at most 8,000 triangles and centres each mesh. Without them the project-authored shapes are packaged. |
| Renaissance characters, art revision 9 | Quaternius, [Universal Base Characters](https://quaternius.itch.io/universal-base-characters), [Modular Character Outfits - Fantasy](https://quaternius.itch.io/modular-character-outfits-fantasy) (Peasant and Ranger, Standard), [Universal Animation Library](https://quaternius.itch.io/universal-animation-library) and [Library 2](https://quaternius.itch.io/universal-animation-library-2) (Standard) | Quaternius; CC0 1.0, evidenced by `https://creativecommons.org/publicdomain/zero/1.0/`; local-only source | `scripts/fetch-maskyr-character-assets.ps1` downloads the free Standard zips into ignored `art/local/characters/`; `art/characters/renaissance/build_pack.py` assembles eight skinned characters (base body, modular outfit parts, hair bound to the Head bone, per-identity skin/hair tint, covered skin removed) on the shared 65-bone rig and bakes thirteen clips with no retargeting; `import_renaissance_characters.py` imports them to `/Game/Maskyr/Characters/GeneratedRenaissanceV1`. Textures are resized to at most 2048 px into a hash-pinned manifest. The client prefers this pack over the procedural pack when it is cooked in. |

## District procedural additions

| Asset | Origin | License / provenance | Status |
|---|---|---|---|
| District window planting | `scripts/district-facades.py` | Original procedural stone planters, foliage and flowers using Unreal BasicShapes | Collision-free, instanced by shape and material; native visual review pending |
| Fountain water | `scripts/fountain-water.py`, `src/unreal/Editor/fountain_water_material.py` | Original periodic normal map and animated material graph | Generated locally; no external samples |
| Sculpted fountain, fabric awnings and window arches | `scripts/district-meshes.py`, `scripts/export-district-meshes.py` | Original project-authored geometry, exported with Blender; no external source art | Six generated FBX meshes, local Unreal import; native visual review pending |
| District lantern glass | `src/unreal/Editor/lantern_material.py`, `scripts/district-lighting.py` | Original emissive material and light presets | Generated locally; native lighting review pending |
| Window planting | `scripts/district-meshes.py` | Original procedural stems, leaves and petals | Two additional generated FBX meshes; native review pending |
| Cinzel Bold, the title face of the interface (`src/unreal/Content/Maskyr/Fonts/Cinzel-Bold.ttf`) | https://github.com/NDISCOVER/Cinzel (`fonts/ttf`), by Natanael Gama and The Cinzel Project Authors | SIL Open Font License 1.1, redistributable with the game; licence kept beside the file as `OFL.txt`; unmodified | In use |
| Interface icons and rounded corners | `MaskyrUiRaster.h`, drawn at run time | Original project code | In use |
