# Maskyr — Trust no one

## Product pillars
Original social stealth PvP; every face could be a rival. Reward patience, crowd blending, observation, deception and clever counterplay. Players and NPCs must be visually and behaviorally plausible. High-quality graphics, original map composition, animation and immersive audio are essential, not a post-MVP afterthought.

## First playable vertical slice
Exactly one original map and four playable character archetypes. At least one character and sufficient competitive starter abilities available at level one; the rest unlocked by progression. NPC population is configurable and profiled; no fixed final cap. Proposed initial Deathmatch mode with 4–8 players and 8–10 minute matches; target selection/penalties/scoring and initial skill count TBD by playtest. Other modes can be added later. Candidate skills: disguise, decoy, crowd morph, smoke, reveal, delayed elimination, silence and teleport; not committed release counts. No direct stat advantage from levels.

## Progression
Every valid completed victory and defeat earns positive XP; victory earns more. Proposed initial tuning: 100 XP win, 40 XP loss (not final); configurable and versioned, with levels and character/skill unlocks. Define draw, disconnection, abandonment and abuse policies separately. Player sees match breakdown, total XP, level and next unlock. Server settles once, atomically; duplicate result cannot award extra XP.

## Art and audio
Create an art bible and a representative final-quality scene alongside the greybox. Visual reference: Assassin's Creed-era richness and atmosphere; no copied assets, character designs, maps, music, brand or interface. Candidate setting: original historical European city; not yet approved. Evaluate Unity HDRP for high-fidelity desktop rendering with benchmark against target hardware before locking pipeline. One map with open plazas, narrow alleys, crowd anchor points, distinct landmarks, fair escape routes, readable silhouettes, consistent lighting and navigation. Four characters with coherent rig, materials, animation and NPC-compatible appearances. NPC visual diversity via modular licensed/original variants, LODs, animation quality and pooling. Art asset inventory tracks origin/license/redistribution rights; use Git LFS for appropriate binaries, never commit nonredistributable source assets to public repo.

Audio: spatial footsteps, crowds, environments, ability cues, original/licensed music, mixing and accessibility. Sounds must not reveal hidden roles unfairly. English and Italian text from day one; localized subtitles and voice plan with no promise of recorded voice-over before scope approval. UI language switch and fallback; no hardcoded UI strings.

## Online practice expansion
Deathmatch, Wanted (30-second contract rotation), Assassinate (no assigned target) share the same practice arena, ability sandbox and four-player admission. Practice results and recent history do not award XP. Ranked immutable loadout pinning is implemented internally; public ranked queue, independent worker authorization and result ingress remain disabled/unimplemented. Manhunt now adds 2v2 teams, two four-minute rounds, role reversal, hunter eliminations and runner survival points. Team result is persisted without practice XP. Values provisional. See ADR 0023–0028.

## Manhunt survival refinement
Survival points now require uninterrupted logical life during a full 15-second interval, rather than only being alive at the checkpoint. The existing reward and round schedule remain provisional; blocked physical respawn placement is a separate acceptance concern (#69).
