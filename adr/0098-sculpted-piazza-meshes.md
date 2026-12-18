# ADR 0098 — Sculpted district details

Status: source implementation, native visual review pending (#173, #174, #175, #176).

## Context

The piazza fountain, market awnings and arched window heads were assembled
from scaled primitives. Their flat surfaces and stepped outlines weaken the
architectural presentation. Street lanterns also lacked a visible glow.

## Decision

Generate original metric meshes for the fountain stone and trim, two fabric
panel sets, and the window arch stones and glazing. Export the meshes with
Blender and import them into the generated Unreal content folder. Keep source
and FBX hashes in a local manifest, validate it before import and reuse the
existing hierarchical instance batches. The fountain retains separate animated
water surfaces.

Use a warm emissive material for lantern glass. Add bounded, unshadowed local
lights to the four street lamps. Wall lanterns use the emissive material without
additional local lights.

## Consequences

The authored layout, collision, traversal and server rules remain unchanged.
Blender is required for graphics regeneration. The generated FBX files and
Unreal assets remain local build outputs. Native rendering, cooking and frame
time still require review on an Unreal 5.9 workstation.
