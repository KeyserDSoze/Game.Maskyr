# 0165 Clips made for hanging, climbing, falling and killing

## Context

Climbing moved well but looked poor (#358). The `climb` clip was a running
vault, and on walls and edges the body was a standing idle with its limbs placed
by inverse kinematics. Jumps, landings and takedowns were everyday clips.

## Decision

This is presentation only: no rule, protocol or timing changes.

- Clips come from the two Quaternius libraries already used and from
  [Mesh2Motion](https://github.com/Mesh2Motion/mesh2motion-app) (CC0), pinned by
  commit and SHA-256 and downloaded into ignored `art/local/`.
- Mesh2Motion bones have the shared rig's names, so retargeting copies world
  orientations and the place of the hips. `scripts/glb_meshopt.py` unpacks the
  compressed files, which Blender 4 cannot read.
- New clips: `wall_climb`, `hang`, `mantle`, `leap`, `fall`, `land_deep` and
  `down_forward`. `strike` and the jump clips are replaced. `climb` stays the
  vault used through windows and hatches.
- The wall climb is stepped by the height climbed and the clamber by its phase,
  so hands and body move together and stop when the body stops. Inverse
  kinematics still puts hands and feet on the real stones over them.
- The clamber's root motion is taken out at build time against the same figures
  the client places hands with; a test keeps the two equal.
- A victim struck from behind falls to the knees and forward.

## Consequences

- Character assets must be fetched again and graphics rebuilt. A pack without
  the new clips still loads and plays the older moves.
- No free source has a takedown animated for two bodies; attacker and victim are
  still placed against each other by the client.
- Nothing here has been seen in the engine: review it in a packaged build.
