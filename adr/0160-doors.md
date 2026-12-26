# 0160 Doors that open and shut

## Context

The piazza's street entrances and homes were holes in the wall with leaves
painted beside them. The owner asked for wider portals that are shut until
somebody opens them, two ways of using them, townsfolk who always shut them, and
portals that stay open for trade or under a guard (#344, #251).

## Decision

- Thirty doors: the twenty street entrances, now 2.4 m wide with two leaves, and
  the ten front doors of the tenement homes. Doorways between rooms stay open.
- The server holds each door's state and publishes the open ones (`openDoors`).
  A shut leaf stops bodies, sight, blows and thrown things.
- Shops and the two guarded portals stand open by day and are not worked by hand.
  All other doors start shut.
- Interact (X) opens a shut door or shuts an open one, which stays as left. Pass
  (V, a new action) opens, walks through and shuts behind.
- Townsfolk and computer opponents open what stands in their way just before
  reaching it and shut behind them, including a door a person left open once they
  go through it. No door is shut on a body.
- The client swings the leaves in about 0.4 s. The art no longer paints them.
- Every stair that comes out on a roof is covered by a hatch (#346), the same
  kind of door lying flat. Shut, it is roof to walk on and stops whoever climbs.
  It is worked from beside it or from the stair; it does not open under somebody
  standing on it. V opens it and shuts it once that person is through.
- A guard stands beside each guarded portal (#264), facing the street. Walking
  in is refused until the guard has been asked, with X or V; asking always
  succeeds and holds for 45 s. Going out is free. Townsfolk and computer
  opponents stand a moment on the threshold before passing, so that waiting
  there gives nobody away. With the guard down nobody stops anyone. The two
  guards are townsfolk who used to listen to the crier; no city event calls
  them away.
- At tick 9000, the fifth minute, the shops and some palaces shut (#345).
  Shop portals and every street door of A, B and D are locked, as soon as their
  doorway is clear; the guarded portals never are. A locked door opens only from
  inside, and one left open lets anyone in. The townsfolk who live where every
  street door locks answer no call into the street that would end after tick
  7200, so nobody is left outside; others come home by a door left unlocked.
  The client knows the hour and which doors lock from the layout; no frame field
  changes. The light starts to turn at the same moment.

## Consequences

- A door left open is a clue, as the owner asked.
- Navigation ignores doors: everybody who is meant to pass one can open it.
- Layout and frames changed, so game and server must be updated together.
- A wider portal moves some street furniture, so seeded matches differ. The
  crowd-in-company check now averages three seeds: a single morning swings from
  3.8 to 5.3 whatever the width.
- There is no door sound yet. Checked by rules and portable geometry tests; not
  yet seen in the engine.
