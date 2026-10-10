# European mackerel art, round 7 — author review

State: **PROPOSED**. This is a separate visual candidate; no atlas, runtime
asset or game installation changed. It builds on the R6 fisherman carry pose and
unchanged shallow tub. The author accepted that tub's size as good enough and
asked for European mackerel in it, plus a Market icon and visible Granary stock.

## Source and attribution

Randibu's [3D Model Pack – Mediterranean and River Fish](https://randibu.itch.io/3dfish)
is CC BY 4.0 according to its source page, checked 2026-10-10. The author
downloaded `FIshes_Itchio_2026.zip`, SHA-256
`86CFC02E17E4D3378AE1162B57034D7B8AAFCB3CE5D8F24CCED1DA4EA75D2F2E`.
This round uses only `Scomber_Scombrus/Scomber scrombus.fbx` (SHA-256
`B73FEB6A73F91E3C4ABF66794414E15592F12C369BED76DEEFF19C1E956AFFA5`)
and `Scomber_Scombrus/Scombre_scrombus_textura.png` (SHA-256
`BF0CE2656E8B74B61273946052B68209B0BBFF7E89656CABB31C965191EF276A`).
The fish geometry and hand-painted texture are Randibu's; the tub and stock
container are the mod's own geometry. Preserve this credit with distributions.
The source archive and extracted originals stay out of git.

## What the proposal shows

- Carry: 14 textured mackerel in three staggered layers, each rigidly parented
  to the R6 tub. The fisherman, full-body carry action, hands, tub dimensions,
  clothes and camera are unchanged. Four corner fish in the first draft pierced
  the tub shell; those positions were removed before this proposal.
- Market: two whole mackerel facing opposite directions on a transparent
  48×32 canvas, with a larger inspection render. This is a candidate to replace
  the existing drawn `fish_placeholder.png` when approved and integrated.
- Granary: a small salt-lined open wooden fish tray on a slatted base, rendered
  as a transparent 64×32 tile matching the native `tile_goods` footprint. Low,
  medium and full stock appearances show 2, 4 and 6 fish. The open top makes
  Fish distinguishable at game scale. The actual native stock-display binding
  remains runtime work under N-12.

The installed game's `tile_goods` sprites were inspected read-only: they use
64×32 isometric stock tiles, commonly showing food on a compact wooden base.
There is archaeological evidence for fish storage and salting in jars in a
seventh-century Byzantine warehouse at Caesarea; mackerel remains also occur
in Mediterranean fish-cargo amphorae. The open tray here is a readable game-art
shorthand for salted local stock, not a reconstruction of that warehouse.
See [the published archaeological study](https://www.cambridge.org/core/journals/european-journal-of-archaeology/article/first-evidence-of-trade-in-galilean-salted-fish-on-the-carmel-coast-in-the-early-islamic-period/59429CB331C63A70ADDB240D42869A8F).

## Rebuild and checks

Run from this repo with Blender 4.4 installed, supplying the original archive:

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
$fishPack = Join-Path $env:USERPROFILE 'Downloads\FIshes_Itchio_2026.zip'
& $blender -b art/fishing/review/fisherman_carry_r6_cradle.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r7.py -- carry $fishPack
& $blender -b -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r7.py -- icon $fishPack
& $blender -b -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r7.py -- stock $fishPack
& $blender -b art/fishing/review/fisherman_carry_r7_mackerel.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/audit_mackerel_r7.py
& $blender -b art/fishing/review/fisherman_carry_r7_mackerel.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/render_mackerel_carry_r7_loop.py
py -3.13 art/tools/make_mackerel_carry_r7_gif.py
```

The source script checks the whole-archive SHA-256 before using the FBX and
texture, then packs the texture in each saved `.blend`. The carry audit checks
16 frames spanning the loop: one source mesh, 14 tub-parented fish, packed
texture, and zero fish/tub or fish/fisherman triangle intersections. It does
not prove the existing R6 palm-support fit or the final in-game readability.
All `mackerel_*` review media and `.blend` files are in ignored
`art/fishing/review/` for local inspection. The R6 source and its outputs remain
untouched. After author approval, the fish sprites and UI/stock art can be
promoted by a separate committed install with a receipt and rollback.
