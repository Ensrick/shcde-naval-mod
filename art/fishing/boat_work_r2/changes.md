# Fishing boat work state and net cast R2 — PROPOSED

The stopped Iolla boat now has two visible fishermen wearing the author's accepted
R12 outfit. The working fisherman casts a net beyond the bow while holding a
recovery cord. A second man stands in the open well; his hauling action is **not
yet animated**. This is a 3D review candidate, not a sprite/game install.

The 6.30 m × 1.77 m source hull, floorboard layout, textures and rigging are
preserved. Three connected sail-cloth surfaces are hidden only in this fishing
state so the working crew can be seen. Actual rolled/furled cloth is still to
make. A warm timber shader is a local audition; N-16's final color and moving
foam remain open. The land fisherman, carried fish tub and installed boat atlas
are unchanged.

The full-body base motion is Quaternius UAL2 `OverhandThrow`, retimed from 33
source frames to 65 frames at 30 fps. R1 exposed a deep crouch over the deck.
R2 blends the **root 70%, pelvis 78%, and legs 70%** toward the same action's
starting stance, while leaving all shoulder, arm, wrist, hand and finger keys
from the donor retarget. The cast net is a separate rope-lattice curve that
spreads from the throwing hand beyond the bow; a rigid recovery cord connects
the hand to the net. The prop is a readable first pass, not simulated cloth or
a finished fishing technique.

Review `net_cast_r1.gif` for the 17-frame motion, `net_cast_keyframes.png` for
the six phases, and `port_24.png`, `bow_24.png`, `stern_24.png` for release from
three angles. The R2 shoe-bone heads stay at 0.272–0.292 m in the six sampled
views; floorboard tops are 0.185 m. The images show no obvious feet through
the boards or overlap between the two crew members. This is visual clearance,
not a triangle-contact audit. The source marker sphere was excluded explicitly.
The 513-sample eighth-frame audit checks the two recovery-cord endpoints:
maximum hand gap 0.17 cm, maximum net gap 5.07 cm between the dense keys;
all sampled shoe-bone heads remain 0.270–0.294 m. All 530 upper-body donor
channels are byte-for-byte unchanged between R1 and R2 action curves.

Rebuild headlessly with Blender 4.4 and Python with Pillow. The source scenes
under `review/` and downloads under `assets/` are local working inputs; see
`LAND_FISHERMAN_R12.md` and `SOURCES.md` to regenerate or reacquire them.

```powershell
blender -b art/fishing/review/fisherman_heavy_wear_r12_standing.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/preview_fishing_boat_work_r1.py
blender -b art/fishing/review/fishing_boat_work_r1.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/refine_fishing_cast_r2.py
$env:FISHING_BOAT_REVIEW_ROUND = 'r2'
blender -b art/fishing/review/fishing_boat_work_r2.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/render_fishing_boat_work_motion_r1.py
py -3 art/tools/package_fishing_boat_work_r1.py
blender -b art/fishing/review/fishing_boat_work_r2.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/audit_fishing_boat_work_r2.py
```

Iolla is by Satellitm under CC BY 4.0; the fisherman and source animation are
Quaternius CC0. See the exact source links, credits and hashes in `SOURCES.md`
and the repository `CREDITS.md`. Include Satellitm attribution and the CC BY
licence link with any distributed renders or game assets.

Next approval gate: author reviews the casting posture, net placement, and
visible crew. Then build a separate hauling action, net/fish recovery, actual
furled cloth, game-scale eight-direction art and the wharf work-state binding.
