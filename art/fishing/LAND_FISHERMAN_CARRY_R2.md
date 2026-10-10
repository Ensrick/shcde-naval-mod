# Fisherman carry preview, round 2 — PROPOSED

The author rejected the procedural basket: it clipped the hands and did not
fit this animation. Round 2 removes it entirely. Both the donor clip and the
round-7 fisherman outfit remain unchanged. The raw no-basket GIF is
`art/fishing/review/carry_r2_no_basket.gif`.

The original retarget penetrated the review ground: across all 61 frames,
the lowest evaluated boot vertex was 4.9–7.1 cm below the ground top during
contact (some lifted-foot frames were above it). The separate grounded
candidate adjusts only the rig's global vertical datum per frame, keeping
the lowest boot vertex 3 mm above the review ground. The 15-frame, two-second
review GIF is `art/fishing/review/carry_r2_grounded.gif`; its complete action
is `art/fishing/review/fisherman_carry_r2_grounded.blend`. The raw R1 scene is
preserved.

This fixes visible floor penetration in the review scene, but it is **not a
finished carrying walk**. The donor motion still has toe-first footfalls,
noticeable backward lean and cupped hands that expect a load. Floor clearance
alone does not prove natural foot contact, planted-foot stability or useful
fisherman cargo. The 15-frame contact sheet was inspected; no game or sprite
export was changed. Author review is pending.

Rebuild headlessly from the repository root after the R1 raw scene exists:

```powershell
& $BlenderExe -b art/fishing/review/fisherman_carry_r1_raw.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_carry_no_basket_r2.py
$env:FISHERMAN_CARRY_CONTACT_FIX = '1'
& $BlenderExe -b art/fishing/review/fisherman_carry_r1_raw.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_carry_no_basket_r2.py
Remove-Item Env:FISHERMAN_CARRY_CONTACT_FIX
py -3 art/tools/make_fisherman_carry_no_basket_r2.py
```
