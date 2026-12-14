# ADR 0060 — Contract-scoped stealth effects

Track the actual assigned target on each authoritative participant. When it changes after a logical clock advance or a resolved strike, cancel only active Reveal and pending outgoing Poison, retaining their original cooldowns. No automatic transfer to a new target. Other abilities, public smoke/decoy lifetimes, scores and role-neutral candidate geometry are unchanged. Assassinate and Manhunt have no assigned target; Manhunt still uses its existing personal-effect round reset. Expired decoys pass through ordinary hiding/mark cleanup, avoiding stale marks on reused entity IDs. No public owner or contract fields.

Source regressions precede implementation; full/native execution deferred. See #72 #20 #18 #63 #30.
