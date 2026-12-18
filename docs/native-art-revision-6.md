# Piazza and traversal review

The v3 district dressing now uses continuous stone pilasters and projecting
courses along authored climb routes. The central fountain has an open segmented
rim, a visible water surface and a tiered stone figure. Market counters carry
different goods and striped fabric valances. A climbable crate supports a timber
speaking platform and lectern, with three listeners facing the speaker.

The scene uses existing collision and public figure positions. The server
owns movement and support. The client infers gestures from the same public
poses for every figure. The camera applies mouse movement immediately with a
higher orbit gain. Climb speed ramps at the beginning and end of the authored
path, with collision sweeps and the existing speed limit retained. Jumps
allow bounded horizontal steering and preserve momentum when input is released.

## Verification

Run the portable source checks from the repository root.

```sh
python3 scripts/test-piazza-life.py
python3 scripts/test-renaissance-map.py
python3 scripts/test-district-art-contract.py
```

The Python checks validate placement, deterministic output and unchanged
collision data. Managed tests cover the supported scene and climb timing.
Unreal automation covers camera response and public audience recognition.
Native rendering and performance remain pending until an Unreal 5.9 run.

## Windows graphics rebuild

After pulling main, close the Unreal Editor and use PowerShell from the repository
root with the actual Unreal installation set in `UNREAL_ENGINE_ROOT`.

```powershell
.\scripts\start-maskyr.ps1 -RebuildGraphics
```

This regenerates the district and packages a new client. In training, inspect the
fountain from the street, the speaking platform, the stalls and a facade climb.
Check fast mouse turns, jump takeoff, the mantle and landing at the chosen frame
rate. Capture screenshots and measure frame cost before accepting the visuals.
