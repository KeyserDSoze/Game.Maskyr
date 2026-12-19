# ADR 0113 — Arched covered galleries

## Status

Implemented in source. Native rendering acceptance remains open.

## Decision

Add original stone arch surrounds and shallow keystones to both faces of
the covered street galleries. Plaster spandrels fill the corners above each
arched opening. The existing stone arch mesh is reused with metric scaling.
The decorative parts join the existing collision-free detail batches.

The authoritative passage widths, floors and traversal links are unchanged.
The planner records its source hash and part count in the dressing report.

## Verification

Portable tests check deterministic placement, both faces, bounds and
the existing arch mesh. Inspect the openings from the street and gallery
in Unreal for seams, lighting and scale.
