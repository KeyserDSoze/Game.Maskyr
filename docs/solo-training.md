# Solo training MVP — first local match (#127)

## Quick start without Unreal

Requirements: .NET 10 SDK, Python 3, a modern desktop browser and a checkout of main. From the repository root:

```powershell
python scripts/solo-training.py --character merchant --palette 6
```

The launcher builds MatchHarness in Release, starts a dedicated loopback-only process, waits for its readiness, and opens a browser window. No OIDC, PostgreSQL, Docker, external account, separate server, or second human required. If Python is installed as python3, use that command instead. Ctrl+C in the launcher stops the local service. Start it again for another match; one-time tickets prevent a second connection into the same session. Reloading the browser is not a reconnect mechanism. Use --skip-build only when the matching Release binary already exists.

Choose noble, alchemist, mercenary, phantom, merchant, scholar, artisan or pilgrim. Use --palette 4, 6 or 8. Use --seed 19 for reproducible simulation setup, otherwise the launcher selects a random seed. The other three participants get independently sampled appearances, so duplicates are possible. All selected looks have civilian doubles. Default match duration is eight minutes and the mode is Deathmatch. The final scoreboard contains four participants and tied winners; no progression, rating or XP writes.

The browser is an overhead diagnostic/gameplay prototype, not the finished Unreal art direction. It consumes the same authoritative v2 public bodies and own observation. Only your own ring and manually selected target are marked. The clock, score, target appearance, group membership, parry and stun are own-state information. Final scores are available after completion via the authenticated local result endpoint.

| Input | Action |
|---|---|
| WASD / arrows | Walk, orient by movement |
| Shift | Run |
| Q / click | Select a nearby figure |
| E | Strike (face the target) |
| F | React to incoming strike |
| G | Join / replace / disengage |
| Space | Jump, or grab an authored climb anchor ahead (2.1 m walking, 3.4 m with a Shift run-up) |
| Shift + W into a wall | Auto-climb an authored anchor within 1.6 m without pressing Space |
| X | Open or shut the door before you; otherwise pick up the nearest loose object within 1.5 m, or put down the one you carry |
| V | Open a door, pass through and shut it behind you |
| E (carrying) | Throw the carried object: it takes one point of damage on impact (a jug shatters, a crate cracks, a basket never breaks) |
| E (not carrying) | The swing also damages loose objects in reach: jugs break in one blow, crates in two, barrels in three |
| R | Traverse any nearby authored link |

In the Unreal game X, V, C and Space also act on what is looked at from a few
steps away: the prompt beside it shows the key, and the character walks there
(see [the piazza](piazza-del-pavone.md#what-you-look-at)).

Loose objects (jugs, baskets, barrels, crates) exist only in solo training and friend rooms. In the piazza some townsfolk fetch and carry them too, so having one in hand does not give a player away. A carried object slows the walk (barrels and crates the most) and cannot be taken up a wall. Broken objects reappear at their spot after 20 seconds.

## Native Unreal client

Generate the vertical map and verify its layout as documented in src/unreal/README.md. With the UE 5.9 development installation configured:

```powershell
.\scripts\unreal-dev.ps1 generate-vertical
.\scripts\unreal-dev.ps1 play-training -TrainingCharacter merchant -TrainingPalette 6
```

If the map already exists and has matching evidence, do not overwrite it. Optionally import GeneratedSocialV2 (eight meshes and thirteen clips) and generate original audio first, then add -Skinned -Sound to play-training. One Unreal client connects to the same managed reference training host; the native physics worker is not enabled by this launcher. Both clients use the same domain rules, but browser geometry is simplified and no native compile/render evidence is implied. Closing the Unreal window stops the launcher and host.

## AI participation and fairness

Slots 2–4 run seeded TrainingBot controllers; slot 1 is the only externally controllable participant. Bot perception is bounded to 16 metres with authoritative line-of-sight and own private state. They choose by target appearance and remembered public behavior (observed attacks, sprinting, traversal), not hidden target ID, and use the exact VerticalIntent command path, including geometry, cooldown, civilian penalties, score, respawn, group behavior and parry deadlines. Bots patrol an authored street circuit, pursue visible candidates, use bounded sidesteps, attempt social interactions and disengage. They temporarily avoid figures after an unsuccessful attempt or score penalty, using only own score feedback; suspicion expires. This is intentionally imperfect and does not infer a hidden NPC/player flag. They strike on public evidence and only rarely on a guess. A parry needs sight of the blow, succeeds by chance and takes 5–7 ticks; bots may miss or strike a civilian double ([ADR 0144](../adr/0144-sight-to-parry-and-cpu-hunters.md)). No teleports, free movement, privileged opponent identity or forced hits. Bot policy is preliminary, not a trained ML model. It does not intentionally traverse rooftops or use a full navigation mesh yet. All visible body frames preserve role-neutral schema. Score/identity mapping for the other three participants is emitted only in the terminal local result.

## Verification

Run the deterministic full-clock managed probe:

```powershell
dotnet run --project src/tools/MatchHarness -c Release -- --solo-training-probe
```

The targeted opt-in CI workflow is triggered only by .github/test-training-checkpoint.txt or test-training-* tags. It compiles, runs TrainingBotTests and SoloTrainingTests, simulates a full match, checks the launcher/JavaScript and exercises an actual loopback WebSocket and assets. Full backend and native Unreal suites remain independent. Actual human playtest, visual quality, bot difficulty, intentional climbing and all-mode training are follow-up acceptance gates.

## Native game distribution supersedes diagnostic launch
The preferred playable client is now the native main menu in the Windows package, with Docker Compose training service and repeatable matches. See [native game MVP](native-game-mvp.md). The browser route remains diagnostic; it is not the shipping client. Existing standalone training launcher remains useful for headless and local debugging.


## Difficulty and reproducible telemetry
The standalone/browser diagnostic uses the Standard policy. The native local allocation accepts Beginner/Standard/Expert and pins the policy for the session. Expert probes authored public climb and descent links without privileged target IDs or physics bypass. Run the nine-case benchmark as documented in [native training review](native-training-review.md). More deliberate behavior and parry timing are not evidence of human difficulty calibration; CPU reference and native physics are distinct.

## Returning to the local test

Escape returns to the menu at any time, and Enter does the same on the final
card or the error screen. Backspace starts the test again from scratch with the
same character and difficulty. The client releases the local session and can
recover an interrupted release with the previous session's ticket when
starting again. Tickets are scoped to one session. A late socket close cannot
release a newer session. Connection, admission, and frame rejection now have
separate messages in the native client. Check the client log and the training
service logs if the problem persists.

A finished match never blocks the next one; its result stays readable for a
minute. See ADR 0138.

## Pursuit controls and modes

The main menu chooses Deathmatch or Contract (M). In Contract everyone has one
target and one pursuer, and a mistake hands out a new target. The radar at the
top shows a rough direction and, by colour and blinking, how near the target is.
Q marks a person up to 45 m away; X kicks one of the two pulleys; holding Shift
into a wall climbs it. See ADR 0147.

The control legend is available while holding F1 when the legend option is
enabled. Contextual prompts remain visible when an action is available.

Sustained forward pressure on a resident triggers a short, collision-checked
sidestep and a complaint. Residents do not move through walls or other bodies
to make space.
