# 0157 A stumble, a fall and a rise

## Context

The only clip for being stunned was a knockdown that looped: a stunned figure
fell, popped upright and fell again for five seconds, and a parried attacker
showed the same fall for 0.4 s (#338, #278).

## Decision

- The client times the public staggered flag, the only thing it is told. The
  first 0.55 s is a stumble, which outlasts the 0.4 s of a parry.
- A flag still raised then plays the knockdown once, holds it on the ground,
  and plays the existing get-up clip so that it ends as the five second stun
  does. A blow that lands while down keeps the figure down.
- The stumble is one more clip of the pack, `Idle_Shield_Break`. Heads stop
  following the camera and bodies stop leaning while staggered.
- The same for players, computer opponents and townsfolk.

## Consequences

- The character pack must be imported again (`-RebuildGraphics`).
- A figure first seen halfway through a stun starts from the stumble.
- Checked by portable tests; not yet seen in the engine.
