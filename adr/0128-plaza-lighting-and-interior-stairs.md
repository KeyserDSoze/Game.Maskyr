# 0128 Plaza lighting and interior stairs

## Context

A player screenshot showed cyan illumination on plaza facades and a stair
flight apparently attached to the exterior. Imported stair modules relied on
their own pivots and orientation. The authoritative stair path is inside the
building.

## Decision

Use a warmer, lower sky fill, neutral shadow grading and restrained bloom.
Reduce the reach of local lanterns and enable street-light shadows. Give window
glass a less saturated, rougher surface. Generate the first stair flight from
the authored interior endpoints and remove imported stair placements. Batch
the visual pieces with the existing architectural details.

## Consequences

Collision and traversal remain unchanged. Portable checks verify containment,
step heights and clearance from walls. Native rendering and walking the stairs
require visual acceptance after rebuilding graphics.
