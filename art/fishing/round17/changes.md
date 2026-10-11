# Compact paired Fish racks

State: **PROPOSED for author visual review**. One Fish good still contains
exactly 26 modeled European mackerel, but the broad R16 tray is replaced by
two separate narrow racks. The left rack holds 13 fish and the right rack
holds 13. Fish mesh and scale are unchanged; each fish is turned lengthwise
along its rack. More Fish goods add identical paired racks vertically without
stair-step offsets.

At native sprite pixels, the occupied width is **58 px** for all four stages,
versus **92 px** for R16 (about 37% narrower). The one-unit art is 41 px high
versus R16's 50 px. The four-unit art is 121 px high versus R16's 122 px. The
two sides therefore use a much smaller ground footprint while keeping all
26 fish per unit. These are transparent art dimensions, not measured in-game
building occupancy.

The local comparison `../review/round17/fish_split_vs_native_equal_units.png`
shows the old and new Fish art beside native Bread, Apples, Cheese and Meat
for **equal counts of 1–4 food units**. It includes Firefly sprites, so it
stays ignored and is not distributed. Four Fish-only transparent sprites are
tracked here. The Fish Granary runtime mapping and in-game placement are
still unimplemented; nothing was installed or launched.

Rebuild offline from the locally packed R10 source scene (SHA-256
`AA9F27B3BD733265CAFE7DE489F4BFBB4EB594D7BC3040C9B09C64FAA662A66B`):

```powershell
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b art/fishing/review/mackerel_r10_granary.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r17_split.py
py -3.13 art/tools/preview_fish_granary_context_r17.py --game '<installed SHCDE directory>'
```

The ignored source `.blend` and 3D-generated review `.blend` remain local.
Source mackerel: Randibu's CC BY 4.0 fish pack, credited in `CREDITS.md`.
