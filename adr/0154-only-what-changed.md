# 0154 A player is sent only what changed

## Context

Every player received all 151 bodies in full 30 times a second: 29 KB a frame,
852 KB/s, measured on the piazza (#333). Most bodies stand still from one frame
to the next. The owner chose to send only what changed, and ruled out computing
townsfolk on each computer, since a modified client would then know which bodies
are people.

## Decision

- Training and room servers keep, for each connection, the last frame sent, and
  send the bodies that differ from it as short arrays and only the loose objects
  that changed. The first frame of a connection is whole.
- The difference is taken as a frame leaves. Frames dropped for a slow player
  never enter the chain, so it cannot break.
- A client asks for this in its hello. Without it the frames are as before.
- Every body still stays on the server, and every body is treated alike.

## Consequences

- About 85 KB/s for each player, 10 times less, in the same measure, with
  townsfolk carrying objects about.
- The server parses each frame once more for each player.
- The native client rebuilds a frame from the previous one. Its decoder was
  checked against real frames with stand-ins for the engine types, not yet in
  the engine.
- The practice gateway of the backend still sends whole frames.
- Far bodies are sent as often as near ones. Sending them less often is a
  further step if 70 KB/s is too much.
