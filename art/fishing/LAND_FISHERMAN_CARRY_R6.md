# Fisherman fish-tub carry, round 6 — author preview

The author rejected R5 because the tub still looked too small and the hands
cupped empty space. R5 is preserved as a failed visual baseline. The R5 mesh
had no exterior floor and its 40.3 cm lower footprint did not cover either
posed palm. Its collision test could not detect that missing support.

R6 keeps the source fisherman, Quaternius carry walk, tunic, hood and rope
belt. It has a wider shallow wooden tub with **no handles**, a capped exterior
floor and a lower rim that reaches over both hands. The fish and both iron
hoops remain parented to the tub. Only the hand and thumb pose is adjusted;
the donor full-body walk is otherwise preserved. A small wrist adjustment at
the loop boundary prevents a one-frame thumb/shell overlap.

The source scene is the preserved local
`art/fishing/review/fisherman_carry_r3_tub.blend`. Rebuild R6 headlessly:

```powershell
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b art/fishing/review/fisherman_carry_r3_tub.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_carry_cradle_r6.py
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b art/fishing/review/fisherman_carry_r6_cradle.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/audit_fisherman_carry_cradle_r6.py
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b art/fishing/review/fisherman_carry_r6_cradle.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/audit_fisherman_palm_support.py
py -3 art/tools/make_fisherman_carry_cradle_r6.py
```

The saved Blender candidate, front/side close-ups, 15-sample GIF and contact
sheet are in the ignored `art/fishing/review/` directory. The reproducible
geometry and additive pose settings are in `preview_fisherman_carry_cradle_r6.py`.

The 121 half-frame collision audit finds zero human/tub and fish/tub triangle
overlaps and at most 5.1 mm tub-anchor drift from the midpoint between the
two hand bones. The separate contact diagnostic is deliberately **not yet
green**: the floor covers at least about 29% of each hand-group mesh and the
measured lower-floor clearance varies up to about 1.7 cm during the loop;
its stricter 30%/1.2 cm gate still fails. These hand-group vertices include
fingers and thumbs, so the number is a coarse support proxy. The front and
side close renders and full-loop contact sheet are the author review surface.

No sprite or game install was changed. The inherited toe-first/backward-lean
gait and a tighter continuous palm-support fit remain open until the author
reviews this larger visual candidate.
