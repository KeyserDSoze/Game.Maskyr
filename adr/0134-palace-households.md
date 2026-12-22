# 0134 Palace households and access

## Context

The two piazza palaces have physical vestibules and central stairs. Their
residents previously followed the same routes as ordinary civilians, and the
private floors had no household access rules.

## Decision

Give each palace a steward and a resident. Stewards walk between the street
and vestibule, with pauses at their posts. Residents move on the upper
landing. Both use physical sweeps and the existing floor navigation. Their
appearance and public network data remain role neutral.

Visitors may enter the vestibule freely. Within sight and speaking distance
of the steward, the visitor can press X to request an invitation. The
server grants 45 seconds of access to that palace's private floors. Link
starts and landings enforce the same rule. A visitor already on a private
floor can move within it and leave after the invitation expires. Respawn
and round changes clear invitations. The hint is sent only to the visitor.

The audience room and the study have distinct wall furnishings. These
decorations preserve the authoritative collision and stair openings.

## Verification

Run the palace source checks and the focused household and traversal tests.
The presentation workflow includes the household tests. Review the steward's
route, invitation prompt, stair traffic, room lighting and wall furnishings
in the native client. Record native compilation and visual acceptance
separately. The v2 study district retains its original access rules.
