# 0123 Stable climbing hand contacts

## Context

A weighted average of nearby holds can place a wrist between physical grips.
Changing the selected target while its previous weight is still active can
also make a hand jump between holds.

## Decision

Select one authored hold for each hand. Prefer the current hold when nearby
candidates are similar, then fade out before switching targets. Smooth the
contact weight in the client and pass it directly to the animation proxy.
The existing bounded two-bone solver remains responsible for reach.

## Consequences

The cosmetic contact cannot move the authoritative body. Portable tests cover
hold selection, release, invalid time and frame-rate consistency. Native
compilation and climbing review in Unreal remain required.
