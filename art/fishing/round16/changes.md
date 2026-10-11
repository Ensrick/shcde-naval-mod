# Aligned Fish trays beside native Granary foods

State: **PROPOSED for author visual review**. The author rejected R15's
stair-step appearance and asked to see Fish **only beside other food**. R16
places every tray at identical X/Y coordinates; each added 26-fish tray moves
only upward. R15 remains as a rejected review candidate. The installed game
and Fish Market icon were not changed.

The 1/2/3/4-tray renders each hold exactly 26 modeled European mackerel per
tray, representing approximately 1/2/3/4 Fish goods. All four transparent
sprites have the same **92-pixel occupied width and left edge**. Heights are
50/74/98/122 pixels, so increased stock grows upward in one ground footprint.
The generator asserts identical tray X/Y locations and the image audit checks
unchanged widths and left edges to catch a future stair-step regression.

The requested review image is local at
`../review/round16/fish_vs_native_foods_actual.png`. It shows the four Fish
stages alongside native Bread, Apples, Cheese, and Meat at actual sprite
pixels. The comparison remains ignored because it includes Firefly art; no
native sprites are committed or distributed. The native frames are visual
landmarks, **not verified equivalent gameplay food quantities**. There is no
Fish-only presentation image in this round.

The source rendering retains R14's sharper 3D material, 0.20-pixel Cycles
filter, no denoising, and 192 samples. The audit passes counts, margins,
vertical growth, constant width, aligned left edge, and pixel-detail
indicator. This does not establish the correct Granary thresholds, runtime
placement, pivot, or in-game readability. Author review and integration
remain open.

Rebuild offline from the packed R10 source scene (SHA-256
`AA9F27B3BD733265CAFE7DE489F4BFBB4EB594D7BC3040C9B09C64FAA662A66B`):

```powershell
$blender = '<headless Blender 4.4 executable>'
& $blender -b art/fishing/review/mackerel_r10_granary.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r16_aligned.py
py -3.13 art/tools/audit_mackerel_r16_aligned.py
py -3.13 art/tools/preview_fish_granary_context_r16.py --game '<installed SHCDE directory>'
```

The source scene is local/ignored; the generator and four Fish-only
transparent sprite inputs are tracked. Source mackerel: Randibu's CC BY 4.0
fish pack, credited in `CREDITS.md`. No game launch or install.
