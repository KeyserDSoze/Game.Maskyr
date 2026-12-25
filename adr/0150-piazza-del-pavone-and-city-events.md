# 0150 Piazza del Pavone and a city that changes

## Context

The playtest found the v3 district monotonous: stairs standing in the middle of
rooms, a street of identical balconies, empty rooms and few people (#312). A
level atlas describes what replaces it: the Piazza del Pavone, a 160 x 128 m
quarter of 1508 with eight houses around a square, where the inside of a house
matters as much as its roof and the street.

## Decision

- The matches play on a new map, `piazza-del-pavone-v1`. Its geometry follows
  the atlas and is kept as data in `PiazzaAtlas.cs`. The v3 district stays in
  the code for its tests and is not played.
- Eight houses, A to H, each with its own use, colour and front. Flights stand
  in stair rooms against an outer wall, never in the middle of a room. Covered
  bridges, roof links, hoists and three gaps that cannot be jumped connect them
  at height (#313, #314).
- 147 townsfolk, most of them indoors, each with a round of their own across
  rooms and floors (#315).
- The atlas places eight players. A match still has four seats, drawn from the
  eight places by its seed, until #316.
- The city changes during a match without moving a wall (#318). Each match
  draws its own programme from its seed (`VerticalCityProgram`, #319): about
  eight of 22 things that can happen, in random order and places, one after
  another, then dusk for the last minute. The size of the crowd, who comes and
  the order of what is said are drawn too. The server sends those people on
  errands between the drawn ticks.
- A frame names what is happening, since when, where and the number of the line
  being said (`city`), the same for every seat, so it tells nothing about who is
  a player. Words are never attached to a body. The client keeps the words in
  English and Italian (`MaskyrCityLines.h`), shows the notice, subtitles a line
  within 22 m of the place and, at dusk, lowers and warms the sun.
- Sound is optional and the project owner's: files in `audio/` are imported by
  the graphics rebuild and play before the synthetic study (#320).
- Art is planned in plain Python from the exported layout
  (`scripts/pavone-dressing.py`), checked here, and placed by a thin Unreal
  editor script. No bought or third-party art.

## Passing one another

The piazza's flights and doorways are narrower than the older ones, and people
stopped for good in them. On a flight too narrow to pass in the middle both step
aside. A townsperson held on a flight for two seconds, or twice running in a
doorway or passage of the piazza, slips past for a moment.

## Consequences

- The server, the native client and the browser page must be the same revision:
  the map, the frame bounds (80, 64, 22 m), 151 bodies and the `city` field
  changed together.
- Not yet done: eight players (#316), the music and voice files themselves (the
  folder for them exists; #266), lanterns that light up at dusk, and everything
  that needs the engine: the native client changes are not compiled and the art
  has only been seen in a software preview.
