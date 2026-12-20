# 0130 Ground-floor trades and domestic interiors

## Context

Play review found empty rooms, reflective blocks and counters that did not
communicate the purpose of a building. The ground-floor collision layout also
repeated a generic counter and shelving in every room.

## Decision

Use the room kind to select a tavern, apothecary, textile workshop or pottery
workshop. The domain owns fixture positions, bounds and orientation. Furniture
collisions and presentation use the same exported fixtures. Preserve clear
door and stair approaches and the tavern table traversal surface.

Dress each fixture with its working parts and goods. Use painted friezes and
trade signs to distinguish the rooms. Render domestic furniture as detailed
objects and hide its collision meshes. Keep the existing collision active.
Use rough, nonmetallic finishes for wood, plaster and cloth.

The visual references are the Metropolitan Museum's material on Renaissance
pharmacies, silk weaving and maiolica. The layouts are interpretations for the
fictional district.

- https://www.metmuseum.org/art/collection/search/237454
- https://www.metmuseum.org/it/essays/renaissance-velvet-textiles
- https://www.metmuseum.org/it/essays/maiolica-in-the-renaissance

## Verification

Run the focused `VerticalShopInteriorTests` and `VerticalFurnishingTests`,
then `python3 scripts/test-district-shop-interiors.py` and
`python3 scripts/test-renaissance-map.py`. Regenerate the district export when
changing authoritative fixtures.

Rebuild graphics with `.\scripts\start-maskyr.ps1 -RebuildGraphics` on the
configured Windows Unreal workstation. Review each trade, both houses, stair
approaches and shaded interiors in the native client. Lighting and material
appearance still require that review.
