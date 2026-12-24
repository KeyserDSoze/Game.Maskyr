# 0146 Everyone who walks the city has a trade

## Context

Only twelve of the townsfolk walked, three listeners never moved, and walkers
could stand frozen for minutes (#287, #291). A body that never moves, or one
that stops like a statue, stands out from the people a player hides among.

## Decision

- A trade says where someone goes: shopper, water carrier, porter, messenger,
  devout, patron, artisan or idler. It is server data and has nothing to do with
  the look.
- Stops are places in the street (fountain, crate, wagon, stall, palace gate,
  preacher) or a visit to a room of the right kind (tavern, apothecary, weaver,
  potter, home). The preacher's first listeners are devout and move on.
- Twelve more walkers bring a district match to 57 bodies: four players and 53
  civilians.
- People with an errand leave a conversation after 20 to 32 seconds. The rule
  does not look at who else is in it, so it reveals no player.
- Walkers move at the players' walking speed. They get unstuck on foot: go round
  whoever is in the way, plan again, step back from a taken stair landing or
  from someone face to face, and in the end call elsewhere. Nobody teleports.
- Nobody starts a conversation at the head or foot of a flight.

## Consequences

Client, server and match worker must be the same revision. The client draws up
to 57 skinned bodies; frame rate has to be checked on a real machine. A player
who stands on a landing can hold someone on the stairs for as long as they stay
there.
