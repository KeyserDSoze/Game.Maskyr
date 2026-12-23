# 0139 Open doorways are walked, and crossings are rare

## Context

Going through the passages and bridges between buildings made the player hop
(#269). Every level doorway was an authored traversal that started by itself,
moved the body from anchor to anchor and then handed control back. Players also
found too many bridges between palaces (#270): each of the eight roof bridges
and four covered passages closed a street, and at four crossings a roof bridge
sat directly above a passage.

## Decision

- A level link with no window, stair or waypoint is a walkway. Its two surfaces
  extend along a two-metre-wide strip between the anchors, so ordinary movement
  crosses it at the player's own pace.
- The body changes surface just past the middle of the strip, only when the same
  link and surface permissions that guarded the traversal allow it. Palace
  invitations are unchanged.
- Walkways never start by themselves and the client offers no traverse key for
  them. Residents may still start the link; while they cross, their public state
  is that of a body walking.
- Window vaults, climbs, drops, hatches and jumps stay authored movements.
- The district keeps one covered passage on the west side and two roof bridges,
  none stacked on another.

## Verification

Every walkway is crossed by a test that requires ordinary movement and no loss of
pace. How it looks in the Unreal client is checked by playing.
