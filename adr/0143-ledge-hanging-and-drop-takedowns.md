# 0143 Hanging from ledges and striking from above

## Context

The owner asked for both ledge hanging with shimmying and takedowns from above
(#283, #284). ADR 0142 left them out because the server had to simulate them.

## Decision

The C# rules own both. Clients only choose poses from public state.

Ledges (#283)

- Edges are derived from the district's own collision boxes: a top at least
  2.2 m high with open air outside, room to hang and a walkable floor behind.
  Nothing is listed by hand. There is no edge where the feet of a hanging body
  would be at or under a stair tread.
- At a rim, `release` climbs down to hang. In a jump or a fall, holding toward a
  wall catches an edge 1.2 to 2.45 m above the feet.
- Sideways input moves along the edge at 1.1 m/s (1.8 running), round outer and
  inner corners and on to the next edge in line.
- `jump` pulls up. With the input away from the wall it leaps back. `release`
  lets go, and then only edges at least 0.8 m lower can be caught. Letting go
  works once the body is settled on the edge, never half way over a rim.
- A climb down, pull up or corner that someone steps into goes back the way it
  came. A catch starts in mid-air, so a blocked one falls instead.
- A fall that meets a flight of stairs lands on its treads, as a jump does.
- A carried object prevents catching and hanging. Floors that need access, such
  as the private palace floors, still need it to pull up. NPCs never hang; a
  training bot that catches an edge pulls straight up.

Takedowns from above (#284)

- A strike with nobody within ordinary reach, made from a height, from an edge
  or in the air, can pick a body 1.8 to 9 m below and within 4.5 m. Without a
  lock it must be ahead, or behind when hanging. The choice reads public
  geometry only, so it reveals nothing about who is a player.
- The attacker moves along a swept arc to a spot 0.9 m from the target. Walls,
  roofs and floors that need access stop it.
- The attack resolves four ticks after landing. The defender gets the same
  nine-tick warning and parry window as on the ground, if they saw the drop
  start (ADR 0144). A parried attacker still
  lands, then staggers.
- Scoring and cooldown match a ground takedown. A Manhunt runner cannot stun
  from above.

## Consequences

The layout export carries the edges and the client keeps the nearest match for
each hanging body. A new public motion, `hanging`, means client, gateway and
worker must be from the same revision.

The dive itself lasts 0.5 to 0.9 s and is visible to everyone, but the private
warning starts only in the last nine ticks. The reach, height and timing values
are first choices to tune in play.

Pose math is portable and tested with g++. The native build, the look of each
pose, camera feel and frame cost still need a review in Unreal.
