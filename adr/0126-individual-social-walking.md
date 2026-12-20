# 0126 Individual social walking and conversation

## Context

Groups followed nearly identical slots and advanced only when every member
was within a fixed tolerance. Conversation facing rotated in fixed intervals.
Ambient group formation shared one infrequent global attempt.

## Decision

Use stable irregular conversation positions and small, continuous per-person
walking offsets. Adapt PySocialForce's MIT-licensed softened group coherence
calculation as a bounded velocity correction before avoidance. Pace the route
using the second-largest lag in groups of at least three, and retain the
existing separation timeout. Vary speaking turns and brief glances. Give
civilian initiatives individual cooldowns and a bounded local attempt budget.

## Consequences

Physical sweeps and player control remain authoritative. The source notice
is retained. Tests cover bounded offsets, coherence, pacing and conversation
timing. Native play review remains necessary to judge the result.
