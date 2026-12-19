# ADR 0109 — Interrupted traversal pose blends

## Status

Implemented in source. Native compilation and visual acceptance remain open.

## Decision

Keep the visible contributions when a new animation interrupts a fade.
Each contributing layer retains its own clip and locomotion clocks. A new
fade starts from the current weights and uses a smoothstep envelope. A
returning loop resumes its visible clock when the same sequence is still
present. One-shot clips retain their requested start time.

The presentation mixer has four slots. When all slots contribute, it keeps
the current fade running and retries the latest request on the next update
after space becomes available. A zero-duration request snaps immediately.
The bounded budget limits pose extraction during rapid changes. The cost
of simultaneous layers still needs measurement in Unreal.

## Verification

Portable C++ tests cover interruptions, capacity, invalid time steps,
weight conservation and frame-rate consistency. Source contracts check
the native integration, and an Unreal automation test covers the shared
envelope. The presentation checkpoint runs the portable checks on request.
Native compilation and controller playtests remain necessary to assess
contacts, clipping, transition quality and frame time.
