# Land fisherman outfit, round 2 — PROPOSED

This is a visual review draft. It is not an installed land worker or a finished
animation. It builds on the round-1 Quaternius peasant scene without replacing
that scene or the rig.

Changes: dark-brown fibre-grain hat; subtle roughspun variation in the tunic;
short visible Quaternius-derived hair; a close-cropped beard blended into the
original face material; removal of separate sleeve plates and bright shoulder
studs. The original trouser and boot geometry remains. The locally available
Quaternius Peasant and Ranger outfits both use tall boots. A trial that cut
the Peasant boot shafts into low shoes exposed lace slots and looked broken,
so it was rejected; it is not part of this review.

Build and render in headless Blender 4.4 after producing round 1:

```powershell
& $BlenderExe -b art/fishing/review/fisherman_land_v1.blend -t 2 --python art/tools/preview_fisherman_land_v2.py
```

The script writes four views and an editable `fisherman_land_v2.blend` in the
ignored `art/fishing/review/` directory. The mesh island and beard UV locations
are asserted or named in the script so a future outfit/face change cannot
silently reuse the same cuts. The beard is material-based and follows the
original face animation. The hair is a fitted, weighted copy of the original
Quaternius head surface. The hat remains attached to the Head bone.

Review gates before sprites: approve the appearance; test the beard and hair
through a walking clip; select or model a better working shoe if desired;
then render and inspect all facings at native sprite size. No game install is
part of this art review.
