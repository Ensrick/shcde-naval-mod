# Shipyard visual round 1 — PROPOSED

Original procedural Blender mesh in `art/models/buildings.py:build_shipyard`:
open-front plaster/stone workshop with an unfinished hull, roofed timber yard,
hoist, stock timber and a narrow launch slip. It is a visual candidate only.
The contact sheet was rendered headlessly at 16 Cycles samples with
`pwsh art/render_all.ps1 -Assets bld_shipyard -Samples 16`; no clipping was
reported. Camera, scale, lighting and mask follow `art/sprite_config.json`.

The pictured 6 x 6 half-water footprint conflicts with the conservative 7 x 7
all-land native-placement candidate. Its final dimensions, orientation art and
collision stay open until the building carrier has been chosen and tested.
