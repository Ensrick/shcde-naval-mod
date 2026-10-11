# Fish Granary stock: larger, sharper, and stacked

State: **PROPOSED for author visual review**. The author said, “We need some
sharpening and clarity, ours is very blurry the way you scaled it. It's also a
bit small. You need it bigger and I want to see what it's like stacked.”
This round preserves the R10 26-fish tray and the installed R7 Market icon.
It makes a new candidate by rendering directly from the packed R10 Blender
scene at a larger native pixel size; none of these images are upscaled R10
PNGs. The fish still come from Randibu's CC BY 4.0 European mackerel model,
credited in `CREDITS.md` and `../MACKEREL_R7.md`.

The full tray's opaque width increases from 48 to **70 native pixels**.
Blender Cycles' active pixel filter was narrowed from 1.5 to **0.45 px**.
On matched 96×64 renders, the interior edge-energy check rises from 8.08 to
12.02 while retaining transparent edges. This is a measured sharpness gain,
not proof of in-game readability. The `single_soft` tile is retained for
before/after comparison. There is no secondary enlargement or painted detail.

The `single`, `double`, and `triple` PNGs show **one, two, or three complete
26-fish trays**, separated by narrow wooden corner posts. Their occupied
widths are 70/70/70 px and occupied heights 38/60/82 px. They are a visual
stock-stage proposal; Fish stock thresholds and the native Granary world-pile
route are not implemented. `fish_stock_stages_r12.png` presents the stages on
neutral ground, and `triple_close_192x272.png` is a higher-detail Cycles view.
The local native-food comparison is
`../review/round12/fish_granary_context_r12_2x.png`. It reads Firefly sprites
from the installed game only when built and stays ignored; it is a mockup,
not an in-game screenshot. No proprietary native art is in this round.

The first R12 draft changed image height without compensating for Blender's
portrait orthographic scale, clipping the three-tray image at both side
edges. That failed render and log remain in ignored
`../review/round12/diagnostic_badscale/`. The corrected generator fixes the
horizontal world span across the three aspect ratios; the image-bounds gate
now passes. The packed R10 source used for this round had SHA-256
`AA9F27B3BD733265CAFE7DE489F4BFBB4EB594D7BC3040C9B09C64FAA662A66B`.

Rebuild without launching the game, from the repository root:

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
& $blender -b art/fishing/review/mackerel_r10_granary.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r12_stack.py
py -3.13 art/tools/audit_mackerel_r12_stack.py
py -3.13 art/tools/preview_fish_granary_context_r12.py --game '<your installed SHCDE directory>'
```

The audit passed: 26 fish per tray in the Blender generator, four supports
per added stage, larger occupied width, increasing stage heights, matched
stage pixel density, sharper interior detail, and no alpha clipping. The
source R10 `.blend` is local/ignored because it contains the licensed source
model and texture. No game files were changed; author visual review and
runtime Granary pile integration remain open.
