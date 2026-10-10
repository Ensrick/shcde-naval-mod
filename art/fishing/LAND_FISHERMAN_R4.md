# Land fisherman hood fit, round 4 — PROPOSED

The author requested that the round-3 hood fit the head more closely. This
revision starts from the texture-packed `fisherman_land_v3.blend` and changes
only the hood profile, its sewn seam paths, and visibility of hair concealed
beneath its front edge. The underlying Quaternius head, donor `Hair_Long` mesh,
beard, rig, tunic, trousers, and boots remain unchanged.

Measured in the round-3 review pose, the visible head/hair is centered near
`x=-0.03 m`, while the hood was centered near `x=-0.01 m`. Round 4 centers the
hood on the head, narrows its side and rear clearance, and lowers its crown
from `z=1.844 m` to `z=1.827 m`. A non-destructive Mask modifier hides 921
upper-front hair vertices which intersected the cloth; 2,159 donor vertices
remain in the mask's visible group. The donor mesh and skinning are retained.

Run headlessly from the repository root after round 3:

```powershell
& $BlenderExe -b art/fishing/review/fisherman_land_v3.blend -t 2 --python art/tools/preview_fisherman_land_v4.py
```

Four full-body views, two face closeups, and an editable texture-packed
`fisherman_land_v4.blend` are saved under ignored `art/fishing/review/`. The
front and side closeups were inspected for hair/cloth penetration. This is
appearance review only; the walk, eight sprite facings, and native-worker
installation still need separate verification after the author's approval.
