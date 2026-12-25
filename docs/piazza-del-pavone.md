# Piazza del Pavone

The map matches are played on ([ADR 0150](../adr/0150-piazza-del-pavone-and-city-events.md)).

## Where things are

| What | File |
| --- | --- |
| Atlas data: houses, floors, room uses | `src/unity/Assets/Maskyr/Runtime/Rules/PiazzaAtlas.cs` |
| Walls, stairs, bridges, hoists, furniture | `VerticalPiazza.cs` |
| Townsfolk, their rounds and the city events | `VerticalPiazzaPeople.cs` |
| Art plan and editor script | `scripts/pavone-dressing.py`, `src/unreal/Editor/dress_piazza.py` |

Game X is the atlas X minus 80; game Z is 64 minus the atlas Y.

## A match, minute by minute

Eight minutes at 30 ticks a second. Walls never move; people and light do.

| From | To | Event |
| --- | --- | --- |
| 0:20 | 1:20 | The town crier gathers a crowd |
| 1:35 | 2:35 | A merchant arrives with porters |
| 2:50 | 3:40 | The guard changes its round |
| 4:05 | 5:00 | The tavern spills into the street |
| 5:10 | 6:00 | Musicians at the fountain |
| 6:05 | 7:00 | Washing goes out on the terraces |
| 7:00 | end | Dusk |

## Checking it

```bash
dotnet test tests/backend/Domains.Tests -c Release --filter "FullyQualifiedName~VerticalPiazzaTests"
dotnet run --project src/tools/MatchHarness -c Release -- --vertical-layout-piazza piazza.json
MASKYR_PIAZZA_LAYOUT=piazza.json python3 scripts/test-pavone-dressing.py
```

On Windows, `start-maskyr.ps1 -RebuildGraphics` rebuilds the art after the
layout or the plan changes.
