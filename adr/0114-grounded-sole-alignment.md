# ADR 0114 — Grounded sole alignment

## Status

Implemented in source. Native compilation and visual acceptance remain open.

## Decision

Reuse the existing game-thread ground samples for the surface normal.
Transform the normal into component space and smooth it in the animation
proxy. Apply a bounded tilt to each animated foot near its sampled surface.
The correction fades as the foot lifts or sinks beyond the contact window.
Reject steep or invalid normals and cap the tilt at twelve degrees.

The leg solver continues to preserve bone lengths. The tilt changes only
the cosmetic foot orientation and never changes authoritative movement.

## Verification

Portable tests cover flat, sloped, steep, invalid and airborne samples.
Source contracts check that tracing remains on the game thread. Native
review should inspect stairs, sloped roofs, turns and the full visible roster.
