# European mackerel Granary stock, round 9

State: **PROPOSED for author visual review**. The author corrected the full
quantity to **26 fish on the tray and 26 in the tub**. This round changes only
the Granary stock art. The R8 tub, fisherman, walk, Market icon, tray geometry,
salt bed, camera and materials remain unchanged. Nothing was installed in-game.

The full tray has 26 textured European mackerel in seven staggered layers.
Low and medium stock variants now show 8 and 17 fish. The fish source remains
Randibu's CC BY 4.0 European mackerel; see `../MACKEREL_R7.md` and the
repository `CREDITS.md` for source hashes and attribution.

Review media: `granary_preview.png` is an enlarged full tray; the low, mid and
full PNGs are transparent 64×32 stock tiles. The unchanged 26-fish carried tub
and animation are in `../round8/`.

## Rebuild and checks

First rebuild the R8 stock scene as described in `../round8/changes.md`, then:

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
& $blender -b art/fishing/review/mackerel_r8_granary_stack.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r9_stock.py
& $blender -b art/fishing/review/mackerel_r9_granary.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/audit_mackerel_r9_stock.py
```

The saved scene contains exactly 26 fish sharing one packed textured mesh;
the eight additions have zero triangle contacts with the four wooden tray
rails. All three stock tiles have alpha bounds x=8..55 and y=4..30 within
64×32. Low-to-mid and mid-to-full differ at 478 and 440 pixels respectively.
These checks do not prove in-game readability or native stock binding. The
editable `.blend` remains under ignored `art/fishing/review/` on the author's
machine.
