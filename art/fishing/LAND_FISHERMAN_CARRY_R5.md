# Fisherman fish-tub carry, round 5 — PROPOSED

The author rejected the R4 silhouette: **“No handles on the basket, he's
cupping with his hands and arms from the bottom. Make it bigger to fit to the
palms and rest against the chest.”** R4 is preserved in commit `71bf8a5` and
its local review scene. R4 had no side handles, but its lower footprint was too
narrow and the vessel read as held away from the body. Its collision audit did
not test palm support or chest proximity.

R5 is a separate candidate from the preserved R3 input. It retains the
handle-free tub, outfit, arm/hand geometry and Quaternius carry action. The
upper width is now about 56.6 cm, the bottom about 40.3 cm; the bottom is
extended 1.2 cm downward while the rim stays clear of the tunic. The center is
closer to the chest. The fish remain attached and were gathered inward to
clear the sides. No finger, wrist, arm or torso pose was deformed.

## Reproduce and review

```powershell
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b art/fishing/review/fisherman_carry_r3_tub.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_carry_cradle_r5.py
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b art/fishing/review/fisherman_carry_r5_cradle.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/audit_fisherman_carry_cradle_r5.py
py -3 art/tools/make_fisherman_carry_cradle_r5.py
```

Editable scene, 15-sample walk GIF, contact sheet, front/side/rear stills and
R4/R5 comparison are in ignored `art/fishing/review/` as
`fisherman_carry_r5_cradle.blend`, `carry_r5_cradle.gif`,
`carry_r5_cradle_contact.png`, `carry_r5_cradle_views.png` and
`carry_r5_vs_r4.png`.

The saved candidate's audit samples 121 frames at half-frame intervals,
checking 1,936 body/tub mesh pairs. It found zero human/tub and fish/shell
triangle overlaps. The root stays within 2.6 mm of the hand midpoint at the
half frames. The lower tub surface stays 1.2–2.0 cm from the arm mesh and the
rear rim 1.2–5.0 cm from the tunic mesh; those are clearances, **not proof of
physical contact**. The latter varies with the unmodified donor walk. The
full rendered loop and three fixed angles were visually self-reviewed; the
bottom now reads as cupped by both arms/hands and the tub is close to the
chest. Author review is still required, and the inherited lean/toe-first gait
remains open. No sprite, worker animation or game install has changed.
