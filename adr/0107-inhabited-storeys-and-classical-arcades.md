# ADR 0107 — Inhabited storeys and classical arcades

## Decision

Replace the solid upper mass in blocks at least 11.5 m high with perimeter
walls, slabs, stairwell openings and a roof. Add a second upper storey to
blocks at least 14 m high. Stairs connect consecutive floors in both
directions through the authoritative traversal graph. Shorter blocks retain
their ground room and first loft. The existing covered passages connect
lofts, and the roof bridges remain accessible through the existing wall routes.

The original arcade gains moulded column bases, capitals, flutes and
architrave friezes. New interiors receive timber stair treads, oak floorboards,
ceiling beams and stone cornices. The decorative parts are collision-free
and submitted in batches. The domain owns the walk surfaces, walls and
stairwell openings.

## Presentation

Match stair motion against the public authored path in three dimensions.
Continue the locomotion phase and foot cadence on both ascent and descent.
Require movement in the route direction, retaining the previous match for
stationary samples near the path. This classification is cosmetic.

## Verification

Portable checks cover unique IDs, floor connectivity, endpoint support,
swept body clearance, deterministic dressing and stair cadence matching.
The presentation workflow compares the managed export against the checked-in
fixture with a small floating-point tolerance. Native compilation, map
generation, screenshots and a controller playtest remain required.
