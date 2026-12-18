# Native art revision 5 — Piazza del Mercato (#148)

## First-city composition

Revision 5 turns the existing 80 × 60 m Hollow District study into a readable Italian market block. Four flush stone street bands lead around the central square; limestone borders frame the piazza; four differently plastered palazzi give the perimeter distinct color and roof rhythms. The house fronts add floor bands, shutters, projecting stone window surrounds, sills, doors, tile roof strips and two balconies. A shallow fountain anchors the north side of Piazza del Mercato, while four lamps mark its corners. The earlier market awnings and guild signs remain on the two canonical house entrances.

Stone, plaster, paving and roof details reuse the project's original procedural masonry/paving base-color, normal and roughness maps, tinted by the facade palette; fabric, iron and water use project-authored material instances. Geometry uses Unreal Engine BasicShapes. No imported, purchased or third-party assets are added. The plan contains 640 deterministic visual details, including 48 protruding window-frame pieces. They are static and have collision, navigation influence and shadow casting disabled. Batching remains deferred; the actor count is documented and no performance gain is claimed.

The authoritative district still has 33 collision boxes and 16 traversal links. The two accessible houses, 24-civilian routes, player spawns, movement rules, character catalog and role-neutral presentation remain unchanged. The new perimeter doors are decorative overlays on the existing boundary, not new openings. Characters appear through the existing vertical practice roster and renderer; this revision adds no character models or animations.

## Portable test gate

Tests were added before implementation. The city plan and editor integration tests failed before those features existed; the PBR material-wiring assertion failed while the city still used flat material instances. The follow-up dimensional-window test failed before the 48-frame plan and evidence were added. After implementation, the planner, market, dressing, integration, surface and art checks pass locally:

```sh
python3 scripts/test-district-city.py
python3 scripts/test-district-market.py
python3 scripts/test-district-dressing.py
python3 scripts/test-district-art-contract.py
python3 scripts/test-district-surfaces.py
python3 scripts/test-art-surfaces.py
python3 -m compileall -q scripts src/unreal/Editor
```

The presentation workflow now runs the city test against the exported canonical layout and checks that planning leaves the 33 boxes and 16 links intact. Its full source-check workflow is opt-in. The managed/Python build checkpoint is tracked separately.

## Native review remains open

On a Windows workstation with Unreal Engine 5.9, regenerate and dress the level, then launch the vertical practice client and inspect the map with characters from the piazza, street entrances, balconies and an upper-floor route. Capture the agreed game-resolution screenshots and review material scale, light/shadow readability, character contrast, clipping, navigation and frame cost. Run the package/cook gate after the map and material references are verified.

No Unreal editor, .NET SDK or PowerShell runtime is available in this managed workspace, so this source change has not been rendered, cooked or performance-profiled here. Issue #148 remains open until those native checks and screenshots are accepted.
