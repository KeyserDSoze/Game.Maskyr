# ADR 0112 — Grounded foot height correction

## Status

Implemented in source. Native compilation and visual acceptance remain open.

## Decision

For the Renaissance skinned locomotion pack, sample static surfaces below
the animated ankles on the game thread. Cache samples for 80 ms while moving
and 250 ms at rest. Discard samples after visibility changes or when the
figure leaves grounded locomotion. A large position change forces a new sample.

The animation proxy smooths valid ground heights and applies a bounded
two-bone correction to each supported leg. The solver preserves bone lengths
and the animated bend plane, retains the foot orientation, and rejects
unreachable or nearly straight chains. Correction fades as a foot lifts.
The correction is cosmetic and never changes authoritative movement.

This adjusts height only. Horizontal foot locking, sloped sole alignment and
hand contacts remain open. Trace and pose evaluation costs need native
measurement with the full visible roster.

## Verification

Portable C++ tests cover reachability, bone lengths, invalid inputs and
correction bounds. Source contracts cover game-thread sampling and proxy
wiring. Unreal automation covers the shared solver. Review stairs, abrupt
turns, landings and missing surfaces in a native controller playtest.
