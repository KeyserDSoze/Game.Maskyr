# Native client presentation — Hollow District

## Current art target
Original late-Renaissance Italian district, warm stone, timber, ironwork, ochre and sage accents. A more readable third-person view and restrained HUD; visual cues must not classify humans, AI participants or civilian doubles. This is a new presentation increment over the canonical 33-box district, not a finished production map or an approved screenshot.

## Reproduce the local scene
Use Windows with UE 5.9, the configured C++ toolchain, .NET 10, Python and Blender:
```powershell
.\scripts\unreal-dev.ps1 generate-materials
.\scripts\unreal-dev.ps1 generate-vertical
.\scripts\unreal-dev.ps1 dress-vertical
.\scripts\unreal-dev.ps1 import-character-pack -SocialCatalog
.\scripts\unreal-dev.ps1 generate-audio
.\scripts\start-maskyr.ps1 -BuildPackage -Version 0.1.0-alpha.2
```
Skip generation steps that already have matching evidence; existing canonical map is never overwritten by generate-vertical. The package script also runs the dressing pass and preserves existing imported character assets. Only the generated Maskyr_Dress_* overlay is replaceable; other authored actors are untouched. The dressing report hashes the canonical layout and generator, checks 33 original collision boxes and a bounded non-colliding surface overlay. Geometry remains exactly the managed reference district. This visual overlay is not a new city layout or NavMesh.

## Client changes
- Native menu with live selected-character preview and original 8-look catalogue; no server call for preview.
- The vertical third-person camera starts at 620 cm, pitch 22 degrees and FOV 75. Mouse orbit and pitch, wheel zoom, keyboard arrows and Z/X remain available. Middle mouse switches shoulders. Vertical follow softens small steps, and the collision sweep includes camera shake. No gameplay physics changes.
- Native HUD uses viewport-scaled score, time and target-look panels, contextual hint priority, own score delta pulses and locally visible manual lock marker. No hidden target identity or public bot labels. TAB neutralizes movement while the match continues; ESC returns to native menu.
- Walking/running/talk-walk transitions preserve normalized skeletal animation phase. Individual idle/loop offsets come from public entity ID. No true cross-fade, IK, mocap or measured foot-sliding acceptance yet.
- Vertical footsteps use observed grounded locomotion and the existing shared bounded voice pool. Existing conversation sound remains optional and shared.
- Warm lighting, mild atmospheric fog and restrained color grade, no native motion blur. Rendering has not yet been profiled or approved.

## Visual acceptance checklist
Use the actual packaged native client and Docker service. F9 requests a screenshot in Unreal's Saved/Screenshots folder. Capture the menu with all 8 appearances, open street/door/roof at day lighting, dense crowd at normal distance, close character view, pair/quartet Walk & Talk, incoming parry and selected target, respawn, and terminal score. Compare 1280x720 and 1920x1080 HUD readability, mouse movement, close-wall camera, 2 consecutive training sessions. Record hardware, driver, native build SHA and resolution; capture frame time (stat unit / stat gpu) and inspect visual clipping, silhouettes, foot contact, collision/sight parity and audio. No performance target or visual approval claim without this evidence.

The opt-in test-presentation checkpoint verifies real C# layout export, pure decoration geometry, source model rig and audio, and script syntax on Linux. Native C++ tests remain part of Maskyr.Native on the configured Windows runner. Actual editor import, screenshots, native build and packaging are separate gates. #132 #126 #130.

## Native art revision 2 (#133)
The current expanded asset root is GeneratedSocialV2 (previous GeneratedSocial preserved), with eight refined original meshes, 21 shared joints, 13 clips, 31 rotation samples per track, source-hash provenance and separate textile materials. Generate materials before import. Native menu graphics options, mesh-derived target portraits, private parry/audio feedback and bounded sprint dust are implemented in source. See docs/native-art-revision-2.md for packaging, options and actual native capture gate. No native render or performance acceptance implied.

## District facade and daylight revision

The v3 district uses material-batched procedural facades with preserved entrances and bridge passages. Lighting and exposure were retuned for outdoor and covered spaces. See [District facades and lighting](district-facades-and-lighting.md) for the pending native capture and performance checks.

## Parkour continuity review

Jump takeoff inherits the ground velocity when already moving. Direction
changes in flight are bounded and the carried-load scale applies in the air.
A supported landing retains horizontal velocity for the next ground step.

Climb entry uses forward run-up speed in the bounded path profile. Sideways
and opposing movement do not accelerate the climb.

Climbing uses a separate visual wall-facing rotation across frames and
snapshots. It resets after losing the wall or snapping the visual body.
Stairs continue to use grounded animation.

For native review, compare standing and running jumps, reversals in flight,
landings while holding or releasing movement, and climbs approached from
both sides. Check wall alignment at the first grip and during the mantle.
Repeat at 30, 60 and 120 FPS and with a carried load. Record any clipping,
sliding or abrupt camera corrections with the build SHA.

Focused tests live in `VerticalTraversalTests`, `MaskyrSkeletalPoseTests` and
`scripts/test-parkour-continuity-contract.py`. Native visual acceptance
remains pending until the Unreal client is available.

## Wall approach and cadence review

Assisted wall grabs use the authored wall normal to reject lateral and outward
input even at the entry anchor. Explicit stationary grabs remain available.

Vertical locomotion cadence uses horizontal displacement between authoritative
snapshots rather than per-render-frame displacement. It holds through short
interpolation gaps and fades when updates stop. Stationary samples and snaps
reset the speed immediately. Positions remain bounded by the existing snapshot
interpolation.

Review approaches from both sides of a facade, stop/start movement and delayed
updates in the native client. Check the gait and sprint field of view at 30,
60 and 120 FPS. See ADR 0101 and issues #183 and #184.

## Perimeter, interiors and traversal review

The district's existing collision walls now receive stone piers, arched blind
panels, cornices and coping. Distant buildings extend the view beyond the
playable boundary. Interior trim follows the room and loft walls and leaves
passages open. All new dressing is collision-free.

Plaza troughs use original leaf and flower meshes. Flush grates mark the
square edges. The fountain's replacement sculpture hides its underlying
collision column from rendering.

Space sends jump intent for the server to resolve. Door crossings use grounded
gait and authored rooftop jumps use an airborne pose when their public
positions match the layout. Route matching is cosmetic and may be ambiguous
where paths overlap.

For native review, walk through doors in both directions, run toward and
past a wall, jump between roofs, release a grip and land while moving. Check
hand and foot contact at 30, 60 and 120 FPS. Inspect the plaza and interiors
at eye level, then approach each boundary and view it from a roof. Record
frame time, clipping, camera obstruction and any visible gaps with the build
SHA. See ADR 0102.

## Wall sliding and cut-stone paving

Grounded diagonal movement can slide along an axis-aligned wall after a
blocked sweep. Each candidate still needs support and collision clearance.
The plaza has staggered cut stones around the radial fountain inlays.

Door and rooftop jump pose matching also checks the direction of public
movement. Matches reset after a snapshot snap. Review close routes and
stationary samples in the native client. Check the paving at eye level and
from a roof for seams and excessive color variation. See ADR 0103.

## Manual orbit and landing input

Horizontal mouse input interrupts a released free-look return immediately.
While the free-look key is held, movement remains latched. Target-lock yaw
assistance waits for 0.65 seconds of mouse inactivity before resuming.
The authoritative arena also accepts a short jump buffer during flight.
A buffered press is consumed once after landing, subject to the normal grab
and jump checks. Verify rapid consecutive jumps and target-lock camera
response in the native client.

## Persistent body turns

The vertical client retains body yaw and angular velocity between render
frames. The turn is bounded by speed and acceleration and resets on
snapshot snaps. Public travel direction drives moving bodies, while
stationary bodies follow public facing. Wall-facing remains separate.

Review sharp reversals, stops and wall approaches at 30, 60 and 120 FPS.
The portable C++ checks cover wraparound, braking and frame rates. See
ADR 0105 for native review requirements.

## Camera shoulder recovery

When the preferred shoulder is persistently obstructed, the camera probes
the opposite side and eases toward it if clearance improves. It restores
the selected side after sustained clearance. Manual switching resets the
automatic adjustment. The final blended position is collision-swept.

Review narrow alleys and corners with both shoulder preferences. Check
that the view remains clear during transitions and that the camera does
not oscillate near doorways. See ADR 0106.

## Inhabited storeys and stair cadence

The district includes additional playable floors in taller blocks. Stair
motion follows the authored public path and retains the ground gait on
ascending and descending flights. See the [district review](renaissance-district-review.md)
for the remaining movement and visual checks.

