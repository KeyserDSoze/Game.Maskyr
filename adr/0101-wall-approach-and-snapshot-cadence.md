# ADR 0101 — Wall approach and snapshot cadence

Status: source implementation, native review pending (#183, #184).

## Context

An assisted climb can start at the entry anchor even when movement is
parallel to or away from the wall. Render-frame displacement also drops to zero
when interpolation reaches its target before the next snapshot arrives.

## Decision

For authored wall climbs, require directional input to point toward the wall
using its outward normal. Keep stationary explicit grabs and existing behavior
for links without a wall normal. Preserve the entry alignment check when there
is a meaningful distance to the anchor.

Derive cosmetic locomotion speed from consecutive authoritative horizontal
positions and their tick interval. Hold this sample across the interpolation
boundary. Fade it after a short grace period if updates cease. A stationary
sample stops cadence immediately, and a snap resets the sample.

## Consequences

The simulation still owns movement and collision. No position extrapolation
is introduced. Native review should cover sideways approaches, adjacent
facades, delayed snapshots, stopping, and walking and running at 30, 60 and
120 FPS. Check foot contact, camera field of view and any visible stalls.
