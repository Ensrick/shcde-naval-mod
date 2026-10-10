# Land fisherman outfit, round 3 — PROPOSED

This visual draft follows the author's supplied photograph of a hooded
fisherman. It uses that photograph as a look reference only; no pixels or
geometry from it are distributed. The source is the local round-2 Quaternius
fisherman, with the original `Hair_Beard` and `Hair_Long` donor meshes.

Changes in this round: warmer tan face and exposed arms; darker hair and
beard; a weathered brown smock treatment on the existing peasant tunic; a
soft, dark charcoal-blue cloth cap/hood without a brim; fuller trouser volume;
and darker intact boots. The hood is an original mesh attached to the Head
bone. The trousers retain the source weight groups and animation rig. The
script logs the number of moved trouser vertices and the largest displacement.

Build and render with headless Blender 4.4 after round 2:

```powershell
& $BlenderExe -b art/fishing/review/fisherman_land_v2.blend -t 2 --python art/tools/preview_fisherman_land_v3.py
```

Four stills and a texture-packed editable `fisherman_land_v3.blend` are saved
under the ignored `art/fishing/review/` directory. This outfit is proposed
for appearance review; it has not replaced native worker art or been installed
in the game. Before sprite production, test the hood/hair through the walk and
check all facings at native sprite scale.
