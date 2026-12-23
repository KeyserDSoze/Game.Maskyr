# 0136 Fluid movement, guarded posts and warm fill light

## Context

A playtest reported that the character stopped dead against objects and
people, climbed tables while merely turning near them, and jumped in a long
floaty arc. Palace staff wandered, shops were empty, and shadows and interiors
read as blue.

## Decision

- A blocked body steps around a narrow obstacle or person before it halts.
  Wide walls still stop it.
- Anyone not holding a post yields when shoved, residents and players alike,
  so the reaction never reveals who is controlled. A runner shoves at once; a
  walker after a short lean. The yielder complains and the pusher slows briefly.
- Furniture (rise below 1.3 m) is mounted only by a jump aimed at it. Walls
  commit automatically only after the heading has held steady. Walking off
  low furniture hops down.
- The jump rises about one metre and lands within 0.9 s. A jump toward a
  ledge within arm's reach catches it.
- The palace guard and every shopkeeper stand at fixed posts and cannot be
  shoved. The guard must still be asked for entry.
- The sky light captures a blue sky, so its tint is chosen from the resulting
  fill colour, not from how warm the tint itself looks.

## Consequences

A district match now has 43 bodies: four players, 24 street civilians and 15
shopkeepers. Native frame rate with the larger crowd needs measuring.

## Verification

Domain tests cover the movement, post and walkability rules. In Unreal, check
shove and jump animation, snapshot smoothness, daylight in shade and indoors,
and frame time.
