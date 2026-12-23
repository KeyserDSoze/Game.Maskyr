# 0135 Open stairs and local training re-entry

## Context

The stair collision model filled the volume between each tread and the
ground. This blocked routes under open flights and prevented jumping onto or
from them. Leaving a local test also relied on the socket close handshake to
release its exclusive allocation.

## Decision

Represent each flight by an inclined slab with head clearance below it.
Standing bodies still sweep against its sides and underside. The continuous
tread plane permits a jump to land on a flight and resume input-driven stair
walking. A player can jump from a flight. Access checks and world sweeps
remain authoritative.

A native client leaving a local test sends a ticket-scoped cancellation to the
local host. The host stops only that session and ignores late releases for
other allocations. The client resets its observation and input state before
starting again and waits for an outstanding leave request before requesting
another allocation.

## Verification

Run the focused stair and training-directory tests. In Unreal, test walking
under both ends of a flight, jumping onto and off the stairs, and pressing
Escape followed immediately by Local Test several times. Verify the same
behaviour with both a keyboard and controller. The current model uses
standing clearance. A dedicated crouch control and crouch animation remain
future work.
