# Fisherman carrying-walk audition, round 1 — PROPOSED source test

The author asked to see the available heavy-carry motion on the current
fisherman. This test uses Quaternius's CC0 `Walk_Carry_Loop` from the local
`UAL2_Standard.glb` (SHA-256
`8cee20ab1bc55130092447e810e26df22dd2803eccc54f52137a7d54d7ab88a8`).
The source has 61 samples at 30 fps (2 seconds). Its complete body action is
retargeted against the fisherman's actual 65-bone rest rig, starting from the
round-7 outfit scene. No outfit mesh or source clip is edited.

A procedural oval wicker basket makes the two-handed pose legible. Its root
follows the midpoint of the two wrist joints with a fixed forward offset;
the shell, weave and side grips remain rigid. This is a review prop, not a
finished Fish basket. Across the 61 samples, wrist separation ranges from
0.441 to 0.456 m; the crude wrist-origin-to-grip proxy reaches 0.057 m on the
left and 0.062 m on the right. It does not measure palm or finger contact.

The 15-frame, two-second three-quarter GIF is
`art/fishing/review/fisherman_carry_basket_r1.gif`. The full 61-frame action
and basket are saved in `fisherman_carry_r1_basket.blend` in that ignored
review directory. The saved review scene omits the unused imported donor rig,
meshes and 43 actions; it reopens with the 65-bone fisherman and the baked
carry action at about 19.4 MB. The complete contact sheet was inspected. The motion reads
as springy, with frequent toe-first steps and a backward torso lean; it does
not yet communicate a heavy basket convincingly. Foot contact, true grip and
walking with the round-7 tunic remain unsolved. This audition is **not**
3D-APPROVED, FINAL, rendered to sprites or installed.

Rebuild headlessly from the repository root, using Blender 4.4 and Pillow:

```powershell
& $BlenderExe -b art/fishing/review/fisherman_land_v7.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_carry_retarget_r1.py
& $BlenderExe -b art/fishing/review/fisherman_carry_r1_raw.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_carry_basket_r1.py
py -3 art/tools/make_fisherman_carry_gif.py
```

Set `FISHERMAN_CARRY_SKIP_RENDER=1` when rebuilding only the saved scenes;
the scripts still retarget and fit the basket, but leave existing preview
frames untouched.
