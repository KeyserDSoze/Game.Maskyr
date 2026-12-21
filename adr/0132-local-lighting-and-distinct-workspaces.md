# 0132 Local lighting and distinct workspaces

## Context

Play review continued to find bright, cool surfaces and repeated interiors.
Upper-floor lanterns had no shadow occlusion, and decorative loft decks and
ceilings could cover the widened stair openings.

## Decision

Use bounded, shadowed local lanterns with explicit lumen values. Keep their
visible glass warm and subdued. Darken window recesses and use a muted green
for fountain water. Apply the same finish settings to batched instances.

Vary the positions of workstations and add trade-specific working objects.
Give the two houses different furniture arrangements and upper storage. The
domain owns the collision footprints and exports them to the dressing tools.

Derive deck and floorboard openings from the authored stair paths. Place
ceiling decoration only under actual slabs. Keep the stair edges clear.

## Verification

Run the focused house and shop domain tests, the district lighting, shop,
floorboard, art contract and Renaissance map checks. Rebuild graphics using
`.\scripts\start-maskyr.ps1 -RebuildGraphics` and review shaded rooms, water,
lanterns and stair openings. Check frame time with shadowed local lights.
Native rendering and performance acceptance remain pending.
