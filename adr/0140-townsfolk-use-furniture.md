# 0140 Townsfolk use the furniture, and walk in straight lines

## Context

Players asked for townsfolk who move and do things that make sense (#272). Most of
the crowd stands in conversation groups, shopkeepers never moved, and every route
followed a square grid, so people walked in right angles.

## Decision

- Routes are straightened after the grid search: a corner is kept only where the
  straight way is not open. Indoor shortcuts keep a few centimetres from corners,
  so rounding errors do not catch on them.
- The district derives activity places from its furniture: where to stand, what
  to face and the kind of motion (work, browse, kneel, drink).
- Shopkeepers go from the counter to the furniture of their own shop and back.
  Stallholders and the palace guard still never move. Servants tend the furniture
  of their floor, and visitors use it on their errands.
- The client animates any figure that stands still at a place and faces it, using
  only the public pose and the public layout. Players and townsfolk get the same
  motion, so it reveals nothing about who controls a body.
- Townsfolk keep the player's walking speed.

## Verification

Managed tests cover straight routes, walking around obstacles, shopkeepers and
servants using their furniture and returning. The motion rule is tested natively
without the engine. The animations themselves are checked by playing, after the
character pack is rebuilt (`-RebuildGraphics`), which adds four clips.
