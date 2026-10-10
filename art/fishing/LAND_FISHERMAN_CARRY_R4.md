# Fisherman fish-tub carry, round 4 — PROPOSED

## Author correction and failed baseline

The round-3 tub looked supported by long side poles and fingertips. The author's
verdict was: **“In his arms, not resting on his fingertips.”** R3 remains in
commit `4009846` and its local review files; it is not approved. Its 61-frame
triangle-collision test passed, but collision freedom could not establish the
visual support relationship. The side render exposed the failure.

## R4 candidate

This separate candidate keeps the same Quaternius rig, outfit, grounded
`Walk_Carry_Loop` and wooden tub/fish material. It removes the side poles,
moves the tub center 16.5 cm back toward the chest relative to R3, narrows
its front-to-back footprint to 68% while retaining its 46 cm width, and lowers
the tub 4.5 cm onto the forearms. The catch was slightly gathered toward the
center to stay inside the narrower vessel. Neither arm nor hand was warped.

The edit is reproducible from the preserved R3 scene:

```powershell
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b art/fishing/review/fisherman_carry_r3_tub.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_carry_cradle_r4.py
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b art/fishing/review/fisherman_carry_r4_cradle.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/audit_fisherman_carry_cradle_r4.py
py -3 art/tools/make_fisherman_carry_cradle_r4.py
```

The candidate scene and review images are under ignored
`art/fishing/review/`: `fisherman_carry_r4_cradle.blend`,
`carry_r4_cradle.gif`, `carry_r4_cradle_contact.png`, and
`carry_r4_cradle_views.png`. These are local preview artifacts; no sprite,
worker animation or installed game asset has changed.

## Verification and limits

The audit checks 61 integer frames × 4 skinned body meshes × 4 tub parts
(976 mesh pairs), root attachment, and fish-shell overlaps. It checks that
the long side handles are absent. On the saved candidate it reports zero
human/tub triangle overlaps, zero fish/shell overlaps and zero root-anchor
error. I inspected the full 15-sample contact sheet and front, side and rear
stills: the tub now sits within both forearms throughout the sampled gait,
though the open left hand is more visible from three-quarter view. This is my
own visual assessment, not an independent or author review. R4 remains
**PROPOSED** until the
author approves it. The inherited walk's backward lean and toe-first steps
remain separate open animation work.
