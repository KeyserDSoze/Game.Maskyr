# ADR 0097 — Responsive traversal and life in the piazza

Status: source implementation, native review pending (#161, #162, #163).

## Context

The v3 district has authored traversal links and a central fountain, but isolated
handhold ornaments and overlapping basin surfaces weaken the architectural
read. Mouse orbit and abrupt traversal starts also make the character feel slow
to respond.

## Decision

Apply mouse deltas directly at a higher angular gain. Keep the free-look movement
heading latched and return the camera more quickly on release. Use a bounded
trapezoidal velocity profile for authoritative climbs, preserving swept collision
checks and the existing path-speed ceiling. Allow bounded horizontal steering in flight and retain
momentum on neutral input. Keep the ballistic height and physical sweeps.
Doors and drops retain their timing.

Replace isolated pegs with continuous stone pilasters and projecting courses on
the existing routes. Construct the central basin from an open rim and visible
water. Dress the stalls with varied goods and fabric edges. Reuse an existing
climbable crate surface for a speaking platform. The roster places one figure on
that surface and three listeners on the street. Public positions and facing
drive the presentation of gestures without transmitting scene membership.

## Consequences

The map collision boxes and traversal links remain unchanged. The scene uses
supported positions and its members remain available for explicit social
interaction. Ambient pairing leaves the scene in place. Visual decoration stays
non-colliding. Native rendering, animation feel, cook and performance still
require an Unreal 5.9 review.
