# Compact vertical Fish stock

State: **PROPOSED for author visual review**. The author rejected R14's
side-by-side growth: “The trays must stack vertically and not take up too
much space.” R14 remains a historical candidate. The installed Market icon
and game files have not changed.

R15 keeps **26 modeled European mackerel in every tray**, with one tray
representing approximately one Fish good. The 1/2/3/4-unit sequence is one
vertical stack of 26/52/78/104 fish. Successive trays rise 0.36 scene units
and shift only 0.05×0.025 units, exposing the fish below without starting a
second ground stack. Slim posts support each added tray. The four opaque
footprints are 92×50, 96×74, 100×98, and 104×121 pixels; the 4-unit stack
is **104 pixels wide rather than R14's 182**, a 43% reduction. All outputs
retain at least 11 pixels of transparent margin. The sharper R14 3D texture,
lighting, and direct Cycles rendering are preserved.

`fish_units_on_ground.png` is the new review sequence. Four transparent PNGs
are candidate Granary world sprites, not installed sprites. The read-only
local comparison at `../review/round15/fish_vs_native_foods_actual.png`
shows the game’s Bread, Apples, Cheese and Meat for scale. Its native frames
are **visual landmarks, not matching gameplay stock counts**; the comparison
stays ignored because it embeds Firefly artwork. No native art is distributed.

The generator asserts 26 fish per tray. The audit passes count, transparent
bounds, increasing vertical height, compact four-tray width, and the source
pixel-detail indicator. It does not prove runtime stock thresholds, sprite
pivot/overlap, or in-game readability. Those remain open pending author
visual review and Granary integration.

Rebuild offline from the packed R10 source scene (SHA-256
`AA9F27B3BD733265CAFE7DE489F4BFBB4EB594D7BC3040C9B09C64FAA662A66B`):

```powershell
$blender = '<headless Blender 4.4 executable>'
& $blender -b art/fishing/review/mackerel_r10_granary.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r15_vertical.py
py -3.13 art/tools/audit_mackerel_r15_vertical.py
py -3.13 art/tools/preview_fish_granary_context_r15.py --game '<installed SHCDE directory>'
```

The packed source scene stays local under ignored `review/`; the render
recipe and selected PNGs are tracked. The mackerel source is Randibu's
CC BY 4.0 fish pack, credited in `CREDITS.md`. No game launch or install.
