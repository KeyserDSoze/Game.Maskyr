# Renaissance district and movement review

## Buildings and square

Every district block has a ground room and first loft. Taller blocks now
have one or two additional walkable storeys. Interior stairs connect the
floors in both directions. Covered passages connect selected first lofts;
roof bridges connect selected roofs. The two small piazza houses retain
their existing layouts. The upper floors do not have direct bridges to
neighbouring upper floors.

The square's arcade uses original stone bases, fluting, capitals and
friezes. New upper interiors use timber stairs and beams, stone cornices
and oak boards with open stairwells. Existing paving, shutters, plaster,
terracotta roofs and the fountain remain part of the presentation.

## Movement assessment

The current implementation is a promising foundation for the continuous
movement seen in Assassin's Creed, with a substantial gap in finish.
The simulation supports assisted wall grabs, run-up momentum, short
authored climbs, jumps, drops and stair routes. The client interpolates
snapshots, turns bodies with bounded acceleration and blends skeletal clips.
Stair routes now preserve ground gait and foot cadence during travel.

The largest remaining gaps are free-form route selection, contact-aware
hand and foot placement, motion warping at varying ledge heights, and
animation transitions across consecutive vaults, mantles and landings.
Traversal still follows authored paths and fixed-duration actions. Camera
and input feel depend on latency and frame rate. This assessment is based
on source review and portable checks. A visual comparison and controller
playtest have not been performed.

## Native review

Rebuild graphics and the native package using the project launcher.
Inspect the piazza at eye level, the arcade silhouettes, stairwell edges,
upper rooms, covered passages and roof bridges. Walk both directions on
each stair, approach doorways obliquely, and chain run-ups, wall grabs,
roof jumps and drops. Check hand contact, foot sliding, clipping, camera
occlusion and frame time at several frame rates. Record the engine version,
GPU, resolution, commit and input latency.

The source checks do not establish native visual quality or movement feel.

## Life in the square

The market now displays grouped fruit on trays and in baskets. A small flock
walks and pecks across clear patches of paving, taking short flights when
visible figures approach. The fountain has a restrained cascade and impact
splashes inside its lower basin.

These effects are local presentation. They preserve the canonical collision
layout and use the same public observations for every figure. The portable
checks cover path bounds, placement and deterministic sampling. Native
inspection is still needed for scale, shading, animation and frame time.

## Interrupted movement transitions

The native presentation now retains the visible pose contributions when a
movement transition is interrupted. Returning loops continue their visible
phase where possible. Each layer advances its own clip and idle clocks.
This targets pops when switching quickly between ground movement, climbing
and airborne poses. Four contributing layers are supported. If the budget
is full, the latest request waits for the current fade to free a slot.

The portable checks cover weight continuity and timing. A controller review
should chain short climbs, reversals and landings while watching the feet,
hands and silhouette. The cost of multiple pose extractions and the final
visual result remain unmeasured in Unreal. Contact-aware placement and
free-form route selection remain open.

## Upper interiors and grounded lean

Upper-storey walls now have timber panels and painted geometric fields.
Ceiling ribs join the existing beams, and lanterns light the rooms from
supported ceiling slabs. The planner preserves stairwell openings and the
authoritative collision layout. The result still needs native inspection
for material balance, light coverage and frame time.
The piazza arcade now has a repeating carved frieze on both sides of each
architrave, with stone lozenges and small central bosses.

Skinned figures keep an upright ground reference. The existing bounded lean
is spread across two spine bones and damped through changes of motion.
The primitive fallback retains whole-body lean. This improves the basis for
turning without adding foot placement or contact solving.

The target is the responsive silhouette and continuity of an
Assassin's Creed-style traversal game with Maskyr's own visual design.
The source still uses authored routes. A controller playtest and native
captures are needed to judge how close the movement feels.

## Grounded foot height and covered galleries

Grounded skinned figures sample nearby static surfaces under each ankle.
A bounded two-bone correction adjusts height while preserving leg lengths
and foot orientation. The correction fades as the foot lifts. Horizontal
foot locking, slope alignment and hand contacts remain open.

Covered street galleries now have stone arches and keystones on both faces,
with plaster spandrels above the openings. The decorative parts preserve
the authoritative passage layout. Native review still needs to check
stair contact, trace cost, gallery seams and frame time.

## Climbing hand contacts and cadence

Wall climbs can now guide the animated hands toward nearby authored
handholds. The correction fades in and out, preserves arm lengths and
leaves distant or unavailable contacts alone. Stairs, doors and jumps
remain outside this correction.

The Renaissance climb cycle follows observed upward travel and retains a
small contribution from horizontal motion during the mantle. Contact
coverage varies by wall. Review alternating hand placement, the final
mantle, seams in the looping clip and performance in the native client.
Finger placement and horizontal foot locking remain open.

## Sole alignment and stair rails

Grounded feet now use the sampled surface normal for a small, smoothed
sole tilt. The correction fades during swing and rejects steep surfaces.
The existing height solver continues to preserve leg lengths. Horizontal
foot locking remains open.

Upper-storey flights now have batched iron rails, midrails and posts on
stone bases. Their placement follows the visible treads and leaves the
walking centre clear. The rails are cosmetic and need native inspection
for scale, clipping and contact at landings.

## Piazza planter carving

Both long faces of each stone planter now carry a recessed-tone panel,
mouldings and three diamond reliefs. These pieces share the architectural
detail batches. Review their contrast from street level and check the
combined scene's frame time in Unreal.

## Grounded stance and ground-floor finishes

The skinned locomotion pose now attempts a bounded horizontal ankle lock
during stable support. It measures the uncorrected pose, fades the correction
during swing and resets after discontinuities. The existing height and slope
corrections remain available when the combined target is unreachable.
Review turns, stairs and network corrections at several frame rates.

Ground-floor rooms now have supported ceiling coffers and painted wall
friezes. The planner leaves transverse beams and lanterns clear and uses the
existing architectural batches. The native scene still needs inspection
for material balance, clipping and frame time.

## Furnishings and everyday life

Ground-floor tables, benches, containers and workshop equipment now have collision matching their main volumes. House furniture also occupies space on upper floors. Tables expose climb and drop links, and neutral baskets can be pushed along clear ground. Residents visit rooms, take stairs and cross covered passages on staggered circuits.

Review table climbs, basket contact and wall stops, doorway congestion, stair landings and passage crossings in the native client. Check the density of residents and whether the procedural furniture still leaves sufficient room to move. The managed build alone cannot verify the visual result.


## Palace entrances and varied street fronts

The two residences facing the piazza have central stone flights, inlaid
floors, painted wall panels and curtained beds. Their entrance screens
require a turn before reaching the stairs. Both sides of the screens are
passable. The entrances have distinct carved portals and the stairs can be
walked in either direction.

Street fronts use several masonry treatments, including rustication,
pilasters, painted panels and terracotta medallions. Tavern, apothecary,
textile and pottery displays have different colours and contents. These
finishes are visual only and preserve the authoritative door and grip
openings.

Run `python3 scripts/test-district-palaces.py` for the portable checks.
The opt-in presentation workflow also checks the exported geometry against
the committed fixture and exercises stair walking on the managed world.
Rebuild graphics with `./scripts/start-maskyr.ps1 -RebuildGraphics` and
inspect the vestibules, railings, materials, lighting and stair traffic in
Unreal. Native visual acceptance and frame time remain to be verified.
See ADR 0133.

## Palace households

The two piazza residences now have a steward who moves between the street
and vestibule and a resident on the noble landing. Visitors can ask the
steward for a temporary invitation with X when the private prompt appears.
The upper rooms and roofs require an invitation to enter. Departures remain
available after expiry. Each invitation applies to one palace.

The audience hall has framed ancestral portraits. The study has shelves of
books. Inspect their scale, material balance and lighting in Unreal, along
with the steward's route and the invitation prompt in both languages.
See ADR 0134. Native visual acceptance remains pending.

## Open flights and repeatable local tests

Stair collision follows the inclined flight and leaves headroom beneath it.
A jump can land partway along the flight or leave it before the top. Ordinary
movement still follows the tread path and respects palace access rules.

Escape releases the local training allocation. Starting a new test resets the
client's input and observation state. The local host requires the session
ticket to release an allocation.

Run the focused traversal checkpoint and rebuild the native client before
checking the scene in Unreal. Standing clearance is supported. A dedicated
crouch control and animation remain to be implemented. See ADR 0135.

## Interior and lighting revision 8

The dressing pass places large framed paintings and textiles on supported
interior wall faces, including shops, lofts, upper storeys and both palaces.
Stair finishes alternate between timber and stone, with runners on selected
flights. Selected stairs have side walls and a soffit. The shared traversal
simulation also checks the enclosure volumes for district v3.

Local lanterns use amber point lights with temperature mode disabled and
a separately authored amber emissive material. Indoor grading reduces blue
fill. These changes require regenerating graphics and rebuilding the native
package. Visual review in Unreal remains necessary.
