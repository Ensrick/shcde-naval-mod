# Fisherman worn linen and blond rope, round 11

**State: PROPOSED for author review.** This builds on the R10 torn-torso
candidate at commit `235f5b7`. The body, hood, hair, beard, arms, legs, rig,
carry keys, fish tub and 26 fish remain unchanged. Only the body/sleeve fabric
materials and existing three-strand rope colors change. The source R10 scenes
are preserved. Six multi-angle/carry review PNGs are in `fisherman_r11/`;
packed editable R11 Blender scenes are in ignored `review/`.

The material scan was made with the built-in imagegen tool on 2026-10-11. It
uses no third-party photo. The original generated image is
`materials/fisherman_worn_linen_r11_ai_source.png`. The production maps beside
it are a 1024² repeatable albedo, a registered grayscale height map for bump,
and a softened wear/fade map. They were derived deterministically with
`art/tools/make_fisherman_linen_r11_maps.py`; their opposite borders differ by
at most one 8-bit level. The shader tiles the fine weave four times across the
UV space, uses it to vary the original muted dye, and applies subtle bump. The
wear map stays at the broad UV scale. The rope becomes a warm light flax color
while retaining its noise and braided geometry.

Imagegen prompt used for the source scan:

> Use case: stylized-concept. Asset type: tileable albedo texture for a low-poly
> 3D medieval fisherman's tunic in a 2.5D strategy game. Generate ONE square,
> straight-on, completely flat material scan of worn coarse linen cloth. Muted
> earthy medium-brown, slightly varied tan and umber yarns, visibly woven
> irregular flax fibres, sparse gently abraded pale threads, small natural
> discoloration and wear, no large tears or distinct pattern. Uniform scale
> and color across the full frame; texture must repeat seamlessly at all four
> edges. Pure material texture only: no garment, folds, drapery, perspective,
> shadows, directional lighting, objects, symbols, text, or border. Detailed
> enough that the weave remains legible when applied to a small game character.
> Keep it natural and restrained, not grungy or heavily soiled.

Rebuild using Python with Pillow/NumPy and headless Blender 4.4 from the repo
root:

```powershell
py -3 art/tools/make_fisherman_linen_r11_maps.py
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
& $blender -b art/fishing/review/fisherman_torn_torso_r10_standing.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_linen_r11.py
& $blender -b art/fishing/review/fisherman_torn_torso_r10_carry.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_linen_r11.py
& $blender -b art/fishing/review/fisherman_linen_r11_carry.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/audit_fisherman_carry_cradle_r6.py
& $blender -b art/fishing/review/fisherman_linen_r11_carry.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/audit_mackerel_r8.py
```

The maps and their image nodes are packed in both editable Blender scenes. The
human/tub audit sampled 121 half-frame poses and reported zero triangle
overlaps, a 2.01 cm minimum rear-rim gap and 5.09 mm maximum hand-anchor
error. The fish audit sampled 16 frames and found all 26 fish parented to the
tub with no fish/tub or fish/body contacts. The existing gait and strict
palm-support limitations remain open. No sprites or game files were installed.
