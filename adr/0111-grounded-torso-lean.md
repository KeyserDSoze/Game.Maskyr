# ADR 0111 — Grounded torso lean

## Status

Implemented in source. Native compilation and controller review remain open.

## Decision

Keep skinned bodies upright at the ground plane and distribute the existing
bounded forward and turn lean over the upper spine. Transform the lean into
each bone's reference frame before applying it. Smooth the requested rotation
over time and reset it on a presentation snap. The primitive fallback keeps
its existing whole-body lean.

This preserves the skinned feet's ground reference during turns. It does not
provide contact solving or modify authoritative movement.

## Verification

Source contracts cover the ground-plane transform, spine wiring, damping and
snap reset. Review sharp turns, stops, stairs and transitions to airborne poses
with the native client. Check the imported skeleton's spine axes and visual
foot contact at several frame rates.
