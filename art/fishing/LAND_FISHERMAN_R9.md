# Fisherman loose smock, round 9 — review candidate

The fisherman retains the approved Quaternius body, soft hood with fitted dark
hair and beard, warm skin, dark boots, full trousers, twine belt, 61-frame carry
walk and 26-fish tub. This pass changes only the tunic geometry, outer-sleeve
geometry and fabric shader. The upper tunic now hangs more freely between the
fixed shoulders and cinched waist. Its lower section is a little longer and
has a less even, worn edge. The outer sleeves have more room and drape. Brown
roughspun fabric has irregular sun-faded color and coarser fibre relief.

The geometry edits are on existing rigged cloth meshes, so the new shapes
follow the original armature rather than requiring a separate garment rig.
The source scenes and the previous fisherman render are preserved. The stills
and editable packed Blender candidates are in ignored `art/fishing/review/`:
`fisherman_outfit_r9_standing.blend` and `fisherman_outfit_r9_carry.blend`.
Standing front, three-quarter, side, back, and close fabric views plus three
carry frames are rendered there. The R7 standing baseline has matched front
and three-quarter renders for direct before/after comparison. They are an art
review, not a game install.

Build with Blender 4.4, headless, from the repository root:

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
& $blender -b art/fishing/review/fisherman_land_v7.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_outfit_r9.py
& $blender -b art/fishing/review/fisherman_land_v7.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/render_fisherman_outfit_r9_baseline.py
& $blender -b art/fishing/review/fisherman_carry_r8_mackerel.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_outfit_r9.py
& $blender -b art/fishing/review/fisherman_outfit_r9_carry.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/audit_fisherman_carry_cradle_r6.py
& $blender -b art/fishing/review/fisherman_outfit_r9_carry.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/audit_mackerel_r8.py
```

The human/tub audit checked 121 poses at half-frame spacing: zero triangle
overlaps, 2.01 cm minimum rear-rim/tunic gap and 5.1 mm maximum tub-anchor
drift. The fish audit checked 16 frames: all 26 fish remain parented to the tub,
their source texture is packed, and there were no fish/tub or fish/body mesh
contacts. Front, side, and three-quarter renders were inspected for obvious
new cloth clipping. The original R9 trial expanded the upper front too far and
collided with the tub rim at frames 9.5–14.5 and 39.5–45. It was corrected by
preserving the original front-chest clearance while retaining the loose side,
back, sleeves and hem. The source scenes were never overwritten.

This is not yet a proof of game-scale sprite readability or visual acceptance.
The inherited carry gait and strict palm-support concerns remain open.
