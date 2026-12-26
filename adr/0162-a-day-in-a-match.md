# 0162 A match is a day, under a sky you can look at

## Context

The mouse stopped before the horizon, so the sky was never seen, and the light
only darkened at the end of a match. The owner asked for both: to lift the head
to the sky, and a day and night that can be seen (#349, #350).

## Decision

- The pitch goes from 65 degrees down to 80 up. From 10 degrees down nothing
  changes. Above that the camera comes in behind the body, stops short of the
  ground and turns its eye up (`MaskyrCameraRig.h`).
- The eight minutes are one day, read from the server's tick, so every player
  sees the same sky: morning at the start, high noon at 2:00, the golden
  afternoon at 4:00, sunset from 5:00 when the shops shut, moonlight from 6:10
  (`MaskyrDaylight.h`). Home and the menus rest in the golden afternoon.
- One directional light is the sun and later the moon. It changes over while
  its intensity is zero.
- Unreal's sky atmosphere draws the sky and the sun. A dome over the city adds
  what it lacks: drifting clouds, stars and a moon (`sky_material.py`). The sky
  light captures the sky as it changes.
- The sky is only a finish. If its material is missing or does not compile, the
  graphics rebuild removes it and the game keeps the plain sky.
- At night the eye adapts further, so streets stay readable by moonlight.

## Consequences

- The graphics rebuild is needed for clouds, stars and moon.
- Night hides people better than day, which favours whoever stalks in the last
  minutes. To be judged in a playtest.
- Real-time sky capture costs some GPU time.
- The values are checked by portable tests and the shader by a shader compiler;
  none of it has been seen in the engine.
