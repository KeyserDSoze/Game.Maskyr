# 0125 Animated-chain pole vector

## Context

The two-bone solver projected the animated middle joint directly onto the
new target axis. A sideways target could change the apparent bend direction.

## Decision

Adapt ALS Refactored's MIT-licensed pole-vector calculation. Derive the
perpendicular bend from the original animated chain, then project that
direction onto the target axis. Keep the existing reach and near-straight
chain safeguards.

## Consequences

The shared solver serves cosmetic hand and foot correction. Portable tests
cover degenerate chains, sideways targets and existing limb-length
constraints. Native compilation and visual review remain necessary.
