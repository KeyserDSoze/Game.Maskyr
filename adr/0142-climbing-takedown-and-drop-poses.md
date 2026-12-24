# 0142 Climbing, takedown and drop poses

## Context

The owner asked for movement close to Assassin's Creed, including jump, ledge
grab and kill animations (#278). A climb played one ladder loop with hands
reaching for scattered holds, a jump looked the same standing or running, and a
kill was an ordinary swing next to the target.

## Decision

This is presentation only. The server still owns position and timing, the C#
rules are unchanged, and every choice reads public pose and authored layout, so
nothing shows who is a player.

Climbing (#279)

- The client recognises the authored climb from the body position and the layout
  path: run-up, wall, or stepping over the top.
- On the wall a still body is posed with inverse kinematics on all four limbs.
  Each hand and foot keeps its point while the body rises, then reaches one
  metre higher; opposite hand and foot move together. An authored hold within
  30 cm wins over the plain wall point. Near the top the hands take the edge.
  The drawn body closes 22 cm on the wall. This replaces the per-hand hold
  selector of ADR 0113 and ADR 0123.
- Stepping over the top plays the clamber clip at the pace of the route.
- Under a window sill both hands rest on the sill and the feet brace below.

Jumping and dropping (#280)

- A takeoff at 3.5 m/s or more holds a running stride for .42 s.
- A drop of 1.8 m or more ends in a roll when moving, or a deep landing when
  still. The `roll` clip makes 20 Renaissance clips.

Takedowns (#281)

- The attacker's drawn body closes to 44 cm behind or 55 cm in front of the
  target. One hand takes the shoulder, the other draws the blade back and drives
  it in. An arm that cannot reach keeps the plain swing.
- A target struck from behind turns as it falls.

Not included: hanging and shimmying along ledges, and takedowns from above.
Both move the body in ways the server does not simulate and need a gameplay
decision.

## Consequences

Pose math is portable (`MaskyrBodyMotion.h`) and tested with g++. A layout test
checks that the authored climbs are recognised. A character pack with 19 clips no
longer loads: rebuild with `-RebuildGraphics`. The native build, the look of each
pose, camera feel and frame cost need a review in Unreal.
