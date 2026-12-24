# 0148 Local accounts, start screen and home

## Context

The playtest asked for a better start of the game: sign in, create an account
without email verification, a `user1` / `user1` test player in the test
database, and a home with statistics (#301). Browser sign-in (ADR 0079) needed
Keycloak and left the game for a browser window.

## Decision

- The game asks for a user name and password in its own form. These are
  Maskyr's own accounts. They exist only where `Accounts:Local` is set, and the
  API refuses to start with it outside Development (#302). The API still accepts
  OIDC access tokens.
- Passwords are 8 to 64 characters, stored as PBKDF2-SHA256 with a random salt.
  Five wrong passwords lock the account for a minute. Sessions are opaque random
  tokens, stored only as a hash, valid 12 hours and revoked at sign-out. A
  one-shot Compose service seeds `user1` / `user1`, which deliberately bypasses
  the length rule. There is no email and no password recovery.
- The menu companion holds the session token. Neither the game nor the training
  server receives it. Closing the game signs out.
- Matches against the computer count for statistics and history, not for XP
  (#303). The companion asks the API for a training grant, which the game sends
  with the session request. Only the training server reports a finished match,
  with a key created at every start and shared with the API, over a network only
  those two join. A grant only says whose statistics the match belongs to.
- Signed out, the game opens a start screen: sign in, create account, local test
  without an account, language and quit (#304).
- The home has Play, Profile, Statistics, History, Settings and Account. A guest
  has Play, Settings and Account. Escape never quits from the home (#305).
- Every character stays playable; the home only shows the level that unlocks
  each one.
- The language chosen in the game wins over the system language and is saved.

## Consequences

- The game stack no longer starts Keycloak. The identity stack stays for the
  multiplayer development flow and also enables local accounts, without
  `user1`.
- Game, companion, training server and API must be the same revision.
- These accounts are not fit for a public service: no email, no recovery, no
  limit per address and no TLS. Lobby, queue and ranked play are not part of the
  new home.
