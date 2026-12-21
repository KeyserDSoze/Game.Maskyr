# 0131 Stair traffic and interior navigation

## Context

Play review reported overlapping flights, blocked approaches and stairs that
required interaction. Residents and players also needed a consistent way to
pass each other. Repeated rooms and bright, blue-tinted lighting remained
visible concerns.

## Decision

Treat authored stairs as walkable routes. Movement input controls speed,
stopping and reversal. Alternate upper flights in adjacent lanes and leave
room for two bodies. Descending traffic keeps priority. Ascending residents
move aside at the same bounded speed as players who hold the yield command.
A walking player receives a request and can yield before meeting the
descender. A running ascender brushes past and the other traveller complains.

Resolve traffic from a snapshot of the start of the tick. Both directions
use collision sweeps. Publish only bounded public gesture and speech cues,
without identifying a body as a player or resident. The client presents
gestures, generic conversation audio and localized captions.

Residents can choose upper-storey destinations. Route them around partitions,
furniture and stair openings. Adjacent floor slabs jointly support a body
crossing a seam while actual openings remain unsupported.

Paint trade-specific emblems beside the doors and retain functional equipment
and domestic furnishings. Reduce sky fill and bloom and warm the shadow grade.

## Verification

Run the focused stair traffic, traversal, furnishing, wire and lighting tests.
Regenerate the v3 layout after geometry changes. Rebuild graphics and inspect
both directions on adjacent flights, early yielding, running gestures, room
equipment and lighting in Unreal. Native compilation and visual acceptance
require the configured Unreal workstation.
