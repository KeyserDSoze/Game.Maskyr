# District facades and lighting

Issues #164 and #165 extend the v3 district presentation. The authoritative layout, collision, traversal links and server rules remain unchanged.

## Facades

The original procedural facade planner covers the visible faces of all 17 buildings. It places lime plaster, stone plinths, cornices, recessed-looking glazing, timber sashes, shutters and a mix of arched and flat lintels. Entrances and both ends of each bridge passage are cut out of the dressing. Glazing is a visual treatment on solid walls and does not add a traversable window.

The editor groups the facade pieces by material in hierarchical instanced static meshes. Other city dressing still uses individual actors. The optional Renaissance kit supplies stairs, towers, chimneys and selected props. The district facades no longer depend on its imported wall modules. Canonical walls and floors remain visible, while replaced props keep their collision.

Original seamless plaster maps are generated locally. The source and lighting hashes, face and instance counts, and batch counts are included in the dressing evidence. The editor checks collision on the authoritative geometry before dressing.

## Lighting

The native scene uses a softer warm sun, neutral sky fill, lighter atmospheric haze and restrained exposure and contrast. Covered spaces adapt gradually. Local lanterns use warm colors and limited attenuation radii. The indoor console variables in MaskyrPracticeView remain available for tuning during capture.

## Verification

Run the portable checks with

```text
python3 scripts/test-district-facades.py
python3 scripts/test-facade-surfaces.py
python3 scripts/test-district-lighting.py
python3 scripts/test-district-art-contract.py
```

On Windows with the configured Unreal toolchain, run `.\scripts\start-maskyr.ps1 -RebuildGraphics` to regenerate the map and package. Capture the piazza, street corners, doorway interiors, bridge entrances and roof approaches. Check for seams, shadow acne, clipping, exposure transitions and frame time on the target hardware. Native compilation, cooking, screenshots and performance review remain required for visual acceptance.

## Architectural finish and camera

Corner stones alternate in width and ground-floor windows include iron grilles on selected bays. Piazza paving uses separate cut stones with visible joints and a radial pattern around the fountain. These details share the facade batches and remain outside the entrance and passage openings.

The native vertical client starts closer to the character at a lower angle. Middle mouse switches shoulders. Mouse orbit applies input deltas with project mouse smoothing disabled. Vertical camera follow softens small steps with bounded lag, and the camera collision sweep includes shake. Verify mouse response, shoulder switching, stairs, jumps and tight alleys in a native capture.
