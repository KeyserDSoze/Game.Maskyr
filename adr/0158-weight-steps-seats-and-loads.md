# 0158 Weight, footfalls, seats and loads

## Context

Starts and stops had no weight, a footstep sounded every 80 cm whatever the
feet did, people cross-faded onto and off their seats, and a carried object
floated 70 cm ahead of empty hands (#339, #278).

## Decision

- The body pitches by how far its pace has run ahead of its recent pace: into
  a start, back into a stop, at most eight degrees.
- A footstep is heard as a foot lands in the walk and run clip. A body out of
  view, whose clip is not played, is heard every half stride it covers.
- Sitting down and getting up are two more clips of the pack, `Sitting_Enter`
  and `Sitting_Exit`. Whoever walks off a seat is cut to walking after 0.35 s.
- A carried object is drawn just clear of the chest, with a hand on each side
  of it by inverse kinematics. The rules still keep it 70 cm ahead.
- All of it is read from public state and is the same for everybody.

## Consequences

- The character pack must be imported again (`-RebuildGraphics`).
- A thrown object starts from the rules' position, up to 20 cm from where it
  was drawn.
- Checked by portable tests; not yet seen or heard in the engine.
