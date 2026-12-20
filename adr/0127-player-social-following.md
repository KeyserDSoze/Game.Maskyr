# 0127 Player social following

## Context

Joining a group previously changed membership and facing for a player while
only residents followed the group's physical route. This left joined players
standing still as the group departed.

## Decision

After an explicit join, use the same authoritative slot tracking, local
avoidance, speed profile and swept movement for players and residents. Fresh
manual movement takes precedence and following resumes on release while the
player remains a member. The social interaction leaves the group. Other
deliberate actions disengage before their normal processing. Residents may join
an existing group but cannot enroll an unjoined player.

## Consequences

No protocol changes or public role flags are needed. Following respects support
and collision checks and can stop at an obstruction. The existing separation
timeout releases members who drift away. Native play review is required to
evaluate camera feel, gestures and shop visits.
