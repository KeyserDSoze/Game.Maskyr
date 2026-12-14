# Progression — alpha-v1

Status: domain policy, application configuration, PostgreSQL award ledger and authenticated read API implemented; integration verification pending. Trusted match-server submission remains pending.

The server-side policy evaluates cumulative XP and determines level, next threshold and unlocked content. Victory and defeat both reward XP; victory must award more. The initial proposed values (not playtested) are 100 XP for victory and 40 XP for defeat. The internal settlement port is intended only for completed, authorized match results; the trusted match authority is not yet implemented. No client-facing grant endpoint exists.

Configuration: src/backend/Applications/appsettings.json, section Progression. Stable catalog IDs are independent of localization and presentation. Ten cumulative thresholds: 0, 250, 500, 750, 1000, 1250, 1500, 1750, 2000, 2250. Final level is capped; cumulative XP can continue to grow. Unlock values: noble (1), alchemist (3), mercenary (6), phantom (10); disguise (1), smoke (1), decoy (2), morph (3), reveal (4), poison (5), silence (7), blink (9). Names, balance and character art are provisional. All players get a character and two skills at level 1; more content is sidegrades, not stat advantages.

Domain tests cover boundaries, overflow, cross-level rewards, invalid policy and immutable inputs. Configuration integration test checks the actual initial catalog. Per-player atomic settlement uses a PostgreSQL row lock and unique match/player ledger key; repeats return the original receipt, while a different outcome for the same key is rejected. Recorded unlocks survive threshold changes. Whole-match settlement, version pinning at match start, catalog migration, draw, disconnect and anti-farming rules remain open. See ADR 0005. See #6 #21 #22.

## API
`GET /api/players/me/progression` requires a validated bearer token, derives identity from issuer/subject, and returns policyVersion, totalXp, level, currentLevelXp, nextLevelXp, unlockedCharacters and unlockedSkills. Create/recover the profile with POST /api/players/me first; a missing player returns 404. There is deliberately no HTTP award endpoint. The internal persistence port is exercised by integration tests until authoritative match results exist.

## Whole-match ranked foundation
Internal IRankedMatchSettlement now atomically persists exact four-slot ranked results, XP awards and unlocks with match closure. Identical replay returns original receipts; conflict, practice match, incomplete roster, wrong policy or invalid timing are rejected. Tied leaders currently receive zero XP, lower completed scores receive defeat XP (provisional). No ranked allocation or authenticated result endpoint exists; local harness practice cannot award XP. See ADR 0015.

## Persistent loadout
Authenticated GET/PUT `/api/players/me/loadout` stores one active-catalog unlocked character and one or two distinct unlocked skills. Starter default and fallback for retired content are derived from current policy. Player row lock coordinates selection with XP/earned unlocks. No XP is awarded and no other account can be selected. Practice continues to expose all eight skills for balancing; future ranked admission must pin a validated selection. See ADR 0020.

## Recent match history
GET `/api/players/me/matches?limit=20` (1–50) reads the authenticated player's admitted, explicitly closed matches, newest first. Practice completed scores are persisted atomically with closure from authoritative final frame; legacy/aborted matches show unknown score rather than a fabricated zero. Ranked receipts are read-only and use actual stored awards. No other identity/roster data returned. Bilingual Unity profile includes a recent-history panel. No public ranked allocation/result ingress. See ADR 0025.

## Private lifetime statistics
`GET /api/players/me/statistics` groups only the authenticated player's admitted explicitly closed matches by mode and kind (practice/ranked). Completed and aborted counts are separate; scored counts, victory/defeat/draw, total/best score and actual awarded XP derive from persisted rows. Unknown historical scores are not fabricated; bestScore is null until a scored result exists. No public leaderboard, cross-player identity or season claims.

The Unity profile cycles between loadout, recent history and lifetime statistics with EN/IT labels and score/unknown distinction. Native Unity validation pending.

## Competitive seasons (internal foundation)
Trusted provisioning defines immutable non-overlapping UTC season windows. Scoped ranked run issuance pins a season, even if settlement crosses its end. Private GET `/api/players/me/season` returns active season, actual completed scoped ranked results, provisional 3/1/0 standings points, own tied rank and participant count. Optional `?season=stable-key` reads a historical window. This is points standings, not skill rating or a public leaderboard. No default live season, ranked queue or public result ingestion. See ADR 0033.

Local operator example (with the multiplayer stack already running and migrated):

```bash
docker compose -p maskyr-local-multiplayer -f scripts/compose.yaml -f scripts/compose.identity.yaml run --rm --no-deps api --create-season alpha-2027 2027-01-01T00:00:00Z 2027-03-01T00:00:00Z
```

This explicit local Development CLI does not start the API or activate ranked. No HTTP season creation. The profile includes a bilingual current-season panel; no fabricated rank when no recorded result. Native Unity remains unverified.

Competitive client validation checks the season key, bounded window, nonnegative totals, exact outcome sum, provisional points formula and rank/participant consistency before rendering. An active unranked player sees an explicit localized unranked label and the aggregate participant count. No new public endpoints or authority changes.

## Internal ranked allocation
The internal allocator creates a four-player idle roster, exact pinned loadouts and scoped grant atomically. Only the matching grant authorizes issuance and consumption of one-use ranked player tickets. The same grant controls start and terminal settlement. Practice cannot consume ranked tickets. No public queue, native gateway or result submission route is registered; the current client remains practice-only. See ADR 0034.

## Private competitive season archive
Authenticated GET `/api/players/me/seasons?limit=12` returns up to 12 closed seasons where the caller has at least one completed scoped ranked result, newest first. Invalid limits (outside 1–12) return 400; absent history is an empty items array. The same SQL standings projection serves both current/exact lookup and archive; rank is partitioned per season and only the caller's row and aggregate participant count leave the database. Late authoritative settlement may change closed-season standings, which are live projections, not frozen awards. The Unity profile adds a scrollable EN/IT archive page and validates bounded, unique, ordered nonoverlapping closed windows before display. No ranked queue, player directory or new XP mutation.

## Expired scoped ranked runs
Trusted bounded reconciliation aborts allocated scoped ranked matches at the admission deadline if not started, or at match/run lease expiry regardless of admission. It revokes the grant, clears all outstanding tickets and preserves admitted membership for private aborted history, atomically under the same advisory lock as settlement. Completed, practice, legacy unscoped and anomalous rows with any existing ledger/result are excluded. Explicit local Development CLI: `--reconcile-ranked 100`; repeat batches if needed. No automatic production scheduler or HTTP operation. Practice queue returns generic `busy` without ranked match identifiers while a reservation is live; expired unstarted reservations no longer block a new allocation. See ADR 0035.

## Opt-in local ranked worker bridge
A separate Development-only machine API is registered only with `RankedWorker:Enabled=true` and a distinct 64-hex `RankedWorker:Key`. Routes under `/internal/ranked/` allocate, issue ticket, admit, start, settle and abort; every request needs the ranked key in `X-Maskyr-Ranked-Key`, all post-allocation calls need the match-scoped run token, and responses are no-store. Settlement returns only 204 on acknowledgement, with receipts available through existing private history. No practice key, player JWT, public ranked route or production activation. This is a trusted local machine surface, not worker attestation; do not expose it on an external interface. Native socket orchestration and anti-farming are not implemented. See ADR 0036.

## Local ranked room orchestration
The opt-in harness now owns allocation grants, ticket issuance, four admitted restricted slots, start and terminal acknowledgement. Separate operator-only routes and ranked WebSocket path do not activate a public queue. Disconnect before terminal aborts without reward; after terminal, settlement proceeds independently of sockets. Unconfirmed settlement may already be durable; consult the existing private match history rather than attempting an abort. Native Unity ranked client/real-time tests and production safeguards remain pending. See ADR 0037.

## Own exact match receipt and local ranked invitation
Authenticated `GET /api/players/me/matches/{matchId}` returns the same closed admitted own history projection without a recent-page cutoff (404 for absent, other-player, or open match). `hasTotalXpAfter` distinguishes recorded totals from draw/abort/practice nulls. No participant IDs or write authority. A Development-only ranked opt-in POST `/api/players/me/ranked-invitation` checks the caller's exact live unconsumed operator-issued ticket without rotating or consuming it. The socket remains bearer-ticket admission; the preflight prevents accidental account mismatch, not stolen-ticket impersonation. No public ranked queue.

## Provisional ranked allocation exposure guard
All new scoped grants now count allocations in `(now − 1 hour, now]`: at most 12 per player and 4 per unordered opponent pair. Revoked, aborted, expired and completed grants count; practice and legacy unscoped matches do not. Selection and grant issuance run under the same advisory transaction lock. Existing grants, historical receipts, XP, standings and settlement replay are untouched. This is a conservative anti-repeat/rate guard, not collusion detection or player sanction. The local machine candidate allocator accepts 4–16 ordered IDs and selects the earliest feasible four; no public queue or MMR. See ADR 0039.

## Local ranked intent queue
Development ranked opt-in exposes authenticated own GET/POST/DELETE `/api/players/me/ranked-queue`; state and optional own expiry only, no ticket or other player. POST enrolls/renews a 90-second intent preserving priority while live; DELETE removes only the intent. At most 128 live entries; players at the hourly grant cap cannot enroll. Practice queue/lobby and ranked intents are mutually exclusive. Worker-only `/internal/ranked/allocate-queued` claims the earliest feasible roster from the first 16 live entries ordered by join time then UUID, applies exposure/idle checks and atomically removes selected intents on allocation. Manual allocation also clears selected intents. Unselected entries remain, expired entries are pruned. No background scheduler, automatic delivery or production matchmaking. See ADR 0040.

## Ready-gated own ranked ticket delivery
Migration 16 marks queue-originated runs and records worker-confirmed readiness only after the harness retains the socket room. The scoped machine endpoint `POST /internal/ranked/ready` is idempotent while admission is live; only queue-originated runs qualify. Authenticated `POST /api/players/me/ranked-ticket` emits only the caller's own match UUID, one-use bearer ticket and capped expiry. No requested player/match ID is used, no run proof or roster leaves the API. Concurrent claims cannot rotate a live ticket; a lost response must wait for expiry (at most 45 seconds) before retrying. Machine issuance also cannot replace a live ticket on a ready queued run. Manual invitation allocation remains unchanged. Revocation, expiry, start or admission blocks delivery. See ADR 0041.

## Managed XP writer isolation
The legacy per-player persistence port accepts only standalone unmanaged match IDs. It checks managed membership under the same advisory transaction lock before taking the player XP lock; known practice/ranked IDs (including completed matches) cannot use this writer. Managed ranked awards continue through whole-roster settlement and scoped replay. Existing partial XP or ranked result rows block new scoped grants, start, abort and settlement; expiry reconciliation already excludes them. A partial draw with no XP is also anomalous. No historical data is repaired automatically. See ADR 0042.

## Versioned competitive rating
New scoped ranked grants pin `elo-v1`. Each player begins at 1000, and a completed rated match compares the authoritative score against each of the other three players (win 1, equal 0.5, loss 0). Expected score is the standard logistic Elo expectation; average the three differences, multiply by 32, round away from zero and clamp to 100–3000. The score magnitude is not used. All four rating changes and current values are persisted atomically with XP and match completion; replay does not reapply. Draws count for rating even if no XP is awarded. No backfill of earlier grants, legacy matches or practice. First ten rated matches are provisional; thereafter bronze (<800), silver (<1200), gold (<1600), platinum (<2000), diamond. Authenticated own `/api/players/me/rating` and `/api/players/me/matches/{matchId}/rating` return current rating and exact private receipt; no opponent values. See ADR 0043.

## Rating-aware queue claim
Automatic queue allocation uses current `elo-v1` ratings (1000 when unrated) under the shared allocation transaction. The first 16 ordered live intents are searched for the earliest exposure-compatible four-player roster. Maximum rating spread is 150 initially, 300 after every selected player has waited 30 seconds, and 600 after every selected player has waited 60 seconds. Renewal preserves join time; expiration does not. No fallback beyond 600, and no relaxation of player/pair exposure limits. Explicit operator rosters/candidate pools retain their original selection behavior. No public opponent ratings. See ADR 0044.

## Private lifetime rating archive and standing
Authenticated `GET /api/players/me/rating/history?limit=20&beforePlayed=<ordinal>` returns the caller's completed `elo-v1` receipts newest played ordinal first, up to 50. Omit the cursor for the latest page; `hasMore` and nullable `nextBeforePlayed` indicate another page. Keyset paging excludes newly appended receipts from an older page and does not invent gaps. Exact receipt visibility is shared. Each item contains own match UUID, close time, before/after/delta and played ordinal only. `GET /api/players/me/rating/standing` returns current rating, tier, played, personal peak (including initial 1000 and current value), participant count and nullable position. Only players with >=10 rated matches enter standings; rank is 1 + number of eligible players with strictly higher rating. Ties share rank. One SQL snapshot, no public opponent identities or individual rating values. Unity shows position, peak and most recent 20 entries; older pages available through API. See ADR 0045.
