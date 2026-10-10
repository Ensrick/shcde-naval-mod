# Land fisherman hair fit, round 5 — PROPOSED

The author asked to keep the hair from clipping through the hood. Round 4's
front-bang mask fixed the front view, but an evaluated mesh collision audit
still found 292 hair/hood triangle-overlap pairs around the sides and nape.
A trial that simply hid more hair removed its roots in visible chunks and was
rejected after close front, side and back renders.

Round 5 preserves the 3,080-vertex Quaternius `Hair_Long` mesh, its weights,
materials and the existing front-bang mask. It gently moves the upper side and
rear hair inward beneath the cloth, blending back to the unchanged lower
locks. The bounded fit moves 514 vertices, at most 0.03444 m. The evaluated
collision audit reports **zero hair/hood triangle overlaps** in the standing
pose and in five Head-bone test poses (yaw ±20°, pitch ±12°, and one combined
tilt/turn). Close front, side and back renders were visually inspected; the
hair hangs continuously from under the hood without the torn-looking roots
caused by the rejected extra mask.

Rebuild from round 4 with headless Blender 4.4:

```powershell
& $BlenderExe -b art/fishing/review/fisherman_land_v4.blend -t 2 --python art/tools/preview_fisherman_land_v5.py
```

The editable packed `fisherman_land_v5.blend` and full/close views are under
ignored `art/fishing/review/`. The scene contains no imported animation
actions, so this is a fitted-model and rigid head-motion check, not walk-cycle
approval. Eight-direction sprite rendering, walking and game installation
remain separate work after the author reviews this 3D look.
