# ADR 0108 — Local life in the market square

## Status

Implemented in source. Native visual and performance acceptance remains open.

## Decision

Add original cosmetic presentation to the existing square. Ten pigeons walk
and peck in clear areas of the paving. They briefly take flight when any
publicly visible ground-level figure comes close. Each bird stays within a
bounded disk around its anchor. Public visibility and position are the only
inputs from match observations.

The fountain has a small analytic cascade from the upper bowl and short
splashes inside the lower basin. Existing water materials continue to supply
surface motion. Fruit is arranged in small groups on trays and in baskets
within the market counters.

Birds and droplets use the existing instanced presentation batches. Distance
limits reduce detail and omit distant instances. These elements do not add
collision, navigation, server messages or authoritative state.

## Verification

Portable C++ tests cover deterministic bird movement, flight bounds and
ballistic water paths. Python checks validate bird travel disks against
district collision and furniture, and verify produce placement and budgets.
Native review must check scale, visual continuity, camera distance and frame
time in the packaged client.
