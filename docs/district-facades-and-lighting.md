# District facades and lighting

Issues #164 and #165 extend the v3 district presentation. The authoritative layout, collision, traversal links and server rules remain unchanged.

## Facades

The original procedural facade planner covers the visible faces of all 17 buildings. It places lime plaster, stone plinths, cornices, recessed-looking glazing, timber sashes, shutters and a mix of arched and flat lintels. Entrances and both ends of each bridge passage are cut out of the dressing. Glazing is a visual treatment on solid walls and does not add a traversable window.

The editor groups the facade pieces by material in hierarchical instanced static meshes. Other city dressing still uses individual actors. The optional Renaissance kit supplies stairs, towers, chimneys and selected props. The district facades no longer depend on its imported wall modules. Canonical walls and floors remain visible, while replaced props keep their collision.

Original seamless plaster maps are generated locally. The source and lighting hashes, face and instance counts, and batch counts are included in the dressing evidence. The editor checks collision on the authoritative geometry before dressing.

## Lighting

The native scene uses a softer warm sun, neutral sky fill, lighter atmospheric haze and restrained exposure and contrast. Covered spaces adapt gradually. The indoor console variables in MaskyrPracticeView remain available for tuning during capture. Local lights are described in "Period lighting and Florentine interiors" below, which replaces the lantern and floorboard notes of earlier revisions.

## Plaza lighting and interior stair revision

The plaza uses a lower, warmer sky fill and neutral shadow grading. Bloom is
reduced and street lanterns have shorter, shadowed falloff. Window glass has a
smokier tint and higher roughness to reduce blue reflections. These settings
are starting values for native visual review.

Ground-to-loft stairs now use explicit timber treads, risers, posts, handrails
and a landing inside each authored stair well. The imported stair modules are
no longer placed. The visual pieces use the existing traversal coordinates and
remain collision-free. Upper-storey flights retain their existing dressing.

Run `python3 scripts/test-district-interior-stairs.py` and
`python3 scripts/test-district-lighting.py` for the portable checks. Rebuild the
graphics package with `.\scripts\start-maskyr.ps1 -RebuildGraphics` on Windows.
Inspect the plaza in sunlight and shade, and walk from each shop to its loft.
Native lighting, material appearance and stair alignment still require a play
review in Unreal.

## Walkable stairs and furnished upper storeys

Walk toward an interior stair to ascend or descend. Movement controls progress
along the flight and can stop or reverse it. Cross the landing to reach the next
flight. Upper flights alternate lanes and their floor openings follow the
authoritative paths. Crates have been moved away from the first stair approaches.
Upper storeys have collision-backed beds, wardrobes and tables, placed clear
of routes.

The revised lighting reduces sky fill and bloom and uses warmer, rougher window
surfaces. Rebuild with `.\scripts\start-maskyr.ps1 -RebuildGraphics` on Windows
to see the new dressing. Review daylight, shaded entrances and both directions
of every stair in the native client.

See ADR 0129 and run `python3 scripts/test-district-storey-furniture.py`,
`python3 scripts/test-district-storeys.py` and
`python3 scripts/test-district-stair-rails.py` for the portable checks.

## Verification

Run the portable checks with

```text
python3 scripts/test-district-facades.py
python3 scripts/test-facade-surfaces.py
python3 scripts/test-district-lighting.py
python3 scripts/test-district-art-contract.py
```

On Windows with the configured Unreal toolchain, run `.\scripts\start-maskyr.ps1 -RebuildGraphics` to regenerate the map and package. Capture the piazza, street corners, doorway interiors, bridge entrances and roof approaches. Check for seams, shadow acne, clipping, exposure transitions and frame time on the target hardware. Native compilation, cooking, screenshots and performance review remain required for visual acceptance.

## Architectural finish and camera

Corner stones alternate in width and ground-floor windows include iron grilles on selected bays. Piazza paving uses separate cut stones with visible joints and a radial pattern around the fountain. Facade details share the material batches and remain outside the entrance and passage openings.

The native vertical client starts closer to the character at a lower angle. Middle mouse switches shoulders. Mouse orbit applies input deltas with project mouse smoothing disabled. Vertical camera follow softens small steps with bounded lag, and the camera collision sweep includes shake. Verify mouse response, shoulder switching, stairs, jumps and tight alleys in a native capture.

## Planting, water and landing motion

Selected street-facing upper windows have stone planters, foliage and flowers.
Their placement avoids the authored traversal corridors. The fountain uses an
original periodic normal map animated by two material panners.

Jump takeoff follows an observed grounded pose. Landing blends a brief pose
over the continuing locomotion cycle, including during a run. Interrupted falls
and midair observations do not fabricate takeoff. These are cosmetic changes
and preserve authoritative movement. Capture short jumps, running landings,
falls and bridge traversals with the native character pack to assess the result.

## District instance batching

Collision-free city primitives are grouped by shape, material density and shadow
setting. The fixture groups approximately 4,400 decorations into fewer than 120
hierarchical instance actors. Roof caps and imported kit modules remain separate.
The actual frame-time benefit and culling behavior require native profiling.

## Architectural grip edges

Facade revision 2 aligns dressed-stone courses to the authoritative grip heights.
The courses run along the wall and stop at doors, bridge openings and window
surrounds. Windows are placed clear of the grip edges. Separate route pegs,
vertical route pilasters and kit climb markers have been removed. Collision and
traversal remain unchanged. Review the edges at close range and during climbs in
the native client to confirm their visual alignment.

The climb presentation turns the current body transform toward the authored
wall normal with elapsed-time smoothing. Verify the turn at the first grip,
during ascent and when releasing the wall in the native client.

## Sculpted piazza and curved window heads

The fountain uses original metric meshes with a stepped base, scalloped basin,
carved reliefs, a fluted stem and a draped figure. The two water surfaces remain
separate and retain their animated material. Market awnings use curved fabric
panels with sag and scalloped hems, supported by timber frames.

Facade revision 3 replaces stepped window heads with curved stone voussoirs
and matching arched glazing. The same meshes are instanced on all four wall
orientations. Openings and traversal clearances are preserved.

Lantern glass uses a warm emissive material. Four street lamps have bounded
local fill lights. Wall lanterns remain emissive without adding point lights.

## Regeneration and checks

Set `MASKYR_BLENDER` to the Blender executable or pass `-Blender` to the
package launcher. Graphics preparation exports six FBX meshes into
`TestResults/Unreal/district-meshes`. The Unreal importer verifies the source
and file hashes in the generated manifest before importing them into
`/Game/Generated/DistrictMeshes`. The dressing report records the source
hashes and mesh and light counts.

Run the portable checks with

```text
python3 scripts/test-district-meshes.py
python3 scripts/test-district-mesh-import.py
python3 scripts/test-district-facades.py
python3 scripts/test-piazza-life.py
python3 scripts/test-district-lighting.py
```

For native acceptance, regenerate graphics with the existing Windows launcher,
then inspect the fountain from street and elevated viewpoints, the awnings
from below, arched windows on each side of a building, and the lanterns under
daylight and in shade. Check material seams, light overlap, collision alignment
and frame time. Blender previews and portable checks do not replace this review.

## Continuous motion and window planting

Facade revision 4 uses original curved leaves, stems and petals in window
boxes. The plants share the district mesh export and instance batches.
Graphics preparation now exports eight FBX meshes.

Grounded Renaissance characters retain their walk phase through starts and
stops. An independently looping idle pose blends in at low speed. Transitions
also retain the outgoing locomotion blend. Social, airborne and other
non-grounded states keep their existing clip selection.

Free-look recovery, shoulder and follow movement use elapsed-time damping.
Movement direction remains latched while the camera returns. Focus loss
releases free look. The native camera sweep still constrains the final view.

The shared presentation curves can be checked with a C++17 compiler.

```text
g++ -std=c++17 -Wall -Wextra -Werror scripts/test-presentation-math.cpp -o /tmp/maskyr-presentation-math
/tmp/maskyr-presentation-math
python3 scripts/test-native-air-motion-contract.py
python3 scripts/test-native-camera-contract.py
python3 scripts/test-district-facades.py
```

Review starts, stops, turns, free-look release and window planting in the
native client at different frame rates. Portable checks cover the curves and
source contracts. They do not establish native animation quality.

## Street entrances and local light units

Facade revision 5 adds timber shop surrounds at supported street entrances.
The planner reserves their footprint before placing windows and stone grip
courses. The dressing report records the number of shopfronts.

Local point lights explicitly use lumens and inverse-square falloff.
Loft, room and street presets start at 800, 1,400 and 2,200 lumens
respectively. Check exposure, near-light hotspots and frame time in the
native scene after rebuilding graphics. These values remain subject to
that review.

## Interior floorboards

Room and loft floors have staggered oak boards in three restrained
timber tones. Boards leave stair wells open and sit below room rugs.
Three collision-free instance batches carry the floor detail. The
dressing report records the planner hash and instance count.

After rebuilding graphics, inspect the floors at grazing angles and
check stairs, rug edges and frame time in Unreal. See ADR 0105.

## Outer street paving

Staggered flagstones and narrow edging follow selected street-facing
frontages outside the plaza. The planner leaves building footprints,
the plaza and the district boundary clear. Three collision-free batches
carry the paving. Inspect seams and transitions after rebuilding graphics.
See ADR 0106.

## Ground-floor trade interiors

Taverns contain communal tables and serving shelves. Apothecaries have labelled
vessels and preparation equipment, textile workshops have looms and cloth
racks, and pottery workshops have a wheel, kiln and drying shelves. Painted
friezes and signs identify the trades. The two houses include everyday objects
around the hearth and table.

The domain exports fixture bounds for both collision and visual dressing.
Run `python3 scripts/test-district-shop-interiors.py` after regenerating the
district fixture. Rebuild graphics with
`.\scripts\start-maskyr.ps1 -RebuildGraphics` to see the changes in Unreal.
See ADR 0130 for the design and visual review requirements.

## Stair traffic and interior routes

Walk toward an interior stair to enter it. Movement controls ascent and
descent, including stopping and reversing. Descending travellers have
priority. Hold **Left Ctrl** to move toward the side, including before
meeting someone. Running upward triggers a brushing gesture at close range.
Requests and complaints appear in the HUD with conversation audio.

Residents use the same lateral movement and can visit upper storeys. Interior
routes avoid furniture, walls and open stairwells. Trade emblems beside the
doors identify the different workshops.

Rebuild graphics with `.\scripts\start-maskyr.ps1 -RebuildGraphics` to see
the updated stairs, emblems and materials. Review both directions with
residents and check shaded interiors in the native client. See ADR 0131.

## Local lighting and varied workspaces

Local lanterns now cast shadows on every inhabited floor. Their bounded
reach and warm glass reduce light spilling through walls. Window recesses
and fountain water use darker, less reflective finishes.

Repeated trades vary their workstation positions and tools. The two houses
have different furniture arrangements and upper storage. Floorboards and
ceiling decoration follow the full stairwell openings.

Rebuild with `.\scripts\start-maskyr.ps1 -RebuildGraphics`. Inspect the
shaded rooms and plaza in Unreal, and measure frame time with the local
lights enabled. See ADR 0132.


## Palace portals and trade fronts

The two piazza residences use screened vestibules and central stone stairs.
Their portals, painted halls and inlaid floors distinguish them from the
working shops. Street-facing masonry varies by building, and trade displays
use distinct colours and forms. The finishes do not change collision.
See ADR 0133 for the geometry and review checks.

## Lanterns, balconies and movement

The district lantern planner replaces round glowing globes with tapered flames
and iron cages. Local light sources use amber colors and bounded, shadowed
falloff. Rebuild the graphics package to regenerate the map and materials.
Check shaded interiors and the piazza in daylight in the native client.

Balconies frame the authored wall-climb landings. Additional building faces
receive climb stations where the completed district leaves enough clearance.
The central opening remains clear for the climb. Stairs on all interior
flights share swept support and side collision in the simulation. Walk toward
the first riser to ascend or descend. C releases a wall grip or starts an
available drop. S remains backward movement.

The contextual card is drawn only when it has text. The optional control
legend remains available through the hints setting. The jump launches at
4.8 m/s, rises about a metre and lands within 0.9 s, with an airborne pose
scrubbed across it and a landing blend (ADR 0136).
The contextual elimination timeline grants the actor two seconds of protection
from eliminations after a confirmed elimination. Its camera and pose remain
based on the public windup to avoid exposing hidden roles.

See issues #253, #254, #255 and #256. Run the focused presentation checkpoint
and managed build checkpoint. Native compilation and visual review require
the configured Unreal toolchain.

The live reference and native workers now create the v3 district and use its
own roster. Frame validation and native collision bounds cover the same map.
The owner receives a private confirmation of an elimination for a brief
follow-through camera and pose. Other clients continue to see the public
windup and recovery.


## Residential rooms and windows

The current district adds solid partition walls with doorways to large ground
and upper rooms where clearance permits. The two piazza palazzi and eligible
lofts have a hinged window and a neighbouring supported balcony. The sill remains clear below the window so a
traveller can hang outside and release into the street. The window state and
the ability to cross it are owned by the match simulation.

Approach and face the window, then use X or click to open it. Move forward to
cross the sill and hang outside. Space climbs across to the balcony, and C
releases the grip. From the balcony, approach the opening to return inside.
Closing is refused while someone occupies the opening.

Unreal's Python Color constructor takes BGRA positional arguments. District
lights use named RGB channels and verify the stored light color during
generation. Rebuild the graphics after pulling changes to replace previously
generated lights. Native appearance and movement still require review in Unreal.

The window openings are cut into the collision geometry and the facade dressing.
Other decorative windows remain closed. The surrounding stone and balcony
ornament is collision-free, while the balcony slab supports the traveller.
Run the focused presentation checkpoint and managed build checkpoint to verify
the canonical layout, window state and light conversion. The native package
must be rebuilt to observe the new geometry and light colors. See issue #261.

## Period lighting and Florentine interiors

Every local light has a visible source. Upper-floor facade windows are repeated
inside with a stone surround, an oiled-linen frame and shutters, and let
daylight in, except where a partition, stair or doorway meets the wall. Shops
are lit by their open door. Flames are oil lamps,
candle crowns, hearth fire, table candles, devotional lamps and street
tabernacles. Glass globes, ceiling chain lamps and lamp posts are gone.

| Planner | Draws |
|---|---|
| `scripts/district-spaces.py` | the enclosed rooms the others work on |
| `scripts/district-daylight.py` | inside windows and daylight sources |
| `scripts/district-flames.py` | flame fittings and their lights |
| `scripts/district-ceilings.py` | joists and terracotta tiles |
| `scripts/district-floorboards.py` | herringbone terracotta floors |
| `scripts/district-room-ornaments.py` | painted hangings and friezes |

`scripts/district-lighting.py` holds the presets in lumens and
`scripts/district-light-meter.py` estimates what each room receives. Change a
preset there and run

```text
python3 scripts/test-district-period-lighting.py
python3 scripts/test-district-florentine-interiors.py
MASKYR_EXPORTED_DISTRICT=<exported district.json> python3 scripts/test-dress-vertical-run.py
```

The last one also runs the launcher's PowerShell gates when `pwsh` is
installed. Export the game district with `dotnet run --project
src/tools/MatchHarness -c Release -- --vertical-layout-v3 <path>`.

After `.\scripts\start-maskyr.ps1 -RebuildGraphics`, check in Unreal: rooms by
the windows and deep inside, the noble house, a shop, the model house, the
shrines in shade, exposure when entering and leaving, and frame time. Search
the editor log for `Light draw distance unavailable`. See ADR 0141.
