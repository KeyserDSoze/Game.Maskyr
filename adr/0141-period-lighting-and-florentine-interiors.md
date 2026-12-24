# 0141 Period lighting and Florentine interiors

## Context

The owner asked for a faithful Renaissance reproduction of houses, interiors
and every light (#273). Upper storeys showed some 170 windows on their facades
and none from inside, rooms were lit by glass globes on chains, the piazza had
lamp posts, loft lamps reached about 1.4 m in rooms of 460 m², and walls
carried framed pictures like a gallery. The references are Florentine houses of
the fourteenth and fifteenth centuries, Palazzo Davanzati above all.

## Decision

Light (#274)

- Every local light has a visible source: a window, an open door or a flame.
  Flames are brass oil lamps on iron arms, iron candle crowns, hearth fire,
  table candles, devotional lamps and street shrines. There are no glass
  globes, chain lamps or lamp posts.
- A facade window of an upper floor is also a window from inside: a pietra
  serena surround, an impannata (oiled linen on a timber frame), wooden
  shutters and a window seat. Fittings stand against the wall, at most .35 m
  deep and without collision. In the game district 154 of 186 are; the other 32
  fall where a partition, stair or doorway meets the wall, which the facade
  planner does not know about.
- Daylight uses at most two lit openings per wall, weighted by the openings
  they stand for and scaled down in small rooms.
- `scripts/district-light-meter.py` estimates illuminance from the planned
  lumens. `scripts/district-flames.py` adds flames one at a time until 93% of a
  room reaches 2 lux. A candle crown hangs low (2.8 m ceilings) only where wall
  lamps leave a room under 90%.
- Halls, the noble house and rooms of 200 m² or more may have candle crowns.

Interiors (#275)

- Floors are terracotta bricks laid herringbone. The pattern comes from a
  generated texture that follows world position with a 60 cm period.
- Ceilings are main beams, small joists and terracotta tiles. Stair openings
  stay open.
- Living rooms carry a painted fictive hanging (rod, hooks, sagging patterned
  cloth, fringe) under a frieze of roundels. Workshops are plain limewash.
- Every dwelling has a devotional image with its lamp.

Street (#276)

- Facades carry iron torch holders and tethering rings. The noble house has
  Strozzi-style iron lanterns at its corners and door.
- Eight tabernacles with a lamp stand on free wall near the piazza, projecting
  beyond every facade course and clear of windows, climbing holds and routes.
  Street lanterns are unlit by day; the shrine lamps are the lit ones.

Evidence

- The launcher compares light and instance counts with the planners.
  `scripts/test-dress-vertical-run.py` runs `dress_vertical.py` against a
  stand-in editor and then the launcher's own PowerShell gates.

## Consequences

The game district has 157 window and door lights, 165 flame lights and 8 shrine
lights, all shadowed, against about 100 lights before. Lights fade out beyond
35 m. Frame time must be measured on Windows. The draw distance properties are
not verified against UE 5.9; the editor logs a warning if they cannot be set.
The meter is a design check: Lumen bounce and exposure decide how rooms look,
so preset intensities may need tuning after a native review. Painted hangings
add about 27,000 thin instances without shadows.
