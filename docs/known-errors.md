# Known errors

Mistakes already made in this repository, with the cause and the rule that prevents them. Read this before changing build scripts, Unreal Editor Python, the native client, PowerShell tooling or tests. When a new mistake costs time, add an entry in the same commit as its fix: symptom, cause, rule.

## Unreal Editor Python (`src/unreal/Editor/*.py`)

| Symptom | Cause | Rule |
|---|---|---|
| `AttributeError: type object 'MathLibrary' has no attribute 'make_transform'` | UE 5.9 does not expose `unreal.MathLibrary.make_transform` to Python. | Build transforms with `unreal.Transform(location=,rotation=,scale=)` through the `make_transform` helper in `dress_vertical.py`. Check the Python API of a new engine call before using it. |
| Material slots look unchanged after `set_editor_property` | Array elements returned by Unreal Python are temporary copies. | Rebuild `unreal.StaticMaterial` / `SkeletalMaterial` structs and assign the whole array. |
| `Unmapped Quaternius material slot: ...` during kit import | A new kit mesh uses a material name that has no mapping in `import_renaissance_kit.py` (for example `MI_MetalOrnaments`). | Map the slot when adding a kit module to `ASSETS` in `scripts/renaissance-map.py`, then rerun the import. |
| Dressing step takes a quarter of an hour | One saved material-instance asset per canonical box (600+ boxes). | Share instances per family and tile bucket. Never save one asset per actor. |
| Imported bones or sockets are 100x off | FBX armatures carry a unit scale; `GetSocketTransform` scale is not 1. | Draw through batched boxes at the socket world transform instead of attaching static components. |
| Vertical geometry rejects the authoritative v3 layout | The Unreal Python generator capped canonical boxes at 700, while v3 can contain 806 boxes. | Use one versioned bounded limit (currently 2048 boxes and 2048 links) for both accepted arrays. |
| Vertical launchers reject generated v3 evidence | `play-training -editor` and `unreal-local.py` used fixed 33-box / 16-link v2 checks. | Validate v3 by positive bounded counts and the layout SHA/map identity; use `play-vertical -Mode deathmatch` for the v3 district. |
| Vertical client rejects authoritative v3 link IDs | The C++ loader capped link IDs at 5000, while v3 reserves IDs through 10000. | Accept the versioned 16-bit link-ID range 1–65535 and retain duplicate-ID rejection. |
| `'NoneType' object has no attribute 'set_lods'` during `-RebuildGraphics` (#352) | Under `-run=pythonscript` a module that loads late (here the mesh editor) has no editor subsystem instance. The stand-in editor handed one out for every request. | Allow `get_editor_subsystem` to return `None` for anything but the level, actor and asset subsystems, and make the stand-in do the same. |
| Decorative loft floors or ceilings cover part of a stairwell | The visual opening retained the old narrow width or used a single full ceiling plane. | Derive openings from the authored paths and dress only the actual slab undersides. |

## Reading Unreal logs

- `Missing cached shadermap ... compiling`, `Failed to find object ... MI_...` and `Failed to load 'aqProf.dll'` are warnings. They are not the failure.
- The real error is the line `LogPython: Error: Traceback` or `Error:` above the commandlet summary. Search the log for `LogPython: Error`, not for the last lines.
- `Unreal command failed: -1` only means the commandlet reported an error; open `src/unreal/Saved/Logs/Maskyr.log`.
- `Engine exit requested (ConsoleCtrl RequestExit)` means the run was interrupted by Ctrl+C. A full graphics rebuild takes about 7 minutes; wait for `Packaged game:`.

## Packaging and launcher scripts

| Symptom | Cause | Rule |
|---|---|---|
| `-RebuildGraphics` stops at `Invalid gallery arch evidence` | The launcher demanded at least 100 arch parts; removing crossings (#269) left 64 and nothing ran the gate. | Counts that follow the layout come from the planners in `validate-district-interior-evidence.py`, never from a number in `unreal-dev.ps1`. Run `test-dress-vertical-run.py` with `MASKYR_EXPORTED_DISTRICT` after any layout or planner change; it executes the real gates. |
| `Output already exists: dist\Maskyr-<version>-Win64` | `package-maskyr.ps1` never overwrites a package. | `start-maskyr.ps1 -BuildPackage` now generates a unique version; pass `-Version` only when you need a fixed one. |
| Package has no Renaissance buildings (`renaissanceDecorations: 0`) | `MASKYR_RENAISSANCE_KIT` was not set, or `Resolve-Path` treated `[Standard]` in `Medieval Village MegaKit[Standard]` as a wildcard. | Build the kit path with `Join-Path` and test it with `Test-Path -LiteralPath`. Run through `start-maskyr.local.ps1`, which sets all environment variables. |
| `Invalid Renaissance import evidence` or `Incomplete Renaissance kit evidence` | The asset counts in `scripts/package-maskyr.ps1` and `scripts/unreal-dev.ps1` no longer match `len(ASSETS)` in `scripts/renaissance-map.py`. | Change the count in all three places together (currently 30). |
| `start-maskyr.local.ps1` shows no new graphics | Without options it reuses the last package. | Use `-RebuildGraphics` (or `-BuildPackage`) after any presentation change. |
| Capture or launch fails on port 8099 | A previous Maskyr process or training host is still running. | Run `scripts/stop-maskyr.ps1` first and stop leftover `Maskyr` processes by id. |
| `Invalid facade or lighting evidence` during `-RebuildGraphics` | The PowerShell gate in `unreal-dev.ps1` hardcoded facade revision 5, while `scripts/district-facades.py` declares `VERSION=6`. | Keep the gate equal to the `VERSION` constant of each generator; check `VERSION=` in the script before changing a gate. |
| `Close the Maskyr Unreal Editor or commandlet before rebuilding graphics.` while nothing is visible | A stalled `UnrealEditor-Cmd.exe` commandlet from an interrupted run still holds the project. | Find it with `Get-CimInstance Win32_Process` (name `UnrealEditor-Cmd.exe`, command line containing `Maskyr.uproject`) and stop only that PID. |
 Binary UE 5.9 reports "Server targets not supported". | `build` compiles only MaskyrEditor and Maskyr; the server/library targets are separate actions that need a source engine. |
| `capture-native-home.ps1 ... Native Home capture launcher failed` | Python launcher error that the script hides. | Run `python scripts/unreal-menu.py ...` directly to see the traceback. Console variables for review captures go through `-ExecCmds`. |

## Unreal C++ (`src/unreal/Source/Maskyr`)

- After a graphics rebuild no match started on the piazza: "Local map
  unavailable" (#321). The export carries `"windows":[]`, and the client then
  required `MI_Dress_WindowGlass`, which only `dress_vertical.py` makes. A
  generated asset may be required only when the current map uses it; check every
  `LoadObject` of one against the scripts that map runs. `-RebuildGraphics`
  deletes `Generated/Materials`, so a leftover asset hides the dependency until
  then. The log line `Maskyr map refused at ...` names the part that failed.
- The same again (#347): the piazza's windows and doors became things the client
  draws, with materials only the district makes. Ask for a moving fixture's
  material through `FixtureMaterial`, which knows both maps and has a plain one
  to fall back to; `scripts/test-native-client-materials.py` checks it.
- C4458 is an error: a local named `Owner`, `Skeleton` or similar shadows a member. Pick a different name.
- The same for C4456 (#351): a `const bool Locked` inside a function that already
  had a `Locked` stopped the build. Only Unreal compiles the client, so run
  `scripts/test-native-shadowing.py` after editing it
  (`pip install tree-sitter tree-sitter-cpp`; without them it is skipped).
- `C2872: 'Projection': ambiguous symbol` in `MaskyrWorldABI.cpp`: `Projection` exists in several scopes after `using namespace`. Qualify it as `MaskyrSpatial::SurfaceSupport::Projection`.
- Do not add or reorder fields in a frame sent to every mode. Optional data (for example `movables`) is added only where it cannot reveal a hidden role, and the client accepts the old frame unchanged.
- Cosmetic code (poses, effects, indoor grade, grab hints) must derive only from public data; nothing client-side may tell a player from a civilian.
- Townsfolk given something players can do still behaved unlike them: a carried barrel slowed the player but not a neighbour, because `TryWalk` ignored `SpeedScale`. When townsfolk learn a player action, check that every limit on it (speed, reach, climbing) applies to both, and assert it in a test.
- After leaving a test, Home showed "Connection or protocol failed" and ignored every key: the match bodies stayed in the stage and the preview reused one of their ids with another look, which `AddSkinnedBody` refuses (#257). Call `ResetMatchState` on every way out of a match, and never `Fail()` for a menu preview.
- A bug fixed only from its description came back: re-entry was first treated as a server allocation problem. Follow the on-screen message back to each `Fail()` call before changing the host.

## C# and tests

- Players saw no windows indoors: the ground floor only had grilles painted on
  solid wall, and a closed window was one opaque near-black slab (#271). A window
  needs a real opening or a lit pane on the room side. Check it from inside.
- `lantern_material.py` emits its own colour and ignores the `Color` parameter,
  so a new tone on that material glows amber. Call `ensure` with a new name and
  emission for any other light colour.

- "Training data rejected. Check client and service versions." appeared in the
  middle of a match: `Halt()` left `Rounding` set, so a grounded body crossing a
  link was sent with facing (0,0), which the client refuses (#268). Every rule in
  `FMaskyrVerticalWire::Decode` is mirrored in
  `tests/backend/Applications.Tests/NativeFrameContract.cs`; change both together
  and drive real matches through it.
- Adding `self.radar` broke every four-player match while solo training and the
  native client checks still passed. The private frame is also checked by
  `VerticalFrameIntegrity`, and `VerticalWorkerConnection` rebuilds it field by
  field from the native worker. A new frame field goes into both, into
  `VerticalStudyExport`, the client decoder and `NativeFrameContract`; then run
  the whole Applications suite, not only the training tests. See #299.
- Two signed-in players shared a match and only one kept the result:
  `maskyr_training_matches` still had `match_id` alone as its key, from when a
  training match had one human (#310). When something goes from one to many,
  look for keys, "already saved" checks and caches that assume one, and test
  with two accounts.
- `test-district-palaces.py` and `test-district-storeys.py` fail against an old
  export. Write `MASKYR_EXPORTED_DISTRICT` again with `--vertical-layout-v3`
  after every layout change.

| Symptom | Cause | Rule |
|---|---|---|
| `CS0104: 'VerticalRoom' is ambiguous` in `Applications.Tests` | `Maskyr.Rules.VerticalRoom` and `Game.Maskyr.MatchHarness.VerticalRoom` share a name. | Add a `using X = Namespace.Type;` alias in tests that import both namespaces. |
| Analyzer errors `xUnit2013`, `CA2013`, `CS8752` | `Assert.Equal(0, collection.Length)`, `ReferenceEquals` on structs, `new()` as array element. | Use `Assert.Empty`, index comparison, and an explicit factory method. |
| Domain tests fail after changing the district layout | Fixture and counts are stale. | Regenerate `scripts/fixtures/district-v3.json` with `dotnet run --project src/tools/MatchHarness -c Release --no-launch-profile -- --vertical-layout-v3-baseline <absolute path>` and update the counts in `scripts/test-renaissance-map.py`. |
| The regenerated fixture does not match `VerticalStudyExportTests` | `--vertical-layout-v3` writes the full district with the residential windows; the checked-in fixture is the baseline without them. | Write the fixture with `--vertical-layout-v3-baseline`; use `--vertical-layout-v3` only for `MASKYR_EXPORTED_DISTRICT`. |
| 2 failures in `MatchTransportTests.VerticalReferenceFourSocketsUseExplicitV2AndAbortWithoutScores` | Pre-existing, unrelated to presentation work. | Disclose them; do not claim a fully green suite. |
| A `build-*` tag fails on CI while the local build passes | Only a full `dotnet build Game.Maskyr.slnx -c Release` compiles every test project. | Run that command before tagging. |
| A new floor makes the traversal map reject duplicate IDs | Existing facade ledges already occupy surface IDs above 300. | Reserve a separate range and check uniqueness against the exported layout. |
| xUnit2031 rejects a new test during the build | Assert.Single was called on a Where result. | Use Assert.Single(collection, predicate). |
| Residents turn back at the top of a stair | Adjacent floor slabs were checked individually, leaving an artificial unsupported seam. | Check the union of coplanar top faces across the body footprint and route around real openings. |

## PowerShell on this repository

- Multi-line `.Replace(...)` on source files silently does nothing when the file uses CRLF. Use the editor tool or a regex that tolerates `\r?\n`.
- `Resolve-Path` and `Select-String -Path` interpret `[` and `]`. Use `-LiteralPath`.
- Run Python tests with `PYTHONDONTWRITEBYTECODE=1`. Some `.pyc` files under `scripts/__pycache__` are tracked: remove only untracked ones (`git clean -X scripts/__pycache__`) and check `git status` for deletions before committing.
- Do not judge a Python test run by its last output line (a trailing blank line hides `OK`); check the exit code.
- Long runs (packaging, rebuild) run detached from the prompt; never start a second Unreal commandlet while one is running.

## Rendering

- Textures on the scaled engine cubes stretched: a 20 m by 6 m wall showed the
  pattern three times wider than tall (#323). Each mesh's UVs run 0 to 1 per face
  whatever its size. Project along world axes for static city surfaces.
- Faces went black against the sun and the square looked washed out (#322). The
  config selected Lumen, but the game was built for DirectX 11 / SM5 without
  Generate Mesh Distance Fields, so there was no bounced light at all, and
  exposure and tints had been tuned around that. Selecting a renderer feature
  does not turn it on: set its prerequisites, and read the shader model in the
  window title (`PCD3D_SM6`).
- "High" drew 87 % of the window (engine scalability preset) and looked
  pixelated. Set the resolution scale after `SetOverallScalabilityLevel`.
- The movable sky light floods covered rooms with blue light. Do not fix interiors by raising lantern intensity; the indoor exposure grade in `AMaskyrPracticeView::UpdateIndoorGrade` handles it and is tunable with `maskyr.Indoor*` console variables.
- The procedural timber material stretches a blue zigzag over scaled boxes. Timber uses the masonry PBR set with a warm colour.


## Plaza stair placement

- Upper flights shared a lane and crates blocked some ground-floor approaches.
  Keep adjacent flights separate, reserve their approaches, and generate
  dressing from the exported flight paths. Regenerate the district fixture
  after changing authoritative geometry.
- A portable art check still expected facade revision 5 after the generator
  and launcher moved to revision 6. Read the generator revision in the check.

- An imported stair module can appear outside a facade when its pivot or local
  axis differs from the planner's assumption. Generate interior flights from
  the authored stair coordinates and check their bounds against the building.

## Presentation budgets

- Adding planter reliefs to the main piazza mesh plan exceeded its
  5,000-piece limit. Keep small repeated reliefs in the architectural
  detail batches and retain a separate count in dressing evidence.

## Layered animation source checks

The grounded animation contract still looked for the former single idle and
previous locomotion clocks after pose layers were introduced. Check the
per-layer idle clock, matching idle transfer, and phase progression in the
active layer loop when updating this source contract. See #242.

The climb contact source check also needs to follow the current hand latch
update and its authored hold input. The old direct selection call was removed
when contact weights became persistent. See #242.


## Social interaction verification

A social action remained active across ticks and repeatedly toggled membership.
Consume the action once, reserve borrowed civilian seats for a bounded time,
and test variation across a time interval. Clamp profile speeds at their
declared float bounds. See #243.

A borrowed seat must retain its original resident while the visitor remains
in the group. Expiring the return record after 600 ticks loses that seat.
Keep the record tied to group membership and reject nested substitutions.
See #244.

Removing a social member must pass the current simulation tick to regrouping.
Using tick zero makes the gathering deadline expire immediately in a late match.
See #245.

## Traversal access

A traversal can outlast a palace invitation. Check surface authorization
again at the final landing for both authored links and walking stairs.
Interrupt at the current position when access is denied. See #246.

## District batch evidence

If Unreal reports success but `dress-vertical` raises
`Invalid district batch evidence`, check the generated report. The v3
boundary primitives raised the batch count from the piazza-only plan to
130, exceeding the former limit of 120. Validate the complete plan with
`scripts/district-batches.py <layout.json> <dressing.json>`. It reports
the expected and actual counts. See #247.

## Palace entrance presentation and stairs

Dark interiors can obscure the palace entrance even when local lamps are
present. Check the daylight profile and indoor exposure together. The central
screen requires a side approach, followed by forward input at the stair entry.
The entry must align with the first flight segment. See #248 and #250.

The art contract test still expected lighting revision 5 after the presets
changed to revision 6. Read the planner's revision in the test so the native
evidence gate stays synchronized with the source. See #248.

## Palace stairs clip or refuse to ascend

The invitation check originally ran at the top of the staircase. Managed
walking tests used an unrestricted body, so they missed the player gate.
Check admission at the entrance and test the actual household policy.
The visible treads also lacked a solid side volume. Use the shared flight
geometry for swept blocking and support, and test forward movement from
both edges after passing the vestibule screen. See #252.

The grounded movement contract test must follow the shared sweep wrapper.
Assert both the call and its collision/access checks so refactoring cannot
silently remove either. See #252.

## District v3 native spatial bounds

The native spatial ABI retained the smaller study bounds and a 256-box limit.
The v3 district contains more than 800 boxes and reaches 60 by 50 metres.
Use the shared native bounds contract for the complete district and validate
the exported layout before starting a native worker. See #254.


### Facade evidence after adding climb grips

The district can generate fewer facade instances when windows and ornaments
are omitted around climb grips. A fixed minimum of 10,000 rejected the valid
9,325-instance plan even after Unreal reported zero errors. The dressing
validator now compares facade counts and batches with the current layout
and planner. After pulling the fix, run `scripts/start-maskyr.ps1 -RebuildGraphics`
to regenerate the graphics and package.

### Stair enclosure compilation

The first enclosure build failed with CS1673 because a local function in a
readonly struct accessed instance members. A third stair-flight construction
site also lacked the enclosure argument. Keep shared flight geometry immutable
and update all construction sites when changing its contract. See #258.

Enclosing the entire approach blocked the stair entry capsule at the edge,
including palace residents. Set side walls back from the entrance and exit
so the existing swept centring step can run. Test both edges and the steward's
round trip. See #258.

### Interior dressing counts after adding runners

A successful Unreal dressing pass could be rejected by the PowerShell
validator because it assumed 36 pieces per storey and 63 per loft flight.
Selected flights now include 18 runner pieces. Validate counts and source
hashes against the current planners and report the mismatched fields. See #260.


## Residential windows and light colors

Unreal's Python Color constructor accepts BGRA positional arguments.
Passing an RGB tuple made amber lanterns blue. Set named channels and read
the component color back during generation. See #261.

A closed stair soffit intersected the first palace's roof hatch, and
upper-floor furniture blocked the rear window approaches. Keep the hatch
shaft clear and move the furniture with its visual dressing. Check every
authored link and the exported window openings. See #261.

Presentation source tests must cover the current stair runners and the
optional F1 legend. Update their contracts when those features change.

### Unreal vertical wire compilation

The open-window decoder declared `Items` inside the scope of the entity
array pointer with the same name. Unreal Build Tool treats C4456 as an error.
Use a distinct name for each array and compile the native client after wire
changes. See #261.

## Movement space in generated geometry

- Residents met head-on on stairs and never passed. The yield offset was
  0.77 m, less than two body radii (0.8 m). A flight must allow 0.8 m of
  lateral separation, and its shaft must be at least that wide.
- Stair plus furniture closed the whole width of the 6 m shops. Run the
  walk-in test for every room after placing furniture or flights.
- Residents stopped against stair flanks because path grids read only the
  collision boxes. Paths must use `VerticalDistrict.ClearForBody`, which also
  knows the solid flights. See #262.
- A walker stopped dead at a wall corner after routes were straightened: the
  shortcut touched the body-sized corner exactly, and rounding put a later step
  inside it. Shortcuts need a few centimetres of margin. See #272.

## Presentation contracts follow managed code

`scripts/test-parkour-continuity-contract.py` and
`scripts/test-district-lighting.py` match exact source strings. Run the
presentation checks after editing `TraversalBody` or `MaskyrDaylight.h`.
`scripts/fixtures/district-v3.json` comes from the non-residential layout
(`VerticalStudyExport.LayoutV3Baseline`), not from `--vertical-layout-v3`.

## Left and right on the character mesh

- Hands were crossed at window sills and door handles. The skinned mesh faces
  component +Y, so component +X is its **left**, but the client read
  `BodyRotation.RotateVector({1,0,0})` as right. Choose sides from the heading
  with `BodyMotion::LeftOf` or `NearerSide`, never from the component X axis.
  See #282.

## A walk surface is not the floor

- Jumping off some roofs left the body in mid air. Walk surfaces are inset from
  the solid under them, so a body can rest on a rim with no surface, and they run
  across stair openings, so a surface does not prove there is floor. Ask
  `HasSupport` about the actual point, and after changing traversal or district
  geometry check that jumps still end on something. See #285.

## Townsfolk who walk

- Walkers stood frozen for minutes and no test noticed, because tests followed
  them for seconds. Straight paths crossed people standing still, the sidestep
  tried one side only, a blocked path was never planned again and two people
  could face each other for ever. After changing routes, stops or district
  geometry run `VerticalWalkerFreezeTests`, which follows every walker for a
  whole match on several seeds. See #291.
- A retry added to `VerticalGroundGrid.Path` made the server ten times slower:
  conversations ask every tick for places inside a wall. Keep a failed `Path`
  cheap, put walking retries in `Unstuck`, and time the ticks of a whole match
  after touching navigation. See #291.

## Body count in clients

- The browser training page rejected every frame, because it and a smoke script
  still expected 43 bodies after the district grew. The count is repeated in
  `MaskyrPresentation.h`, `training.js`, `capture-native-training.ps1`, two smoke
  scripts and the application tests: change them together, then run
  `smoke-solo-training.mjs` and `smoke-native-training.mjs`. See #287.

## Computer opponents on stairs

- A CPU opponent stayed on a flight for the rest of the match: a flight moves
  only under movement input, and the bot sends none while it is not on level
  ground. Anything that moves a body by input alone must be checked for CPU
  controllers too. See #292.

## Things hung on a wall

- The pulleys were placed against the layout alone and hung straight through a
  shop awning and the climbing ledges: balconies, awnings, signs and ledges are
  added by the art scripts, not by the layout. Check anything new on a facade
  against their plans; `scripts/test-pulley-clearance.py` shows how. See #296.

## People who must pass one another

- Townsfolk froze for good on the piazza's flights and blocked players too. The
  flights were 2.2 m wide, so stepping aside left less than a body's width, and a
  climber who set off a step behind the foot hit the edge of the floor above.
  After adding or narrowing a flight or a doorway, run
  `NobodyStaysFrozenOnAStair`, and size stair openings for someone entering from
  `ClimbEntryRadius` behind the foot. See #315.
- `VerticalWalkerFreezeTests` failed for two walkers nowhere near a change: they
  were idlers in a long chat, which has no time limit, and any change in crowd
  behaviour reshuffles the whole simulation. Find out what a frozen walker is
  doing before blaming the change, and keep a map's workaround on that map. See
  #315.

## A path with nothing drawn under it

- The piazza's stairs stopped halfway and nobody could see it in a test. Its flights
  are links that bodies walk along a slope; only the masonry under each low end is a
  box, so only that was drawn. Art made from collision boxes alone misses every
  walked path: draw it from the exported flights, and check that something is
  underfoot all the way (`test-pavone-dressing.py`). See #340.

## A change to walls reshuffles the whole town

- Stopping the piazza's interior walls at the facades moved a doorway by 7 cm and
  let eight more carts and crates into the street: every piece of furniture and
  townsperson was placed differently and two crowd tests failed. Before blaming
  the behaviour, export the layout before and after and compare `openings` and
  `furniture`; only what you meant to change should differ. See #342.

## Blender frame rate after an FBX import

- `build_pack.py` sets 30 frames a second, but importing a hair FBX sets the
  scene to the file's 24, so the clips are read and baked at 24. Turn seconds
  into frames with the scene's own `render.fps` at that moment, never with an
  assumed 30. See #358.
