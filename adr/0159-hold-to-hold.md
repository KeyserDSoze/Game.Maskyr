# 0159 Climbing the facades hold by hold

## Context

On the piazza the only holds were at the roof edge, there was no leap between
holds, interior walls broke 61 roof edges by sticking out of the facades, and a
wall was climbed by a fixed route (#342, #278). The owner asked above all for
very fluid hanging and leaping.

## Decision

- Every outer face has holds at 3 m and on the sill and lintel courses of each
  upper floor (1 m and 2.6 m above it), up to 0.8 m below the roof. A hold is a
  hang edge with no floor (`Surface` 0): hands only.
- Holding toward the wall climbs hold by hold and then over the rim; holding
  away climbs down. Jump with a direction leaps up, down, sideways, round a
  corner or back to a facing wall; with no hold that way it does nothing, except
  that up onto a floor edge pulls up. A press during a move is remembered.
- From the street, jump or a run at the wall springs to the lowest hold. People
  then ignore the fixed route under those holds; computer opponents keep it.
- A running catch slides on along the hold.
- Interior walls stop inside the outer ones.
- The art draws a stone course under every hold and keeps signs, lamps, flower
  boxes, washing and eaves out of the space where a body hangs. The client
  reaches the hands to the next hold instead of placing them on it.

## Consequences

- The holds are in the exported layout (`hangEdges`, `hold: true`), so game and
  server must be updated together and the map rebuilt.
- There are no hang or leap animations in the character pack: the pose is
  inverse kinematics over the idle clip.
- Checked by rule, dressing and portable pose tests; not yet seen in the engine.
