# ADR 0099 — Continuous locomotion and dimensional window planting

Status: source implementation, native review pending (#177, #178, #179).

## Context

Grounded animation changes between idle and walk at a speed threshold. This
can restart the walk cycle and interrupt a planted foot. Camera recovery and
several visual filters also depend on frame duration. Window planting uses
spheres that read as separate blobs at close range.

## Decision

Keep the Renaissance walk phase running through grounded starts and stops.
Blend an independently looping idle pose into the walk and jog by speed.
Preserve the outgoing locomotion blend during transitions to other clips.
Keep authoritative positions and non-locomotion states unchanged.

Use exponential damping for camera recovery, shoulder movement, follow, camera
extension and selected visual motion filters. Return the free-look camera on
focus loss. Mouse orbit remains immediate and movement stays latched during
recovery.

Generate original window plants with curved leaves, stems and petals. Place
them through the existing collision-free facade batches and retain route
clearance checks. Import the generated meshes through the hash-checked
district pipeline.

## Consequences

The shared presentation curves have portable C++ checks. Native animation,
camera feel, rendering and performance still need review in Unreal 5.9.
The generated plant meshes remain local build outputs.
