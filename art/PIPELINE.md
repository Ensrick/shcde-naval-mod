# Naval placeholder sprite pipeline

PLACEHOLDER art only: low-poly Blender primitives, flat colours, made from scratch. No stock DE art and no
Firefly assets. Renders go to `art/out/` (git-ignored); the installer copies
reviewed packed atlases into the game.

The Fishing Wharf's previous Iolla hull is rejected. Quaternius crew (CC0) and
fish work remain. See `art/fishing/SOURCES.md` and
`art/fishing/BOAT_SOURCE_SEARCH_2026-10-14.md`; fishing-boat render/packing
is paused until the new hull passes author review.

## Run

```
pwsh art/render_all.ps1                     # all 5 assets: Blender hidden, -t 2, BelowNormal, then finish
pwsh art/render_all.ps1 -Assets bld_dock    # one asset
pwsh art/render_all.ps1 -FinishOnly         # re-finish / re-sheet existing raw renders
```

| File | Role |
|---|---|
| `sprite_config.json` | camera, scale, render, light, shadow, mask values; per-asset canvas, pivot, footprint |
| `tools/rig.py` | sprite camera, Cycles settings, hoplite-b lights (mirrors the byzantine `render_sprites.py`) |
| `tools/kit.py` | boxes, cylinders, rods, lofted hulls, sails, flat materials |
| `models/ships.py` | dromon, dhow (qarib), cog; bob / oar loop pose |
| `models/buildings.py` | dock, one-slot shipyard candidate, fisherman's hut |
| `tools/render_assets.py` | Blender entry: builds the scene per asset, renders beauty + team pass, writes shadow geometry |
| `tools/finish_sprites.py` | system Python: shadow composite, `_m` masks, contact sheets, `out/REVIEW.png` |

## Camera and scale (mirrored, measured values)

Source: `shcde-byzantine-mod/art/hoplite/sprites/sprite_config.json` and `render_sprites.py` `Camera`,
`setup_render`, `setup_lights` (read only, values copied), as used by
`runtime/preview/tools/render_unit_sprites.py`.

| Value | Byzantine unit pipeline | Naval placeholders |
|---|---|---|
| Projection | orthographic, 30.0 deg down, looking from -Y (no azimuth) | same |
| Scale | 57.37 px per metre (Pikeman helmet 84-85 px) | same |
| Atlas | 64 pixels per unit | same |
| Ortho scale | max(canvas) / 57.37 m (384 px canvas: 6.693 m) | 512 px canvas: 8.925 m; 384 px: 6.693 m |
| Camera distance | 30 m, clip 0.1-60 m | same |
| Ground point | (0, 0, -0.004), on a whole pixel (asserted) | same, asserted per asset |
| Canvas / pivot (bottom-left) | 384 x 384, pivot (192, 144) | ships 512 x 448 pivot (256, 128); dock 512 x 512 (256, 176); hut 384 x 384 (192, 128) |
| Facings | 8, turntable z = (3 - facing) x 45 deg | same; bow along -Y at rest |
| Facing order | 0 right-back, 1 right, 2 right-front, 3 front, 4 left-front, 5 left, 6 left-back, 7 back (CARRIER_FIRE_THROWER.md:43-45) | same |
| Render | Cycles CPU, 64 samples, no denoise, filter 0.75, Standard view, 2 threads, transparent film | same but 32 samples (placeholder) |
| Lights | hoplite-b: key disk 1.6 m, 380 W at target + (-4.6, -2.6, 4.8); fill disk 4 m, 220 W at + (-0.4, -5.0, 1.4); target (0, 0, 1); world 0.3 grey x 0.40 | same |
| Shadow | posed meshes sheared to (x + 0.035 z, y - 0.09 z), union at 3x, Lanczos down, black alpha 149 | same (heights measured from ground_z) |
| Mask | R = team, G = clamp(round(189.84 + 2.23457 (row - pivot row)), 0, 255), B = 0, A = colour A | same; G on ships/buildings is [unverified]: the cutaway ramp was measured on units |
| Team region | grey at neutral albedo 0.70, the shader multiplies by team colour | same: materials named `team*` |

## Tiles

One map tile = a 64 x 32 px diamond at 64 PPU (Serpens66 CastlePlanner `BlueprintRenderer.cs:619-653`, the
tile marker sprite; it matches the 30 deg camera, since H / W = sin(30 deg)). At 57.37 px/m that is a tile
side of 64 / (57.37 x sqrt 2) = **0.789 m**, tile axes at +-45 deg to world X. An N x M footprint is an
N*32 + M*32 px wide diamond on screen. Buildings are modelled in footprint axes and turned 45 deg.
[unverified]: whether the game anchors building sprites at the footprint centre; ours are pivoted there.

## Size class picked

- **Ships: 3 x 6 tiles = 2.37 m beam (incl. oars) x 4.73 m long.** A unit is 1.75 m (87 px), so the hull is
  about 2.7 unit-heights long: side-on it is ~270 px, three times a Pikeman sprite, and the deck holds about
  2 abreast x 5 along = 10 standing troops at sprite scale, a reasonable boarding cap for the first milestone.
  Masts reach ~4.2 m (about 210 px), so ships read taller than most economy buildings, as ships should.
  If the author wants bigger boarding parties, 4 x 8 (3.2 x 6.3 m) is the next step; only the models scale.
- **Dock: 6 x 6**, seaward half = 3 tile rows on the lower-right edge (footprint local y < 0). Quay slab, shed,
  crane and flag on land; pier and berth deck over water, piles cut at the waterline.
- **Shipyard art candidate: 6 x 6**, open-front workshop, hull ribs, hoist and seaward launch slip. This is a
  visual proposal only. Its half-water image footprint is not yet reconciled with the proposed 7 x 7 all-land
  native Dock placement in `runtime/src/ShipyardPlan.cs`; do not install the art until the carrier is chosen.
- **Fisherman's hut: 4 x 4**, all land, meant to sit on the shore with its lower-right edge on the water
  (the beached boat and nets face that edge). Whether it must be coastal is the design's call.

## Water

A holdout plane at z = 0 makes everything below the waterline transparent (hull bottoms, oar blades, piles),
as the game draws its own water under the sprite. The ship shadow falls on the water plane like on ground.

## Frames

- Ships: `p0_f0-7` idle rest; `p1-4_f0-7` loop: bob 3.5 cm, pitch 1.5 deg, roll 1.2 deg; dromon oars
  sweep +-22 deg and lift 14 deg on the return. 40 frames per ship.
- Buildings: one `idle` frame; the sheet adds terrain, a footprint debug overlay (green land, blue water,
  yellow outline, cyan coastline, magenta pivot), a red-team variant and the mask view.
- Outputs per asset: `out/<asset>/raw/` (beauty, team pass, shadow npz, frames.json),
  `out/<asset>/final/<key>.png` + `<key>_m.png`, `out/<asset>_sheet.png`; `out/REVIEW.png` combines sheets.

## Not done / open

- No atlas packing or carrier slot mapping yet (no ship carrier exists to map to).
- 16 facings not used: the unit pipeline is 8.
- Team regions: dromon whole sail + pennant; dhow sail foot band + pennant; cog sail cross + pennant;
  buildings a small flag. Author's call.
