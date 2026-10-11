# Fish Granary trays: 26 fish per food unit

State: **PROPOSED for author visual review**. This round supersedes R13's
8/16/26-fish fill stages. The author's correction was: “The fish count stays
26 in every bin, that's 1 unit of fish. Our image still doesn't look sharp
enough. Trays start stacking with each unit of food. 1 tray should be about
1 unit.” R13 remains as historical evidence, but its quantity semantics are
rejected. The installed Fish Market art and game files were not changed.

Each visible tray contains **exactly 26 modeled European mackerel**. The four
images contain 1/2/3/4 whole trays, corresponding approximately to 1/2/3/4
Fish goods (26/52/78/104 modeled fish). Trays stack only two high, supported
by slender wooden posts; a third tray starts a neighboring stack. This keeps
the fish in the lower tray visible and avoids the rejected three-high tower.
The staged stock growth is a visual proposal; the actual Granary thresholds
and world-pile binding have not been implemented or verified.

The one-tray render now occupies **92×50 pixels**, versus R13's 70×38. It is
rendered anew from the packed 3D scene, not enlarged from a small PNG. R14
uses a 0.20-pixel Cycles filter, no denoising, 192 samples, AgX Medium High
Contrast, and moderate fish-material contrast and saturation. The mean opaque
neighbor RGB difference is 30.05 versus 20.05 in the previous native-size
R13 image; these images differ in resolution, so the measurement indicates
more visible pixel detail but does not certify in-game readability. A stronger
unsharp-mask probe was rejected as crunchy. All four outputs have at least
10 transparent pixels of margin, and the generator asserts 26 fish per tray.

`fish_units_on_ground.png` is the four-stage review. The four transparent PNGs
are candidate world sprites. A read-only local comparison against Bread,
Apples, Cheese and Meat is at
`../review/round14/fish_vs_native_foods_actual.png`; because it embeds native
Firefly sprites it is ignored and is not distributed. Native frames in that
comparison are visual landmarks **not proven equal food quantities**. R14's
larger trays may still need footprint/pivot tuning before game integration.

Rebuild offline from the packed R10 source scene (SHA-256
`AA9F27B3BD733265CAFE7DE489F4BFBB4EB594D7BC3040C9B09C64FAA662A66B`):

```powershell
$blender = '<headless Blender 4.4 executable>'
& $blender -b art/fishing/review/mackerel_r10_granary.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r14_units.py
py -3.13 art/tools/audit_mackerel_r14_units.py
py -3.13 art/tools/preview_fish_granary_context_r14.py --game '<installed SHCDE directory>'
```

The R10 `.blend` is a local, packed source under ignored `review/`; R14's
generator and selected review PNGs are tracked. Source mackerel: Randibu's
CC BY 4.0 fish pack, with attribution in `CREDITS.md`. No native game art was
committed, and the game was not launched.
