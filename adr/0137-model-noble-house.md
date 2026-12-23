# 0137 A model noble house before the other buildings

## Context

A playtest reported that houses, palaces and shops do not read as real places:
stairs look alike, buildings are interchangeable and large floors are half
empty. The owner asked for one complete noble house to approve before its
design is repeated (#267).

## Decision

- The western piazza house becomes a building of kind `palazzo` in district v3:
  two 3.6 m floors, a pitched tiled roof over the front and a roof terrace
  behind. The other piazza house and the v2 study map do not change.
- The rules own walls, openings, stairs, balconies, furniture collision and the
  household in `VerticalPalazzo`. The layout export carries a `palazzo` object,
  and `scripts/district-palazzo.py` dresses only what that data describes.
- A grand stone stair and a narrow timber stair reach the roof from inside.
  Balconies and sills give a second route from the street.
- Six windows open straight onto balconies without a hang. Balconies are
  public; the floors and the roof still need the guard's invitation.
- Six barred ground-floor windows are real openings filled with hidden
  collision, so they show daylight and are as solid as wall (#271).
- Every window has a daylight source just inside it, open or closed, and a
  closed shutter is glazed: dark from the street, lit from the room.
- The guard keeps the door. The lord and a maid stay on the noble floor and a
  cook on the ground floor, each with their own rounds. Ordinary civilians
  still visit, so a body inside reveals nothing about its controller.
- The pitched roof is drawn over hidden stepped collision, so no surface is a
  walkable slope.
- Two arcade columns in front of the house are removed to show the facade.
- The generic facade, painted-hall, ornament and roof-cap planners skip the
  palazzo, so it can differ from every other building.

## Consequences

A district match now has 45 bodies. The house adds about 1,900 visual
instances and eight shadowed interior lights; frame time needs measuring on
Windows. Other buildings keep their previous look until the model is approved.

## Verification

Domain tests cover every room, both stairs, the facade routes, the windows and
the household. `scripts/test-district-palazzo.py` checks that ornament leaves
windows and routes clear and that furniture stays inside its collision. Native
appearance, lighting and performance are accepted by the owner in Unreal.
