# Land fisherman outfit, round 2 — PROPOSED

This is a visual review draft. It is not an installed land worker or a finished
animation. It builds on the round-1 Quaternius peasant scene without replacing
that scene or the rig.

Changes: dark-brown fibre-grain hat; subtle roughspun variation in the tunic;
Quaternius's original `Hair_Long` and `Hair_Beard` modular meshes, fitted and
Head-weighted on the fisherman; removal of separate sleeve plates and bright
shoulder studs. The rejected procedural scalp copy and face-paint beard are
absent. The original trouser and boot geometry remains. A trial that cut
the Peasant boot shafts into low shoes exposed lace slots and looked broken,
so it was rejected; it is not part of this review.

Build and render in headless Blender 4.4 after producing round 1:

```powershell
& $BlenderExe -b art/fishing/review/fisherman_land_v1.blend -t 2 --python art/tools/preview_fisherman_land_v2.py
```

The script writes four views and an editable, texture-packed
`fisherman_land_v2.blend` in the ignored `art/fishing/review/` directory. It
asserts the original Quaternius donor hashes before importing, then maps each
donor Head rest frame to the fisherman's Head rest frame. Each original beard
and hair vertex is weighted to that bone. The imported strand albedo and normal
maps are retained with a chestnut tint. The hat remains attached to the Head
bone. The donor assets are `Hair_Beard.gltf` and `Hair_Long.gltf` from the
[Universal Base Characters](https://quaternius.com/packs/universalbasecharacters.html)
Standard pack (CC0), copied read-only from the sibling repo's verified source
archive. The eight file hashes in the script match that repo's
`art/varangian/head_variant_candidate/source_manifest.json`.

Review gates before sprites: approve the appearance; test the beard and hair
through a walking clip; select or model a better working shoe if desired;
then render and inspect all facings at native sprite size. No game install is
part of this art review.
