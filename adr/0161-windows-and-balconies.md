# 0161 Real windows and kitchen balconies

## Context

The piazza's upper windows were painted on solid walls and there were no
balconies. The owner asked for better windows, a way out of them and in from
outside, and balconies that match the kitchens of the tenement (#343).

## Decision

- Upper rooms have real openings, 1.5 m wide from 0.8 to 2.9 m above the floor,
  each with its own glazed casement, hung inside the wall and swinging outward.
  They start shut. A room to sleep in has one window,
  so its other walls take the beds. Every upper window that is drawn is real;
  stairwells have painted slits too narrow to be taken for one.
- From the room, facing a window: X opens or shuts it, V climbs out to hang from
  the course below and shuts it behind, and jump goes out of an open one and
  leaves it open. Hanging below it the same keys work from outside, and a jump
  with no direction climbs in. From there the facade's holds lead up, down and
  sideways as anywhere else.
- A shut window stops bodies, sight and blows. The server publishes the open
  ones in `openWindows`, which now allows up to 256.
- In the evening the windows of A, B and D are shut and open only from inside.
- Townsfolk and computer opponents do not use windows.
- The tenement's homes run workroom, camera, sala from the corridor to the
  front, so that the room where the household cooks reaches the facade. Each has
  a balcony 2 m wide and 1.4 m deep, off a door of its own that works like any
  other door. A balcony's edge can be climbed to from the holds below it and hung
  from to leave it. Its iron rail is only drawn.
- A portal under a balcony takes a flat lintel instead of an arch. Washing,
  flags and creepers are kept clear of windows and balconies.

## Consequences

- Homes changed their order and the windows take part of the walls, so
  furniture and seeded matches differ.
- Painted shutters, flowers and washing on the upper floors are gone with the
  painted windows.
- Layout and frames changed, so game and server must be updated together.
- There is no window sound and no window-specific body clip. Checked by rules
  and portable geometry tests; not yet seen in the engine.
