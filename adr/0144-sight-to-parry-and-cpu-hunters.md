# 0144 A blow must be seen to be parried, and how CPU opponents behave

## Context

A playtest reported that CPU opponents seemed immortal (#289). A parry was
allowed from any direction, so a blow from behind was warned and answered like
one from the front. Standard bots parried 65% of the time after 3-7 ticks
(0.1-0.23 s) and countered at once, while the attacker was still staggered.

## Decision

Seeing (#289)

- A blow can be parried only if the defender saw it start: the attacker is
  within about 100 degrees of where the defender looks. From further round there
  is no warning and no parry. The rule is the same for players and bots, on the
  ground and from above.
- The server decides it from public positions and facing when the attack begins.

Bot tempo (#289)

| Difficulty | Parries | Reaction | Strikes back after |
|---|---|---|---|
| Beginner | 15% | 7 ticks | 24-36 ticks |
| Standard | 30% | 6-7 ticks | 15-24 ticks |
| Expert | 50% | 5-7 ticks | 9-15 ticks |

- The HUD says why nothing fell: only the assigned target can be taken down, and
  striking another rival or a citizen costs points.

## Consequences

Coming up behind someone always works if they do not turn round. This also
applies between human players. The values are a first setting to tune in play.
