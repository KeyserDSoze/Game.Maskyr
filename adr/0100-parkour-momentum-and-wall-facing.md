# ADR 0100 — Parkour momentum and wall-facing continuity

Status: source implementation, native review pending (#180, #181, #182).

## Context

The traversal body replaces horizontal velocity with the requested jump
direction at takeoff. It also loses flight velocity on landing. A carried load
limits ground speed but was absent from jump steering. In the native client,
wall-facing rotation was written into the same rotation used by snapshot
interpolation, which could restart the turn each frame.

## Decision

Inherit the run-up when jumping from movement and apply bounded air steering
toward the requested direction. Keep the existing directional impulse for a
standing jump. Apply the load speed scale to launch and steering. Preserve
horizontal flight velocity on a supported landing so the next ground step can
continue or brake naturally.

Use the forward projection of the run-up to initialize the bounded climb speed
ramp. Sideways and opposing motion retain the stationary profile. The path
endpoint and peak speed limit remain unchanged.

Maintain a separate cosmetic wall-facing rotation for each visual body.
Initialize it from the current pose, advance it over elapsed time, and reset it
when the wall is lost or the snapshot snaps. Stairs retain their walking pose.

## Consequences

The authoritative body still sweeps every step and owns the ballistic height,
support and final position. The native rotation cannot change simulation state.
Focused domain tests cover reversal, load limits and landing continuity.
Unreal animation and camera feel require a native review.
