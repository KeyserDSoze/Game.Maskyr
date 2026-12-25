# 0152 Real 3D props in the piazza

## Context

Furniture and statues were assembled from engine cubes, cylinders and spheres,
and read as such however they were lit or textured.

## Decision

- Thirteen Poly Haven CC0 models with their own PBR maps replace barrels, crates,
  chests, cassoni, tables, benches, chairs, beds, wardrobes, tubs, pots and
  statues. They are pinned by SHA-256, downloaded at the graphics rebuild and not
  committed.
- Blender joins each glTF into one mesh, lightens it to a triangle budget and
  centres it. The editor adds two levels of detail and builds one material
  instance per model. Nanite stays off.
- The layout still owns collision. A model is fitted inside its piece's footprint,
  with up to a few copies to limit stretching; what rests on a piece (food, books,
  plants) and the statues' plinths stay as before.
- Without the download or Blender the primitive shapes are packaged.

## Consequences

- One model per kind of furniture repeats hundreds of times.
- Tables are stretched by up to 1.75 times between their axes; a bench is the
  table model made low and narrow.
- A bed's posts rise above its collision box.
- That Unreal imports the meshes facing +Y, their scale and their frame rate are
  confirmed only by a build on a machine with the engine. The import stops if a
  mesh arrives at the wrong size.
- Fountain, foliage, banners, paintings, shelf goods and facades are still
  primitive shapes.
