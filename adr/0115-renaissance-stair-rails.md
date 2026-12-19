# ADR 0115 — Renaissance stair rails

## Status

Implemented in source. Native compilation and visual acceptance remain open.

## Decision

Place iron handrails, midrails, posts and stone bases beside the authored
upper-storey treads. Use the same stair endpoints and step heights as the
existing stair dressing. Keep the centre of each flight clear and retain
the canonical collision layout. Batch the new pieces with architectural
details and record the planner hash and instance count in dressing evidence.

The rails are visual only. They do not provide additional collision or
traversal support.

## Verification

Geometry tests cover both sides of each flight, post support, deterministic
placement and conservative bounds against canonical boxes. The native
launcher checks the generated evidence. Inspect the rails and landings in
Unreal before accepting the feature.
