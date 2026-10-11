# European mackerel Granary stock, round 10

State: **PROPOSED for author visual review**. This round responds to the
request to spread and stack all 26 fish evenly over the rack. Only fish
placement changes. The R8 26-fish carried tub, the R9 wooden tray and salt
bed, the camera, lighting, materials and Market icon remain unchanged.
Nothing was installed in-game.

The tray now holds **8 fish on the bottom, 8 in the middle, and 10 on top**.
Each layer has left/right pairs spread over four or five rows from front to
back, rather than a mound in the centre. Low/mid/full stock tiles show
8/16/26 fish. `granary_preview.png` shows the isometric game angle and
`granary_topdown.png` shows coverage of the full salt bed. The three
`granary_*_64x32.png` files are transparent native-size stock tiles.

## Failed first placement and correction

The first R10 probe mistakenly treated the imported fish's long axis as
world Y. Its top view showed a single stripe instead of surface coverage.
A world-space vertex-bounds check showed an R9 fish spans roughly 0.37 m on
world X and 0.13 m on world Y at its stock rotation. The same audit was RED
on the failed scene: all three layers missed Y coverage, four fish/rail
triangle contacts occurred, and nine fish extended past the rails' inner
edges. The failed top view and audit are retained in `diagnostics/`.

The corrected layout passed that audit: exactly 26 fish, layers 8/8/10;
layer centres reach x=±0.17 and y=±0.18–0.20; **zero** fish/rail contacts
and **zero** fish outside the inner rail edges. All three stock tiles have
alpha bounds x=8..55 and y=4..30 within 64×32. Low-to-mid and mid-to-full
differ at 637 and 621 pixels respectively. These checks do not prove in-game
readability or native Granary binding; author visual review is pending.

## Rebuild

First rebuild the R9 stock scene using `../round9/changes.md`, then run:

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
& $blender -b art/fishing/review/mackerel_r9_granary.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r10_stock.py
& $blender -b art/fishing/review/mackerel_r10_granary.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/audit_mackerel_r10_stock.py
```

The source remains Randibu's CC BY 4.0 European mackerel; preserve the
attribution in the repository `CREDITS.md` and source hashes in
`../MACKEREL_R7.md`. The editable R10 `.blend` remains under ignored
`art/fishing/review/` on the author's machine.
