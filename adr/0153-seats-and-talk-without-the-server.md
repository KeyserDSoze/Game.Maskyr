# 0153 Seats and beds, and talk the server knows nothing about

## Context

The owner asked for a quarter that lives (#325): people sitting and chatting
whom a player can join, without spending the server or the network on them
(#328).

## Decision

- Seats are spots of the public layout (`VerticalActivity.Sit`), in front of the
  settle, bench or throne and facing out. Taking one is the existing `interact`
  command; the server only places the body there and keeps the place taken.
  The frame has no new field.
- A client reads "sitting" from a body set exactly on a seat looking out, and
  draws it with the hips back on the furniture. Players and townsfolk are read
  by the same rule.
- Conversations are made by each client from the seat and the match tick
  (`MaskyrTalk.h`), so everybody hears the same words and nothing is sent.
  A question or remark of the player, and its answer, exist only on the
  player's screen.

- A bed is one more resting spot (`VerticalActivity.Sleep`), taken the same
  way. The layout also says where its sleeper lies and which way the head goes;
  the client draws the body there, on the first frame of getting up from the
  floor. The body stays beside the bed for the server, so it can be struck there
  as anybody can.
- Townsfolk on their rounds use seats and beds for a while too. If those resting
  never rose, whoever got up would be a player.

- A company in the street is heard the same way: each client finds those in
  company from their public poses and names the talk after one of them.

## Consequences

- Talk can never affect score or identify anyone, and costs no bandwidth.
- Other players see you sitting, not what you asked.
- Voices are optional files (`audio/voices/<language>/chat_<subject>_<n>.wav`);
  without them the lines are subtitles.
- The two sitting animations need a graphics rebuild, and the native client is
  not compiled or seen in the engine yet.
