# Fisherman heavy visible wear, round 12

**State: PROPOSED for author review.** R11 at commit `2af0dbc` established
the flax-blond rope and fine linen. The author found that material visible only
at first-person scale and requested big, heavy wear on the pants, tunic, hat
and whole outfit. R12 layers four separately generated macro albedo textures
and their registered height maps onto the tunic and both sleeve layers,
trousers, cloth hood and leather boots. The color patches were not painted onto
sprites; they are on the 3D model's material nodes. Skin, hair, rope, geometry,
rig, animation, fish tub and fish are unchanged.

`fisherman_r12/game_scale_compare.png` places the R11 render on the left and
R12 on the right, both reduced to 160×160; each figure is roughly 75 px high.
The broad faded and scuffed areas remain visible at that size. Full standing
front, three-quarter, side and back views, a torso close-up and a carry frame
are beside it. The source AI PNGs and resulting 1024² albedo and height maps
are in `materials/`. The exact four built-in imagegen prompts are in
`fisherman_r12/prompts.md`; no third-party reference images were used.

Rebuild with Python (Pillow and NumPy) and Blender 4.4 headlessly:

```powershell
py -3 art/tools/make_fisherman_heavy_wear_r12_maps.py
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
& $blender -b art/fishing/review/fisherman_linen_r11_standing.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_heavy_wear_r12.py
& $blender -b art/fishing/review/fisherman_linen_r11_carry.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_heavy_wear_r12.py
& $blender -b art/fishing/review/fisherman_heavy_wear_r12_carry.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/audit_fisherman_carry_cradle_r6.py
& $blender -b art/fishing/review/fisherman_heavy_wear_r12_carry.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/audit_mackerel_r8.py
```

The generated material is projected across each garment's own bounding box
to keep its broad marks visible instead of shrinking them into the original
shared UV atlas. The same material's height map is packed into both R12
Blender scenes. Eight images are packed; the original R11 scenes stay intact.
The 121 half-frame human/tub audit found zero triangle overlaps and 2.01 cm
minimum rear-rim clearance. The 16-frame audit found all 26 fish parented to
the tub with no fish/shell or fish/body contacts. The inherited gait and
strict palm-support concerns remain open. No sprites or game files installed.
