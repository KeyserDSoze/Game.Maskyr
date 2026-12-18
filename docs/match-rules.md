# Match rules and abilities — initial offline slice

Portable C# rules live under Unity Runtime/Rules and are compiled from the same source by .NET 10 Domains.Tests. No Unity APIs in that directory. The dedicated server will own one session and ability runtime per match; no client or public endpoint can grant points. This slice is not a playable online match.

Deathmatch alpha: seeded initial ring over sorted roster IDs (one target and one hunter initially); after a valid elimination the attacker advances through the ring skipping self. Target uniqueness is only guaranteed initially. Valid target +100, blended +150, wrong rival -50 (no elimination), civilian -100. Invalid geometry, unknown/dead actors, self strikes and finished matches are rejected. Resolved attempts have 1s cooldown; a target respawns logically after 3s. Clock is injected as monotonic elapsed milliseconds; match length configurable (proposed 480s in final playtest). All tied leaders returned explicitly; draw/XP settlement not wired. Offline spatial strike adapter, target-color hint, simple bot rivals and physical respawn now implemented in source (see deathmatch-practice.md); no portraits or online authority yet. A rules registry accepts alternate scoring/timing policies; targeting/lifecycle strategies beyond this ring are future work.

Abilities: validated loadouts against known/unlocked IDs and slot count; per-actor/skill cooldown and active windows, eligibility hook, no reset by re-equipping. Prototype starter definitions: disguise 5s active/15s cooldown and smoke 3s active/10s cooldown. Q and F exercise only local timed state and HUD, not physical effects. The other six catalog skills are not implemented. Future effect handlers must implement spatial queries, appearance changes, visibility, interruption and server validation; progression API must supply actual unlocks instead of the offline starter fixture. No claims of final balance.

See #4 #5 #17 #18 #19 #20 #30.

## Online practice modes
Deathmatch retains existing seeded ring; Wanted rotates contracts on 30s simulation boundaries (one hunter per participant); Assassinate removes the target hint and permits any rival hit while retaining civilian penalties. All eight practice effects are supported, including explicit private Reveal; no XP. Mode-isolated queues pin allocation. Manhunt needs distinct team and winner contracts. See ADR 0023/0024. Earlier offline section describes initial state, not current online implementation.

## Manhunt
Two fixed teams of two, 240-second rounds, roles swap halfway. Hunters score existing hit/penalty values; runners receive +50 each 15 seconds alive and cannot strike or cast poison. Team totals determine victory and both winners receive win; tied totals mean all draw. Private HUD shows team, role and round clock; no public team IDs. See ADR 0028. Provisional tuning, native Unity and full match review pending.

### Decoy locomotion preview
Decoy keeps the existing six-second lifetime, twenty-second cooldown, legal placement and civilian-hit semantics. While visible it follows ordinary seeded crowd navigation and world collision rather than remaining a stationary figure. This changes movement only; ability eligibility, score, XP and public schema are unchanged. Balance/native review pending (#56).

### Morph target privacy
Morph now copies the current appearance of the nearest other visible body within 3m and clear line, independent of hidden role, including players and decoys. Distance and public entity ID determine selection; no body means no cooldown. Duration, cooldown, loadout eligibility and scoring remain unchanged. This supersedes civilian-only eligibility, which could reveal hidden classification through activation. Applies to both practice and ranked preview; balance/native validation pending (#61).

### Personal skill lifecycle
Death immediately clears the victim's personal disguise/morph, reveal, silence and outgoing pending poison, and removes all marks on the hidden body. Manhunt role swap clears all personal effects and pending poison. Ability cancellation closes only the active window, preserving the original cooldown/ready time; death or role swap cannot refresh an ability. Already placed ownerless smoke and independent decoys retain their existing lifetimes. No change to public effect ownership, scoring, loadouts or wire schema. This intentionally changes transient effect behavior in practice and ranked preview; balance remains provisional (#63).

### Same-tick action arbitration
The online simulation rotates first action priority over the server-ordered roster, offset by match seed. Each slot starts once per roster-sized tick cycle. Resolve smoke and Silence first, then other ability intents, due poison, then strike intents; each phase uses the same rotation and rechecks eligibility. An actor eliminated earlier in resolution cannot strike afterward. This reduces fixed-slot action precedence but does not make collisions or latency fair: movement still uses the existing world update order, and simultaneous hits are serialized rather than traded. No client priority, score-value or wire change. Shared practice/ranked-preview tuning remains provisional (#66).

### Online social blend bonus
The existing +100 normal/+150 blended hit values are retained. The direct-strike bonus now derives from at least two other visible figures with matching current appearance and comparable walking speed within 2.8m, using the same pure predicate as the practice cue. Players, NPCs and decoys are eligible without role classification. The authority evaluates actual strike-time state; no client-supplied bonus, geometry or score. This intentionally changes bonus eligibility in online practice and ranked preview; offline practice and delayed Poison scoring are unchanged. See ADR 0057 (#67).

### Manhunt uninterrupted survival intervals
A runner earns the existing +50 only after an entire 15-second logical life interval without elimination. Its scheduled respawn time must be at or before the interval start; respawning partway through does not qualify even if alive at the checkpoint. At exact halftime the checkpoint still belongs to the preceding round. Team totals, interval length, penalties and winner semantics are unchanged. This counts logical life; delayed world placement when all respawn positions are blocked is not yet incorporated into survival eligibility. Shared practice rules only; ranked remains Deathmatch. See ADR 0058 (#69).

### Confirmed online respawn (#70)
Online arenas opt into explicit placement confirmation in MatchSession. Elimination establishes a minimum three-second delay, not automatic life. The actor remains dead, hidden and ineligible for commands and Manhunt survival until the owning world successfully places it and the domain confirms at the current simulation time. Uninterrupted survival starts from actual confirmed respawn. Domain-only and offline adapters keep their existing automatic logical respawn semantics by default. No wire or scoring-value changes; native collision validation pending.

### Bounded online respawn placement (#71)
The preferred spawn and four authored alternatives are deduplicated and ranked outside live smoke first, then by nearest visible body distance capped at two metres, with original order breaking ties. All visible roles are treated alike. Try each distinct point until the world confirms collision-free placement; even crowded or smoke-covered candidates remain eligible as fallbacks. If none succeeds, wait six ticks (200ms) before retrying. Simultaneously ready actors use rotating initiative order; ordinary movement order is unchanged. No invulnerability, no forced positioning or guarantee against spawn camping; native balance and collision review pending.

### Contract-scoped ability lifetime (#72)
Reveal and pending outgoing Poison are invalidated immediately when the assigned target changes (Wanted rotation or a Deathmatch hit). Their original cooldowns remain; other personal and public effects are unaffected. Modes without assigned targets keep existing behavior, including the separate Manhunt round reset. Decoy expiry also invalidates pending marks on that body. No new fields, owner data or score values. A Reveal never automatically transfers to the next contract without a fresh eligible cast.

### Terminal snapshot lifecycle (#73)
The exact final simulation tick expires public effects whose deadline has been reached, discards pending commands and poison, cancels personal appearance/Reveal/Silence windows without refunding cooldown, and publishes zero motion speed. Still-live smoke and visible independent decoys remain frozen in the terminal observation. No placement, movement, casts or strikes execute at the terminal clock. Scores, winners, acknowledgements, entity identity and pinned loadouts remain unchanged. Later Step calls are inert. Native visual and transport validation pending.
