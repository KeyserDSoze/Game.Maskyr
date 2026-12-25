# 0156 Frames are shown at the pace of their ticks

## Context

The server steps the match 30 times a second and sends one frame a step, but
frames do not arrive evenly: its timer alone delivers them 31 and 47 ms apart on
Windows, and a network adds its own jitter. The client showed each as it
arrived, so everything moving sped up and slowed down (#337, #278).

## Decision

- The client still decodes each frame on arrival, because a changed frame is
  read against the one before it, and shows it at its turn.
- A turn is the frame's tick on the client's clock, taken from the quickest
  recent arrivals, plus as much margin as frames have lately been late. The
  margin eases off over several seconds and never exceeds 100 ms.
- A frame far behind that clock, a stall or a new match starts the clock again.
  A closed connection shows what is waiting at once, so the end of a match is
  not lost.
- No new wire fields.

## Consequences

- In simulation, a 5 m/s runner drawn under the Windows timer goes from
  4.6-5.4 to 4.95-5.2 m/s, and under 30 ms of jitter from 4.1-6.1 to 4.8-5.4.
- The price is about 13 ms of added delay on a local server and about 30 ms on a
  jittery one.
- Not yet measured in the engine.
