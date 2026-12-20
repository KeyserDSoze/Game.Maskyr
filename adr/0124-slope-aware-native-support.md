# 0124 Slope-aware native support

## Context

Native spatial support probes used a fixed height range at each footprint
sample. A walkable slope could fail the support test even when the whole
footprint was on the same plane.

## Decision

Adapt Foothold Core's MIT-licensed slope allowance for depth probes. Project
each horizontal footprint offset onto the center hit plane, then trace around
that expected height. Require a walkable hit within one centimetre of the
plane at every sample. Preserve the existing capsule sweep and authority
boundary.

## Consequences

Flat support remains bounded as before. Slopes and gaps are covered by
portable geometry tests. District walk surfaces are currently flat. A native
build and a slope scene are still needed to verify engine behavior.
