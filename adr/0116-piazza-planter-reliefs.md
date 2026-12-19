# ADR 0116 — Piazza planter reliefs

## Status

Implemented in source. Native visual acceptance remains open.

## Decision

Add shallow stone panels, mouldings and diamond reliefs to both long faces
of the eight piazza planters. Keep their site coordinates shared with the
existing planter dressing. Batch the 96 relief pieces with architectural
details so the main piazza mesh planner retains its existing budget.
The reliefs have no collision and do not alter paths.

## Verification

Portable checks cover the count, deterministic placement, face bounds and
diamond dimensions. Dressing evidence checks the relief count and source
hash. Inspect the scale and material contrast in the native scene.
