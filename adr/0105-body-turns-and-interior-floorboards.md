# ADR 0105 — Body turns and interior floorboards

Status: source implementation, native review pending (#199, #200).

## Decision

Visible bodies retain a yaw and angular velocity between render frames. A
bounded acceleration and a speed-dependent turn limit guide the shortest
turn toward public travel direction or facing. Small integration steps
provide consistent braking across frame rates. Snapshot snaps reset the
turn state. Wall-facing presentation remains independent. Authoritative
positions and collision remain unchanged.

Add staggered oak boards to the room and loft floor surfaces. The planner
clips boards around the same stair well used by the existing loft dressing.
Boards sit below room rugs and share three collision-free timber batches.
The dressing report records the planner hash and instance and batch counts.

## Verification

Run the portable C++ presentation checks, the focused parkour contract
and the floorboard geometry checks. The Unreal editor and native build
are required to verify timber appearance, culling, frame time and turn
feel. Check sharp reversals, stops, wall approaches and stairs at 30, 60
and 120 FPS. Check floors and rugs at grazing angles for seams and
flicker. The managed compilation checkpoint does not run native tests.
