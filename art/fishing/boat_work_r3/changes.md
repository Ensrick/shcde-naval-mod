# Fishing boat crew-to-hull scale R3 — PROPOSED

The author found the R2 preview boat "so tiny" and asked whether it represented
the size beside an NPC in game. R2 was a 3D scene with both figures and boat at
the same metre scale: its 6.30 m Iolla hull is about 3.6 times a 1.75 m unit's
height. That scene had **not** been through the fixed game sprite pipeline or
installed, so it did not establish the in-game appearance.

This R3 candidate scales the entire source boat mesh and its 26 floorboards
**1.45× horizontally** about the scene origin, leaving deck height unchanged.
Measured mesh bounds increase from 6.304 × 1.766 m to 9.141 × 2.561 m. Both
R12 fishermen, their body geometry, rigs, locations and the R2 full-body cast
action remain untouched. The net's released/settled keys move beyond the new
bow, and its recovery cord is refitted along the same hand motion.

`before_port_24.png` and `larger_port_24.png` use **identical camera, frame,
lighting, resolution and zoom**. `larger_port_00.png`, `larger_port_52.png`,
`larger_bow_24.png` and `larger_stern_24.png` show the revised size and deck from
other phases/angles. The numerical audit samples 513 eighth-frames: maximum
cord/hand gap 0.17 cm, cord/net gap 4.49 cm; the net centre is at least 1.0 m
beyond the boat's bow at the checked release/settle frames. Bone-head foot
height remains above the same floorboards. It does not prove triangle clearance,
hydrodynamics, or game-scale readability.

This is **3D review only**. The installed fishing boat art and movement geometry
are unchanged. The documented ship sprite uses 57.37 px/m on a 512 × 448 canvas
and has a nominal 3 × 6 tile footprint (about 2.37 × 4.73 m). A 9.14 m hull
cannot simply reuse that art/footprint; after visual approval, the sprite canvas,
pivot, berth and collision/path footprint must be reconciled and verified in game.

Rebuild from the preserved R2 local source, with Blender 4.4 headlessly:

```powershell
blender -b art/fishing/review/fishing_boat_work_r2.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/enlarge_fishing_boat_r3.py
blender -b art/fishing/review/fishing_boat_work_r3.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/audit_fishing_boat_scale_r3.py
```

Boat: Iolla by Satellitm, CC BY 4.0. Fishermen and base cast clip: Quaternius,
CC0. Source links and attribution are in `../SOURCES.md` and the root `CREDITS.md`.
