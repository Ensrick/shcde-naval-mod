# Fish Granary stock: four low-profile visual fill tiers

State: **PROPOSED for author visual review**. The author rejected the R12
vertical rack as “stacked too high and barely discernable” and requested
rows of food quantities compared with all vanilla food types. R12 remains a
reproducible historical candidate; none of its files or the installed Market
icon were replaced. This round builds on commit `ab98640` and the packed R10
source `.blend` (SHA-256
`AA9F27B3BD733265CAFE7DE489F4BFBB4EB594D7BC3040C9B09C64FAA662A66B`).

The new Fish sequence shows **8, 16, and 26 modeled mackerel** on the same
salt-lined tray, followed by **two complete 26-fish trays beside one another
on the ground**. All four render at the same world pixel density and share
the R12 0.45-pixel Cycles filter. The first three occupy 70×38 native pixels;
the two-tray row occupies 136×38, so more stock grows outward without
building a tall rack. Each level has a close Cycles render and the native
size PNG. `fish_ground_rows_r13.png` shows all four without native artwork.
Fish geometry, texture, salt bed, lighting and camera angle remain unchanged.

The local comparison `../review/round13/fish_vs_native_food_tiers_2x.png`
puts the candidate beside the installed game's Bread, Apples, Cheese and
Meat. Native `anim_goods` frames are sampled at four visual tiers: Bread
1/11/22/32, Apples 153/155/157/160, Cheese 161/166/171/176, and Meat
177/182/187/192. These are **visual fill comparisons**, not a claim that
the rows represent equal in-game stock counts. The Fish numbers are visible
model fish, not the gameplay good quantity. The full native comparison and
extracted Firefly sprites stay local/ignored; no native art is checked into
the mod and the comparison is not a game screenshot.

The first diagnostic inspection compared RGBA image bounding boxes, which
only reflected the tray's unchanged alpha silhouette and falsely suggested
that the old low and mid fills were identical. A corrected RGB pixel check
showed the R10 fills differ at 637/621 pixels. In this round the 8-to-16 and
16-to-26 changes each affect 325/322 pixels above a 20-level RGB difference
threshold. The selected flat-row sprites pass alpha-clipping and same-height
checks. Two local probes were evaluated but not adopted: turning fish onto
their sides made them protrude, while darkening the nearly hidden salt bed
did not materially improve game-size readability. They remain under the
ignored `../review/round13/` folder.

Rebuild from the repository root without launching the game:

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
& $blender -b art/fishing/review/mackerel_r10_granary.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r13_rows.py
py -3.13 art/tools/audit_mackerel_r13_rows.py
py -3.13 art/tools/preview_fish_granary_context_r13.py --game '<your installed SHCDE directory>'
```

Source fish: Randibu's CC BY 4.0 European mackerel; retain the attribution
in `CREDITS.md` and `../MACKEREL_R7.md`. The editable R13 `.blend` and native
comparison stay ignored on the author's machine. This is art review only:
native Granary world placement, stock thresholds, and author in-game
acceptance remain open. No game files changed.
