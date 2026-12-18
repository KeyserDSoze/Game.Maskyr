# ADR 0061 — Terminal observation lifecycle

Advance the authoritative match clock, including existing Manhunt scoring checkpoints, then expire public smoke and decoys at their exact deadlines. If finished, clear personal ability activity, appearance overrides, pending poison and movement/action intents; retain original cooldowns, acknowledgement, scores, winners, pinned loadouts and stable identities. Publish zero speed for every entity; still-live public effects remain frozen in the final observation. Do not move, respawn or execute commands on the final tick. Subsequent Step calls do nothing. No new public fields, reward or settlement change.

This avoids stale personal indicators and unexpired movement at final snapshots; it is not proof of client visual or native transport acceptance. See #73 #16 #63 #38 #30; tests authored first, execution deferred.
