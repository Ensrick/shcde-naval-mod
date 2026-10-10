# Land fisherman rope belt and cloth tunic, round 6 — PROPOSED

The author asked for a twine rope belt and a looser, more fabric-like tunic.
This round starts from the fitted round-5 scene. The hood, hair, beard, face,
trousers, boots and source rig are untouched.

The Quaternius body mesh contains eight separate rigid-belt rings, a buckle
island and eight small buckle components. The script identifies and removes
those 1,540 belt vertices by connected-component size, then creates a
three-strand, rough twine loop at the same waist line with a small front knot
and two hanging ends. The rope objects follow the `spine_01` bone. The three
original tunic tabs remain because deleting them exposes dark openings in the
source garment; their finish is changed to matte brown cloth.

The two continuous tunic shells are expanded above and below the cinched
waist, with gentle broad folds. Only their torso/hem regions move; the collar,
shoulder mounts and arm joints are held. The material keeps its original
texture but uses a deeper brown, fine irregular fibre relief and high
roughness. The script prints the number and maximum movement of edited tunic
vertices. Close front and side renders inspect the rope and hem, with a
four-view full-body turnaround for overall proportions.

Run headlessly from the repository root:

```powershell
& $BlenderExe -b art/fishing/review/fisherman_land_v5.blend -t 2 --python art/tools/preview_fisherman_land_v6.py
```

An editable packed `fisherman_land_v6.blend` and stills are saved under the
ignored `art/fishing/review/` directory. This is a proposed 3D appearance
change. The scene has no imported walk/basket action; rope clearance during
those motions and game sprite rendering remain to be checked after review.
