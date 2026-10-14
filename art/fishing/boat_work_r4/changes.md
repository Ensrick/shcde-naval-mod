# Fishing boat scale R4 — PROPOSED for author review

The author rejected the R3 boat at 9.14 × 2.56 m as still too small and asked
for a **realistic boat-to-fisherman proportion**. R4 targets 13.95 m length and
4.56 m beam, with the two fishermen kept at their original human scale.

The proportion reference is **La Balear**, a 1924 Mediterranean net-fishing
llaüt documented by the Museu Marítim de Mallorca at exactly 13.95 × 4.56 m:
<https://museumaritim.conselldemallorca.es/en/-/san-miguel-un-llaut-gran-de-1899>.
The Museu Marítim de Barcelona notes that a surviving 14th-century Mediterranean
coastal vessel resembles later traditional boats:
<https://www.mmb.cat/en/exhibitions/les-sorres-x/>. These sources support a
**visual size analogue**, not a claim that La Balear or the source Iolla model
is an exact Byzantine design. The source Iolla silhouette, cabin and rig remain
to be judged separately.

The R2 source mesh and 26 deck boards are enlarged from their measured bounds
in world space about the waterline. Beam scales 2.582×, length 2.213× and
height 1.30×. Both R12 fisherman meshes and the R2 65-frame cast action remain
unchanged. Their rig origins move to the new deck height; the caster moves near
the bow so his unchanged action releases a net beyond it. This avoids making
the crew appear smaller by changing the camera or scaling their models.

`before_r3_port_00.png` and `port_00.png` use identical camera, lighting, zoom
and output resolution for a direct comparison. `port_24.png`, `port_52.png`,
`bow_24.png`, and `stern_24.png` show the fit and cast from multiple views.
The 513-sample positional audit finds the same 0.17 cm maximum cord/hand gap,
4.26 cm cord/net gap, and at least 1.075 m between the net centre and the bow
at checked release/settle frames. It verifies foot-bone height against the deck,
not complete shoe/board triangle contact. Visual inspection shows both men on
the enlarged working deck, but the crew and net actions still need author review.

State: **3D PROPOSED only**. The installed sprite, movement footprint, dock and
fish-worker logic have not changed. At nearly 14 m, this hull would require a
new fixed-scale sprite canvas and a deliberate berth/path-footprint design;
the current 3 × 6 tile art footprint is insufficient. More crew, their distinct
roles, sail-furling, net hauling and final fishing cycle remain separate work.

Headless reproduction with Blender 4.4, from the preserved local R2 blend:

```powershell
blender -b art/fishing/review/fishing_boat_work_r2.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/fit_fishing_boat_r4.py
blender -b art/fishing/review/fishing_boat_work_r3.blend -t 4 --factory-startup --python-exit-code 3 --python art/tools/render_fishing_boat_r3_in_r4_camera.py
blender -b art/fishing/review/fishing_boat_work_r4.blend -t 2 --factory-startup --python-exit-code 3 --python art/tools/audit_fishing_boat_fit_r4.py
```

Model credit remains Iolla by Satellitm (CC BY 4.0); the fisherman and source
motion remain Quaternius (CC0). See `../SOURCES.md` and root `CREDITS.md`.
