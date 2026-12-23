# 0138 Leaving, entering again and restarting a local test

## Context

Players could not enter the local test again after leaving it, after a dropped
connection or at the end of a match: the Home menu showed "Connection or
protocol failed" and ignored every key (#257). Earlier changes (ADR 0135)
addressed the allocation on the local host. The cause was in the client: the
match bodies stayed in the stage, and the Home preview reused the body id of
one of them with another look. The stage refuses that, so the menu failed on
every frame before reading input.

## Decision

- One `ResetMatchState` clears everything a test leaves behind, including its
  bodies. Returning to the Home menu, returning to the game menu and starting
  an allocation all use it.
- The Home preview asks for a fresh body whenever its look changes. A preview
  that cannot be drawn is dropped; it never fails the client or blocks input.
- Escape in the Home menu belongs to that menu, so it can leave a lobby or a
  queue.
- Backspace restarts a local test from scratch during the match, on the final
  card and on the error screen. It is not offered in multiplayer matches.
- The local host keeps the socket of a finished match until the client answers
  the close, for at most two seconds, so queued input cannot reset the
  connection before the result is read.
- A finished match never blocks the next allocation; its result stays readable.

## Verification

`TrainingReentryTests` covers the two host rules.
`scripts/test-native-session-flow-contract.py` checks the client wiring only.
Leaving, entering again and restarting still need a play test in Unreal.
