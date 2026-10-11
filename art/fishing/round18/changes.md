# Limp Fish piles on the compact paired racks

State: **PROPOSED for author visual review**. R18 keeps R17's two compact
racks and unchanged fish model scale. Each Fish good still has 26 European
mackerel: 13 in the left pile and 13 in the right. Instead of lying in tidy
rows, every fish has its own gently curved body mesh, sagging ends, slight
side roll, and an irregular crossing angle and position. The source texture
and UVs are retained.

The four transparent stock sprites still measure 58 occupied pixels wide,
the same as R17 and much narrower than the original 92-pixel R16 rack. The
local, ignored comparison at
`../review/round18/fish_limp_vs_native_equal_units.png` places R17 and R18
next to native foods at equal counts of 1–4 food units. The larger preview is
`../review/round18/fish_limp_pile_preview_512x416.png`. The comparison
contains Firefly sprites and is never distributed; only the four new Fish
sprites are tracked here.

Rebuild offline, using the locally packed source scenes and Blender 4.4:

```powershell
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b art/fishing/review/mackerel_r10_granary.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r17_split.py
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b art/fishing/review/round17/mackerel_r17_split.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_mackerel_r18_piled.py
py -3.13 art/tools/preview_fish_granary_context_r18.py --game '<installed SHCDE directory>'
```

The generator audits fish counts, mesh scales, rack-side placement, and
resting heights. The world Granary sprite mapping remains unimplemented. No
game was launched or installed. Source fish: Randibu's CC BY 4.0 pack, credited
in `CREDITS.md`.
