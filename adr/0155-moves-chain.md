# 0155 Moves chain

## Context

A climb, hop or pull-up ended with the body at rest, so it took another third of
a second to get going, and a jump pressed while it ran was thrown away (#336,
#278). Movement close to Assassin's Creed runs on from one move into the next.

## Decision

- When a climb, drop, door or pull-up ends and the player still holds a direction
  that is not backwards, the body leaves it already at walking or running pace in
  that direction. Otherwise it stops as before.
- A jump pressed in the last twelve ticks (0.4 s) of a move is kept and used on
  the first tick back on the ground, where it may also catch the next wall. An
  earlier press is forgotten, as is one made while holding at a window.
- The server decides both, from the same commands as before. The rules are the
  same for people and computer opponents. Townsfolk do not climb.

## Consequences

- No change to the wire format or the client.
- The climb still slows over its last moment before the pace returns.
