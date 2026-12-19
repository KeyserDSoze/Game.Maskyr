# ADR 0102 — District boundaries and traversal presentation

Status: source implementation, native review pending (#185–#191).

## Context

The district has four authoritative collision walls. Their visible faces read
as abrupt flat slabs where streets meet the perimeter. The sculpted fountain
also exposed a canonical collision column. Door and rooftop jump links share
the general traversing state with wall climbs, and the native Space handler
could bypass directional grab intent.

## Decision

Dress the existing walls with stone piers, sealed arched panels, cornices and
coping. Add collision-free buildings and tiled roofs beyond the playable
boundary. Stop wall decoration where it meets a building. Finish interior
wall junctions with skirting, rails and crown trim, cutting around passage
openings. Keep all canonical collision and support unchanged.

Use original leaf and flower meshes in the plaza troughs and add shallow
drainage grates. Hide the fountain's replaced collision meshes from rendering
while keeping them active in the simulation.

Send Space as jump intent so the server decides whether to grab or jump.
Keep explicit traversal on R. For presentation, match public positions to
authored doorway segments and rooftop jump paths. Doorways use grounded gait
and rooftop jumps use the airborne pose. These matches are cosmetic and can
be ambiguous where routes overlap.

## Movement review

The current system has bounded acceleration, air steering, wall approach
checks and authored climb paths. The client blends gait, takeoff and landing
poses. It remains substantially less flexible than the reference games.
Climbing depends on authored links. There is no full-body hand and foot IK,
continuous ledge discovery or motion matching. The server simulates at 30 Hz
and the client interpolates snapshots. Actual input latency, clipping, grip
contact and foot sliding require native capture and play testing.

## Consequences

The extra scenery is visual only. It must not be used as evidence of support
or a traversable surface. The editor records the boundary source hash and
part count. The opt-in presentation checks cover the planner and wiring.
Native compilation, lighting, performance and camera feel remain pending
until the configured Unreal toolchain can run.
