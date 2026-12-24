# 0147 Pursuit: lock, radar, pulleys and contracts

## Context

The playtest asked for Assassin's Creed like pursuit: easy rooftops, a couple
of pulleys, a lock that works from far away, kills from above, a vague radar and
a mode with one target and one hunter each (#293).

## Decision

- Townsfolk never stop or throw off a player (#294). Holding run into a wall
  climbs at the nearest hold within 3 m (#295).
- Two pulleys, outside the climb links, lift whoever kicks them to a roof, on
  the streets west and east of the piazza. The rope hangs 1.3 m off the wall,
  past balconies and ledges. The counterweight needs five seconds to come back
  (#296). The client works out rider and counterweight from public positions;
  only the layout names them.
- The lock is local presentation: up to 45 m, also well above and below, kept
  1.5 s out of sight with the camera on the last place seen (#297). A locked
  target can be dropped on from 7 m across and 14.5 m above (#298).
- The radar is the only new thing the server says. Each player gets, in the
  private frame, one of twelve directions and one of four distance bands for
  their own quarry, twice a second; under 7 m there is no direction (#299).
  Nobody is told who hunts them.
- Contract mode (`contract`): one target and one pursuer each. A kill, a citizen
  struck or a wrong player gives the actor a new target; at most one other
  hunter's target changes with it (#300).

## Side channel

A client already knows every public position and the look it is after, so a
precise bearing would separate the human target from its lookalikes. The
direction therefore carries an error of up to 20 degrees, redrawn every three
seconds from a server-only seed, and the drawn crescent is wide enough to always
contain the true direction. A patient modified client can still narrow the
candidates by averaging; the radar is meant to narrow them for everyone. Tighten
the error or the refresh rate before any ranked use.

## Consequences

Client, server and match worker must be the same revision. Contract mode is
offered in solo training only: backend matchmaking and result storage still know
four modes.
