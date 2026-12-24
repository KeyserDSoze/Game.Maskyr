# 0145 Townsfolk with a fixed role look their part

## Context

The crowd shared the eight looks a player can choose, so a shopkeeper behind a
counter or a lord on his own floor looked like any target. Only those who walk
the city can be confused with a player; a role that never leaves its post hides
nobody (#288).

## Decision

- Keeper, shopwoman, lord, palace guard and preacher have five appearances of
  their own (indexes 8 to 12). No player or target can have them.
- Shopkeepers and stall keepers, both lords, both palace guards and the preacher
  wear them. Everyone who walks the city, the cook and the maid keep the players'
  looks, shared out evenly as before.
- CPU opponents never go after a role look.
- The role art reuses the outfit parts of player looks with other dyes. A build
  without it lends each role a player look; the server rules do not change.

## Consequences

Nobody has to check whether a shopkeeper is a player. No walking body reveals
anything: players and walkers still draw from the same looks. Server, client and
match worker must be the same revision.
