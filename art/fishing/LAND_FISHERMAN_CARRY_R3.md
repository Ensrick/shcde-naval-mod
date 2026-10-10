# Fisherman fish-tub carry, round 3 — PROPOSED

The author requested a wide, shallow bucket of fish that follows both hands
without clipping. This is a new procedural wooden tub (approximately 46 cm
wide, 32 cm front-to-back and 12 cm deep) with an open rim, stave/iron-band
detail, two side handles and five silver-grey fish. It is separate from the
rejected wicker basket. The current fisherman outfit, baked Quaternius UAL2
`Walk_Carry_Loop` retarget and R2 floor correction are preserved.

The tub is parented to `Fisherman_CC0_Rig`; its complete 61-frame local
transform is derived from the two hand-tail anchors. The small donor hand-span
variation (0.396–0.412 m) is absorbed by a 4% width change over the loop.
This keeps the handles aligned with the moving hands. The fish and every tub
part are children of the same tub root and therefore move together.

The candidate is `art/fishing/review/fisherman_carry_r3_tub.blend`. Review
media are `carry_r3_tub.gif` (15 samples across the two-second loop),
`carry_r3_tub_contact.png`, and `carry_r3_tub_views.png` (front, side, rear at
frame 30), all in the same ignored review directory. The build and audit are
reproducible headlessly:

```powershell
& $BlenderExe -b art/fishing/review/fisherman_carry_r2_grounded.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/preview_fisherman_carry_tub_r3.py
& $BlenderExe -b art/fishing/review/fisherman_carry_r3_tub.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/audit_fisherman_carry_tub_r3.py
py -3 art/tools/make_fisherman_carry_tub_r3.py
```

The Blender BVH audit compares eight tub/handle meshes against four actual
fisherman meshes over all 61 integer frames (1,952 pairs). It also checks
the fish meshes against the tub shell, checks fish parenting and measures
the hand-midpoint anchor. The final report is
`art/fishing/review/carry_r3_tub_audit.json`. Zero detected triangle
intersections is necessary but not proof that a carrying pose reads naturally;
the rendered views must also be judged. This is a **3D review candidate**.
The donor's toe-first steps and backward lean remain. It has not become a
sprite, worker animation or installed game asset.
