# ADR 0106 — Camera shoulder recovery and street paving

Status: source implementation, native review pending (#201, #202).

## Decision

Probe the preferred camera shoulder and, when obstructed, the opposite
shoulder. After sustained improvement, ease the camera toward the clearer
side. Restore the user's preferred side after sustained clearance. Manual
shoulder changes reset the automatic adjustment. Sweep the final blended
position, including camera shake, before placing the camera.

Add flush flagstones and a narrow edging course along outer street
frontages. Keep the plaza, building footprints and district boundary clear.
The stones use three collision-free instance batches. The dressing report
records the source hash, revision and instance counts.

## Verification

Portable C++ checks cover shoulder hysteresis, recovery and invalid samples.
Focused Python checks cover the camera wiring and street geometry. Native
review should include narrow alleys, manual shoulder changes, corners and
street edges at several frame rates. Check visibility, clipping, paving seams
and frame time. Unreal compilation and visual review remain pending until
a configured native runner or local Unreal toolchain is available.
