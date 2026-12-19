# ADR 0113 — Authored climb hand contacts

## Status

Implemented in source. Native compilation and visual acceptance remain open.

## Decision

Use the district's authored handholds for cosmetic hand targets during
wall climbs. Match the wall normal and nearby position, and weight nearby
holds by lateral distance, height and distance from the wall. Hands
acquire and release their targets through a damped weight. Stairs, doors,
jumps and descending bodies do not acquire contacts.

The animation proxy applies a small, bounded two-bone correction to each
arm. It preserves the animated hand orientation and elbow bend plane.
Unreachable chains, missing bones and distant targets retain the source pose.
The shared two-bone solver never stretches the chain. Targets are expressed
in component space before reaching the animation proxy.

Drive the Renaissance climb cycle from observed upward speed, with a smaller
horizontal contribution during the final mantle. A stopped body stops the
cycle. The server still owns traversal, collision and position.

## Limitations

The district does not provide a handhold for every point on every wall.
Nearby holds are blended, so contacts remain approximate. The source clip
and skeleton must have a direct upper-arm, forearm and hand chain. Full
finger placement, horizontal foot locking and dedicated mantle animation
remain open. Native capture and controller review are required.

## Verification

Portable C++ tests cover selection, invalid inputs, correction bounds and
arm lengths. A layout test samples the authored district and reports contact
coverage. Presentation math tests cover climb rates and source contracts
cover the native wiring. The native build and visual review remain separate
release gates.
