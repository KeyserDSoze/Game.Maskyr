# 0163 A movement on a wall is told and drawn whole

## Context

The playtest asked that hanging and leaping from hold to hold be very fluid.
The client only saw a body slide from one place to another and moved the hands
to whatever ledge fitted it at each instant (#342).

## Decision

- While a body makes a movement on a wall, the frame says so in `moves`: its
  kind, where it starts, where it ends and how far along it is in ticks. The
  list is left out when nobody moves.
- The client draws springs, leaps, shuffles round a corner and catches from
  that: the hips gather and push, the leading hand goes first, the knees come up
  in the air, and the body sinks under the new hold and settles
  (`MaskyrEdgeMoves.h`). Pulling up and climbing down keep their clips.
- The movement is the server's and is unchanged; this is drawing only.

## Consequences

- Only bodies that are seen are listed, and the list says no more than watching
  them would. Townsfolk do not hang, as before.
- Game and server must be updated together.
- The poses are checked by portable geometry tests. There are no new authored
  clips, and none of it has been seen in the engine.
