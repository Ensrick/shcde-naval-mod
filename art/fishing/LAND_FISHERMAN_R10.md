# Fisherman torn torso, round 10 — review candidate

R10 cuts uneven tears into the existing rigged tunic hem and small nicks into
the hanging front opening. Three short cloth remnants remain attached to the
same weighted torso mesh. A subtle lighter-fibre mask follows the torn border.
The R9 fit, roughspun brown fabric, sleeves, twine belt, hood, trousers, boots,
fish tub and carry motion are preserved. The R9 Blender scenes are unchanged.

Headless Blender 4.4 reproduction from the repository root:

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
& $blender -b art/fishing/review/fisherman_outfit_r9_standing.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_torn_torso_r10.py
& $blender -b art/fishing/review/fisherman_outfit_r9_carry.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_torn_torso_r10.py
& $blender -b art/fishing/review/fisherman_torn_torso_r10_carry.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/audit_fisherman_carry_cradle_r6.py
& $blender -b art/fishing/review/fisherman_torn_torso_r10_carry.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/audit_mackerel_r8.py
```

Packed standing and carry `.blend` files, five standing views and three carry
views are in ignored `art/fishing/review/`. The standing close view is
`fisherman_torn_torso_r10_standing_hem_close.png`. The geometry has 71 new
weighted vertices and retains its UV map. The 121-pose human/tub audit found
zero triangle overlaps, a 2.01 cm minimum rear-rim gap, and 5.09 mm maximum
hand-anchor error. The 16-frame fish audit found no fish/tub or fish/body
contacts. This remains **PROPOSED** for visual review; no sprites or game files
were installed. The inherited gait and strict palm-support issues remain open.
