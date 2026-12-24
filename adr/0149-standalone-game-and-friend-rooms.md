# 0149 The game on its own, five modes and rooms with friends

## Context

The playtest asked why the game needed a companion app: it should sign in, let
the player try the modes and play them by itself, also online with friends
(#307). Until now the packaged game signed in through a Python companion
(ADR 0148), offered two of the five modes against the computer, and had no way
to invite anyone.

## Decision

- The game talks to the API itself: create account, sign in, read its home
  (`GET /api/game/home`, one answer with profile, training grant, statistics and
  history) and sign out. The session token stays in the game's memory, is never
  logged and is revoked on sign-out and when the game closes. The companion
  remains only for the editor's development menu (#308). This replaces the
  companion's custody of the token in ADR 0148.
- The start screen asks for the server address, `127.0.0.1` by default. Only an
  IPv4 address written in full is accepted.
- Deathmatch, Contract, Wanted, Assassinate and Manhunt can all be played
  against the computer; Manhunt is won by a pair (#309).
- A host creates a room and shares its six-character code; up to three friends
  join it. Rooms live in the game server and reuse its solo simulation with more
  people: they take the first seats and the computer plays the others, or takes
  over from someone who leaves. The host chooses mode, difficulty and looks and
  starts; after a match the room stays open (#310).
- Each player only receives the frames of their own seat, so no client can tell
  people from the computer. Nothing moves until everyone has connected; after
  ten seconds the computer takes the empty seats.
- A silent member is removed after 30 seconds. Wrong codes are limited per
  minute and a server holds at most eight rooms.
- Matches with friends count for statistics and history, not for XP, like
  matches against the computer. Each signed-in player keeps their own result of
  the shared match; guests can play too.
- Only this PC can reach the server unless the host opts in with
  `start-maskyr.ps1 -Lan`: ports 8080 and 8099 are then published on the
  network, and the game server accepts requests addressed to a private IPv4
  address (including 100.64/10, used by mesh VPNs). `setup-maskyr-firewall.ps1
  -Lan` allows the local subnet of private networks only. The database stays on
  loopback (#311).

## Consequences

- A friend needs only the packaged game, not Docker or Python.
- On a shared network the traffic is plain HTTP and anyone there can create an
  account or use `user1` / `user1`. This is for a home network between friends:
  not for public Wi-Fi and never exposed to the internet. Public hosting needs
  TLS, real identity and limits per address first.
- Rooms are kept in memory: restarting the server closes them.
- Ranked play, lobbies and the queue (the multiplayer development flow) are not
  part of the packaged home.
- Game, training server and API must be the same revision.
