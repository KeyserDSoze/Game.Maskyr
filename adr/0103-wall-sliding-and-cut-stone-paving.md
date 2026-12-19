# ADR 0103 — Grounded wall sliding and cut-stone paving

Status: source implementation, native review pending (#192, #193, #194).

## Decision

When a grounded diagonal step is blocked, try a single horizontal component
in deterministic magnitude order. Every candidate requires surface support,
bounds and an atomic sweep. Remove the blocked velocity component. If no
candidate succeeds, stop. The current district uses axis-aligned collision,
so this provides a bounded slide along its walls.

Add staggered, subtly varied cut stones to the square. Keep the fountain
inlays and perimeter bands above the stone layer. The stones are cosmetic
and share the existing material batches.

Match doorway and rooftop jump poses using public movement direction as well
as distance to authored segments. Keep a previous match during a stationary
sample only while still near the route. Reset matches on snapshot snaps.

## Verification

Focused domain tests cover wall sliding, corners and missing support. Portable
presentation math tests cover route direction and degenerate inputs. The plaza
planner tests verify stone bounds, staggering and clearance around the inlays.

The managed compilation checkpoint does not run the domain tests. Unreal
compilation and visual review remain pending. Check diagonal wall movement,
corners, doorway crossings, rooftop jumps and plaza paving in the native client.
