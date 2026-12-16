# Native art revision 3 — Hollow District surface pass (#145)

## Scope and compatibility

The Unreal presentation layer remains separate from the authoritative layout and social simulation. Keep all 33 canonical collision boxes, 16 traversal links, 386 existing thin ornaments (actual canonical evidence from revision 2), 8 appearance IDs and the shared rig / 13 motion contracts. This revision does not replace the character meshes or claim new mocap, IK or crossfades. The role-neutral presentation policy remains unchanged.

- New original tileable masonry and staggered paving materials (color, normal and roughness, 256 px). Mortar and beveled stone edges differ from the earlier generic noise.
- Per-box material instances approximate a 2 m repeat on the longest box dimension: the 80 m ground uses 40 repeats instead of 2. Cube UV aspect ratio still limits texel density on other faces; full world-aligned mapping is a follow-up.
- Preserve art revision 2 textile/timber assets and generated character pack naming.
- Explicit atmospheric sun, softer directional light, slightly higher sky fill and thinner fog. These are tuning candidates, not visually calibrated lighting.
- Static, noncolliding, non-shadow-casting flush ornaments reduce unnecessary shadow geometry. No measured FPS improvement yet.
- A content-hashed optional texture pack can be used without editing game code. The optional assets live outside the always-cook material directory; only referenced assets should be cooked.

## Default (zero external content)

On a synchronized Windows UE 5.9 workspace:
```powershell
Remove-Item Env:MASKYR_DISTRICT_CC0_MANIFEST -ErrorAction SilentlyContinue
.\scripts\start-maskyr.ps1 -BuildPackage -Version 0.1.0-alpha.4
```

This regenerates materials/dressing. Existing character FBX imports remain valid if their source-hash receipts match. Existing canonical map geometry must still match its original evidence. Use a new package version/destination. Do not delete generated or user-authored assets to bypass a failed check.

## Optional local CC0 pack

Poly Haven's assets are CC0: https://polyhaven.com/license. Select suitable materials manually; review the individual asset and retain its source/license evidence. No account login, purchases, scraping or downloading are performed by this pipeline. A license declaration and hash check are not independent legal verification; the operator must confirm provenance.

Place six square 8-bit RGB/RGBA, non-interlaced PNG files (256, 512, 1024 or 2048 pixels) under ignored `art/local/my-district/`. A family must have matching channel dimensions. Use seamless albedo without baked lighting, DirectX tangent-space normals (not OpenGL green-channel convention) and linear roughness, not glossiness. Use one CC0 source/author covering the six files; if using multiple authors, create a separately reviewed composite provenance record before declaring it. Create a JSON manifest with this structure (replace every example value):

```json
{
  "version": 1,
  "license": "CC0-1.0",
  "author": "Verified asset author",
  "source": "https://example.org/actual-asset-provenance",
  "licenseEvidence": "https://example.org/actual-license",
  "files": {
    "MasonryColor": {"file": "masonry_color.png", "sha256": "<64 lowercase hex characters>"},
    "MasonryNormal": {"file": "masonry_normal.png", "sha256": "<64 lowercase hex characters>"},
    "MasonryRoughness": {"file": "masonry_roughness.png", "sha256": "<64 lowercase hex characters>"},
    "PavingColor": {"file": "paving_color.png", "sha256": "<64 lowercase hex characters>"},
    "PavingNormal": {"file": "paving_normal.png", "sha256": "<64 lowercase hex characters>"},
    "PavingRoughness": {"file": "paving_roughness.png", "sha256": "<64 lowercase hex characters>"}
  }
}
```

Generate each hash with `(Get-FileHash path-to-file.png -Algorithm SHA256).Hash.ToLowerInvariant()`. Set the explicit opt-in before packaging:

```powershell
$env:MASKYR_DISTRICT_CC0_MANIFEST = (Resolve-Path 'art/local/my-district/manifest.json').Path
.\scripts\start-maskyr.ps1 -BuildPackage -Version 0.1.0-alpha.5
```

A malformed or incomplete manifest, unsafe filename, symlink, file/hash mismatch, unsupported image, corrupted PNG or unequal channel dimensions fails instead of silently importing another texture. The package's dressing step writes `TestResults/Unreal/vertical/dressing.json` with art revision, layout/source hash, pack ID and texture hashes, and the declared license evidence. Do not commit any external asset binary or manifest to main by default.

## Test and release gates

```sh
python3 scripts/test-district-surfaces.py
python3 scripts/test-district-art-contract.py
python3 scripts/test-district-dressing.py
python3 scripts/test-art-surfaces.py
python3 -m compileall -q scripts src/unreal/Editor
```

The portable tests validate deterministic PNGs, tile periodicity, physical-scale plan, license/digest failures and source wiring. They do not execute Unreal Python or C++. The existing explicit presentation workflow includes the new tests.

Native acceptance remains: compile UE 5.9, cook, compare menu and actual gameplay at 720p and 1080p, check sun and shadow readability, actual texture import / normal orientation and UV scaling, inspect all eight characters, complete two training matches, verify no role-specific visible cues, measure GPU/CPU frame time against revision 2. No native release or automated full test trigger is implied.

## Integration note — 2026-12-16

GitHub main initially pointed to 4afddeda; issue comments #138–#144 recorded successful local Windows fixes and package captures but reported rejected pushes (HTTP 403). The referenced commits 8a5c0042, 94f83fb0, cc6c979d are not retrievable through GitHub. Do not confuse those local results with this revision. Preserve those commits and integrate the local branch with remote main using an ordinary merge (no force push); resolve overlaps in the launcher and practice-view lighting against the local fixes. Native package acceptance must be repeated after integration.
