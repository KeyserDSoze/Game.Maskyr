# 0129 Walkable stairs and furnished storeys

## Context

Play review found bright blue lighting, empty upper rooms, crates at stair
approaches and overlapping flights. Stairs still required an explicit action
or a running climb.

## Decision

Mark authored interior stairs in the traversal domain. Directional input drives
movement along each flight, with bounded acceleration, collision sweeps and
the ability to stop or reverse. Landings remain ordinary walkable floor.
Wall climbs and jumps retain their existing controls.

Alternate upper flights between adjacent lanes. Generate treads, rails and
floor openings from the authoritative flight path. Move crates away from
ground-floor approaches and furnish upper storeys with collision-backed
placements that reserve stair and doorway clearance.

Reduce sky fill and bloom, warm the shadow grade and give window surfaces a
rough, warm finish. The atmosphere remains visible in the sky.

## Verification

Run the focused stair walking, geometry, furniture and lighting checks.
Regenerate the district layout and rebuild graphics before reviewing the
piazza and interiors in Unreal. Native compilation, cooking and visual
acceptance require the configured Unreal toolchain.
