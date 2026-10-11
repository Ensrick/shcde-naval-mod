# European mackerel catch and Granary stock, round 8

State: **PROPOSED for author visual review**. This preserves the R6 fisherman,
carry animation, arm grip and shallow tub, and the R7 salt-lined tray. The Market
icon remains the R7 proposal. Nothing was installed in the game.

The basket now contains **26** textured European mackerel in six staggered
layers, rising above the rim as a loose catch. The Granary tray shows **5, 11,
or 18** mackerel at low, medium, or full stock. The salt bed remains visible
around the pile. All fish use the same Randibu CC BY 4.0 model and texture
recorded in `../MACKEREL_R7.md` and the repository `CREDITS.md`; retain that
attribution in distributions.

Review media in this folder:

- `carry_threequarter.png` and `carry_topclose.png`: frame 30 of the 61-frame
  carry walk.
- `carry.gif`: the carry walk sampled at 12 frames.
- `granary_preview.png`: enlarged full tray.
- `granary_low_64x32.png`, `granary_mid_64x32.png`, and
  `granary_full_64x32.png`: native-size transparent stock tiles.

## Rebuild and checks

From this repository, with Blender 4.4 and the original user-downloaded
`FIshes_Itchio_2026.zip` in Downloads:

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
$fishPack = Join-Path $env:USERPROFILE 'Downloads\FIshes_Itchio_2026.zip'
$env:MACKEREL_STILLS_ONLY = '1'
& $blender -b art/fishing/review/fisherman_carry_r6_cradle.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r8.py -- carry $fishPack
& $blender -b -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r8.py -- stock $fishPack
& $blender -b art/fishing/review/fisherman_carry_r8_mackerel.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/audit_mackerel_r8.py
& $blender -b art/fishing/review/fisherman_carry_r8_mackerel.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/render_mackerel_carry_r8_loop.py
py -3 art/tools/make_mackerel_carry_r8_gif.py
```

The carry audit samples frames 0 through 60 in steps of four. It confirms
26 fish parented to the tub, one packed source texture, and **zero fish/tub or
fish/fisherman mesh contacts** in those 16 poses. The Granary render fits the
64×32 tile, with alpha bounds x=8..55 and y=4..30. These checks do not replace
author visual review or prove native stock binding. The editable `.blend` files
remain under ignored `art/fishing/review/` on the author's machine.
