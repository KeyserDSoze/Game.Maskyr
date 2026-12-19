# ADR 0104 — Manual orbit, landing buffer and shopfronts

Status: source implementation, native review pending (#195, #196, #197, #198).

## Decision

A horizontal mouse input interrupts a released free-look return. Held free
look continues to latch movement. Target-lock yaw assistance yields while
free look is active and for 0.65 seconds after the last mouse input. The
presentation policy is shared with the portable C++ checks.

The authoritative practice arena retains a jump press made during flight
for up to four simulation ticks, including the first grounded tick after
landing. It consumes the press once, expires it naturally, and clears it
on detach, reset or another action. The existing grab selection and
collision rules still apply.

Street-facing room entrances receive timber pilasters, a fascia, corbels,
a cornice and a stone medallion. Reserve their area before placing windows
and break grip courses around the surrounds. Existing grip anchors and
openings remain authoritative.

Local point lights use explicit lumens and inverse-square falloff, with
bounded radii and the existing shadow policy. The initial values are
800 lumens for lofts, 1,400 for rooms and 2,200 for street lanterns.
These values require native exposure and performance review.

## Verification

Run the focused facade, lighting and art contract Python checks and the
portable C++ presentation math executable. Arena and Unreal automation
tests cover the landing buffer and camera integration respectively.
The managed compilation checkpoint does not execute the .NET tests.
Native compilation, scene regeneration and visual review require Unreal.
