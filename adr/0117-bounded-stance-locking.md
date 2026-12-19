# ADR 0117 — Bounded stance locking

## Status

Implemented in source. Native compilation and visual acceptance remain open.

## Decision

Measure the uncorrected animated ankle in world space before applying
ground corrections. Acquire a horizontal anchor after a short period of
low speed and nearby support. Release it when the foot lifts, moves quickly,
drifts too far or exceeds the maximum stance time. Require renewed swing
evidence before acquiring another anchor.

Fade the correction at the edge of the contact window and cap horizontal
displacement at six centimetres. The existing two-bone solver checks reach.
If the combined target is unreachable, retain the previous height correction.
Reuse the existing surface samples without adding traces. Reset on unsupported
poses, invalid frame intervals, teleports and skipped animation updates.

This is a cosmetic correction. Authoritative position and collision remain
unchanged.

## Verification

Portable tests cover acquisition, release, rearming, swing, invalid inputs,
teleports, correction bounds and several frame rates. Source contracts cover
the native pose wiring. Review walking, running, sharp turns, stairs and
network corrections in Unreal before acceptance.
