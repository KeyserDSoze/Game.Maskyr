# 0164 What is looked at is walked to and used

## Context

Actions were offered only from the exact spot and facing the hand needed, so an
option could vanish until the player shuffled about (#354).

## Decision

- A new command, `use`, names a thing (`target`) and what to do with it
  (`link`, `VerticalUse`): a door or hatch, a window, a rim to climb down from,
  a hold to climb to, a pulley or a loose thing.
- The server decides everything: whether it is within 3.5 m and not walled off,
  where to stand, which way to face. The body walks there and the same rules
  that serve a hand already at the thing do the rest.
- Pushing the stick away, or any other command, takes the body back. After five
  seconds, or against something in the way, the walk is given up.
- Seats are taken from 2.4 m. Fighting is unchanged: nobody is walked to a
  victim.

## Consequences

- The client only chooses what is looked at; it cannot move a body further or
  through anything the stick could not.
- Game and server must be updated together.
