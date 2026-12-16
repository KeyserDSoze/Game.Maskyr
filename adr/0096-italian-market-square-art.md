# ADR 0096 — Italian market square dressing for the first Unreal district

Status: accepted for deterministic source implementation; native visual and performance acceptance pending (#148).

## Context

The 80 × 60 m Hollow District prototype has established traversal and crowd paths but still reads as a blockout. The first map needs a recognizable square, surrounding streets and differentiated houses, while keeping C# geometry authoritative and role-neutral presentation intact.

## Decision

Compose a named Piazza del Mercato from generated, visual-only overlays on the canonical floor and perimeter. Add four road bands and curbs, borders, four distinct palazzo facades, 48 projecting stone window-frame pieces, doors, shutters, roof trim, balconies, a fountain and lamps. Restrict shapes to engine BasicShapes. Tint the existing original procedural masonry/paving color, normal and roughness materials by the facade palette; keep fabric, iron and water on project-authored material instances. Validate deterministic names, extents, approved shapes, canonical placement and disabled collision/navigation. Keep all existing gameplay geometry, spawns, traversal links, crowd routes and character presentation unchanged.

Keep the current one-static-actor-per-detail editor path until Unreal 5.9 can verify any material-preserving batching proposal. Do not claim lower draw calls or better frame time before native capture. Do not import assets without recorded provenance and redistribution rights.

## Consequences

The plan has 640 details and provides a stronger city silhouette with dimensional stone window reveals without adding map obstacles. This increases editor actor count; all details are static, non-colliding, excluded from navigation and non-shadow-casting. Portable tests can prove source contracts, not rendered quality, cook inclusion, performance or how characters read against the palette. Those remain native review gates. See [native art revision 5](../docs/native-art-revision-5.md).
