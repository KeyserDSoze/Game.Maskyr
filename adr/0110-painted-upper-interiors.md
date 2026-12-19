# ADR 0110 — Painted upper interiors

## Status

Implemented in source. Native rendering and performance review remain open.

## Decision

Dress upper-storey walls with timber wainscoting and original painted
geometric fields. Add shallow ceiling ribs between the existing transverse
beams and suspended lanterns over supported slabs. The planner identifies
wall faces and ceiling undersides from canonical boxes. It leaves stair
openings clear and emits collision-free primitives in bounded batches.
The piazza architraves also carry shallow stone rosettes and bosses on
their two faces, repeating across the arcade bays.

Two warm, unshadowed lights per storey use the existing loft lighting preset.
The dressing report records the planner hash and instance and light counts.
The launcher checks this evidence before accepting generated dressing.

## Verification

Portable tests cover deterministic placement, surface support, stairwell
clearance, fixture height and budgets. Native review must check light balance,
material appearance, clipping and frame time on the generated map.
