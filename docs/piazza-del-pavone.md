# Piazza del Pavone

The map matches are played on ([ADR 0150](../adr/0150-piazza-del-pavone-and-city-events.md)).

## Where things are

| What | File |
| --- | --- |
| Atlas data: houses, floors, room uses | `src/unity/Assets/Maskyr/Runtime/Rules/PiazzaAtlas.cs` |
| Walls, stairs, bridges, hoists, furniture | `VerticalPiazza.cs` |
| Townsfolk, their rounds and where city events can be held | `VerticalPiazzaPeople.cs` |
| Which events a match holds, when, and with how many | `VerticalCityProgram.cs` |
| What is said at them, in English and Italian | `src/unreal/Source/Maskyr/Public/MaskyrCityLines.h` |
| What people sitting together talk about | `src/unreal/Source/Maskyr/Public/MaskyrTalk.h` |
| Your music, voices and effects | [`audio/`](../audio/README.md) |
| Art plan and editor script | `scripts/pavone-dressing.py`, `src/unreal/Editor/dress_piazza.py` |

Game X is the atlas X minus 80; game Z is 64 minus the atlas Y.

## A match, minute by minute

Eight minutes at 30 ticks a second. Walls never move; people and light do.

No two matches need be alike. From 0:15-0:30 one thing happens at a time, for
35-50 seconds, with 3-10 seconds between; that is about eight in a match, out of
22, none twice in a match. The last minute (from 7:00) is always the call of the
night.

The match is also a day ([ADR 0162](../adr/0162-a-day-in-a-match.md)): morning
at the start, noon at 2:00, a golden afternoon at 4:00, sunset from 5:00 when
the shops shut and moonlight from 6:10. Lift the mouse to look at the sky.

Torches burn on the walls of every street and beside every start, and a lantern
hangs under each stall and under the loggetta. In a shaded alley the eye opens
wider, so neither the morning nor the night hides the way.

Crier, preacher, charlatan, auction, edict, musicians, jugglers, unveiling,
storyteller, astrologer, quarrel, dice, tavern, alms, patrol, procession,
wedding, funeral, dance, merchant, water chain and washing on the terraces.

Each draws its place, its crowd (from 4 to 24 people, not always the same
neighbours) and the order of its six lines, one every seven seconds. To add one:
a place and formation in `Scenes()`, its name in `VerticalCityProgram.Kinds`,
its words in `MaskyrCityLines.h`, then `python3 scripts/city-voices.py`.

## Climbing

Every outer face can be climbed. Run at a wall, or face it and jump, to catch
the lowest hold; keep holding toward the wall to go up hold by hold and over the
rim, away to come down. Jump with a direction leaps that way, to the side or
round the corner; jump with none goes up. C lets go, and at the edge of a roof
climbs down to hang. The holds are the stone courses under and over the windows
([ADR 0159](../adr/0159-hold-to-hold.md)), and every spring, leap and catch is
drawn from push to grip ([ADR 0163](../adr/0163-wall-movements-drawn-whole.md)).

## What you look at

In the Unreal game the actions hang on the thing itself: look at a door, window,
edge, hold, pulley, loose object or seat within about three metres and a prompt
shows its keys beside it. Press one and the character walks there, turns and does
it; pushing elsewhere takes control back. Space jumps out of a window or up to a
hold only from about two metres and not while running, so ordinary jumps stay
jumps ([ADR 0164](../adr/0164-walking-to-what-is-looked-at.md)).

## Windows and balconies

Every window drawn on the upper floors can be used. Face it from the room: X
opens or shuts it, V climbs out to hang below the sill and shuts it behind,
Space goes out of an open one and leaves it open. Hanging under it the same keys
work from outside, and Space with no direction climbs in. In the evening the
windows of the Palazzo dei Velluti, Villa degli Aironi and Casa della Lanterna
open only from inside. Each tenement kitchen has a balcony off a glazed door:
walk out on it, climb up to it from the street, or press C at its edge to hang
from it ([ADR 0161](../adr/0161-windows-and-balconies.md)).

## Doors

Street portals and home doors are shut until somebody opens them. X opens or
shuts the one before you; V opens it, takes you through and shuts it behind.
Townsfolk always shut up after themselves, so a door standing open says somebody
careless went that way. Stairs come out on the roofs through hatches, worked the
same way, from the roof or from the stair; shut, they are roof to walk on. Shops
stand open by day, as do the portals a guard keeps. A guard stands beside the
open portal of each great palace: press X or V to ask, and he always lets you
in; going out needs no leave ([ADR 0160](../adr/0160-doors.md)).

At the fifth minute the shops shut their doors, and so do the side doors of
Palazzo dei Velluti and Villa degli Aironi and every door of Casa della
Lanterna. From the street they will not open: go in by the roof, by a bridge, or
behind somebody who left one open. From inside they always open.

## Sitting and talking

Settles, benches and the throne can be sat on. Stand by a free place and press
X; X again, or moving, gets up. Townsfolk sit about the houses, many in pairs: a
settle keeps a third place free, and where a bench is full you can stand before
it ([ADR 0153](../adr/0153-seats-and-talk-without-the-server.md)).

Two or more together trade six lines on one of twelve subjects of 1508, pause,
and move on. Sit beside them, or stand before them facing the seat, and you can
press 1 to ask something, 2 to have your say and 3 to change the subject. The
words are written in `MaskyrTalk.h`; after editing them run
`python3 scripts/city-voices.py`.

## Company in the streets

The twelve shoppers set out in threes. Townsfolk on their rounds call to one
another from a few steps away, walk on together, stop, talk and part, then go back
to their errands. Speak to one of them to walk in their company. A company within
earshot is heard like those sitting, and facing one of them you can join in.
Guards keep to their beat.

## Homes and thieves

The first floor of the Corte dei Tintori is a tenement: ten small homes off a
narrow common corridor, five on each side. Each has its own front door and three
rooms one behind the other, parted by boards: the room of the trade, the camera
with the bed, and on the front the sala with the hearth, the table and the
balcony. The sala and camera follow the houses of the time; the separate room for
the trade and their order are choices of the game.

| Home | What gives it away |
| --- | --- |
| Baker | kneading chest, racks of loaves, peels, sieves, flour on the floor |
| Weaver | loom, hanks and bolts of cloth, baskets of yarn |
| Spinner | spinning wheel, flax and tow under the beams, spindles |
| Dyer | cauldron, dye jars, coloured cloths on poles, dye on the floor |
| Porter | yoke and pails, ropes, sacks, a cradle and many beds |
| Carpenter | workbench, planks, saws and frames, shavings |
| Washerwoman | washtubs, linen on lines, washboards, lye jar |
| Cobbler | bench, lasts, hides, shoes by the shelf-load |
| Cutpurse | cloaks and masks of other men, loot, purses, a strongbox |
| Burglar | coils of rope, a hook, a short ladder, keys, plate, a strongbox |

Two of the townsfolk, the cutpurse and the burglar, steal across a stall counter
once a match each. The cry goes up, the thief runs for it by the hoist, or up the
wall of the inn and back over the scaffolding, takes the stairs down, puts the
takings in the strongbox at home and stays there. To the other players the thief
is one more body running. Nobody else makes themselves at home in another
household's rooms.

## Carrying things

Some of those who walk the streets fetch jugs, baskets, barrels and crates,
carry them across the quarter and set them down, half of them already loaded as
the match opens. They reach no further and walk no faster with a load than a
player does.

## Beds and the evening

X by a free bed lies down in it, X again or moving gets up; a double bed takes
two. About a dozen townsfolk keep to their bed all match, ill or grand. Others
nap now and then on their round, and from 6:30 many of them make for a bed and
stay there.

Whoever dies comes back in a street, room or roof chosen at random, at least
15 m from the other players.

## Checking it

```bash
dotnet test tests/backend/Domains.Tests -c Release --filter "FullyQualifiedName~VerticalPiazzaTests"
dotnet run --project src/tools/MatchHarness -c Release -- --vertical-layout-piazza piazza.json
MASKYR_PIAZZA_LAYOUT=piazza.json python3 scripts/test-pavone-dressing.py
python3 scripts/test-city-audio.py
```

On Windows, `start-maskyr.ps1 -RebuildGraphics` rebuilds the art after the
layout or the plan changes.
