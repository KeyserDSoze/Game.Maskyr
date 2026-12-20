# Open-source locomotion and district review

This review separates source code, art assets and runtime compatibility. Stars and
issue activity are useful discovery signals, not evidence that an asset works
in Maskyr. Visual approval still requires an in-engine review.

## Sources

| Project | Evidence | Decision |
| --- | --- | --- |
| [ALS Refactored](https://github.com/Sixze/ALS-Refactored/tree/25201895ab2e65ee775762244fdd64e4a4838626) | MIT code, foot locking, movement synchronization and animation layers. Its main branch targets UE 5.8. [Issue 679](https://github.com/Sixze/ALS-Refactored/issues/679) records a historical rotation jitter report. [Discussion in issue 683](https://github.com/Sixze/ALS-Refactored/issues/683) raises animation asset references and retargeting. | Evaluate the foot-lock and layering approaches against our existing client. The plugin and its animation assets are not imported. Maskyr targets UE 5.9 and retains server authority. Review each asset's rights before any import. |
| [Foothold Core](https://github.com/gregorik/Foothold-Core/tree/2a8577c9b411c5a402558c5aa317b2167e5f5dca) | Describes MIT-licensed traversal code for UE 5.8 and networked mantle, ledge and ladder modes. | Review as a potential reference for traversal. Its Mover integration requires a compatibility and authority review before adoption. |
| [Town Medieval Generator](https://github.com/silveray/Town-Medieval-Generator/tree/ed90f57534e23cd3a675f2b6c01b8e543501c974) | MIT source includes a [roof plane construction](https://github.com/silveray/Town-Medieval-Generator/blob/ed90f57534e23cd3a675f2b6c01b8e543501c974/generator-1/crates/mde_mesh/src/roof.rs). | The two-slope height formula is adapted in the window pediments. The upstream town style and its separate asset notices are not imported. The MIT notice is retained in [third-party notices](third-party/town-medieval-generator-MIT.txt). |
| [Quaternius Medieval Village MegaKit](https://quaternius.com/packs/medievalvillagemegakit.html) | The author lists CC0, modular interiors, stairs, doors and roofs. The free portion and the full source package differ. | Maskyr already has an optional, explicitly selected FBX import path. Use the existing import and license report. Do not assume the full source package is included or available for free. |
| [UE5ParkourSystem](https://github.com/peilunnn/UE5ParkourSystem) | Public C++ examples describe surface traces and ledge detection. No license file was found in the reviewed repository. | Reference only until the author grants a suitable license. |

## Validation

Social gestures are intermittent, alternate hands and diminish while walking.
The client directs head turns toward nearby plausible partners with brief pauses.
Hand-contact targets take priority over gestures. These are cosmetic changes
and do not alter authoritative movement.

Window pediments are collision-free, grouped with existing facade instances and
reserved away from openings and traversal grips. Check their silhouette, lighting
and scale in Unreal, especially from street level. The portable tests check the
geometry contract and deterministic gesture timing.

To compare locomotion visually, review starts, stops, turns, vault approaches and
group conversations at 30, 60 and 120 FPS. Check both local and remote bodies.

Climbing hand contacts select individual authored holds with a preference for
the current hold. Each hand releases its previous target before reaching for
another. Contact remains bounded by the existing two-bone solver.
