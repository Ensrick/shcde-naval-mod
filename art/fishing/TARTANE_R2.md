# Tartane R2: furled fishing rig (PROPOSED, 2026-10-15)

The author liked the R1 hull silhouette and five-crew scale; the exact scope of
that approval is in [APPROVALS.md](APPROVALS.md). R2 tests a **fishing pose** on
that same hull. It changes no vertices in the supplied hull (`coque`) or deck
(`pont`), nor the 0.67 boat scale or the five crew positions. The actual R12
fisherman is still the first figure; the other four are height/position gauges,
not finished sailors.

![R2 secured fishing rig, three-quarter view](tartane_r2/fishing_furled_three_quarter.png)

![R2 secured fishing rig, side view](tartane_r2/fishing_furled_side.png)

The script hides 142 source meshes while rendering: the later-period high rig,
jib, old sheets/tackle, bowsprit and unsecured anchor lines. It retains 39 source
hull/deck meshes and creates a shorter mast, lowered angled lateen yard, tapered
rolled canvas, seven visible ties, one halyard and two shrouds. Every new line
has a visible endpoint. The source `.blend` remains unchanged; the newly drawn
rig is entirely reproducible from
[`tools/render_tartane_fishing_r2.py`](tools/render_tartane_fishing_r2.py).

At this stage R2 is a pose and silhouette study, **not 3D-APPROVED or installed**.
The sail roll, rope attachments, mast and yard are provisional. Its historical
fit still needs review against the AD 900–1400 reference in
[`BOAT_SOURCE_SEARCH_2026-10-14.md`](BOAT_SOURCE_SEARCH_2026-10-14.md).
Five workers need actual working animation, a net and tubs. A raised travel
sail, eight directions, sprite-size readability, atlas canvas/pivot, a much
larger path footprint and a Wharf sea berth remain open. Do not replace the
installed legacy boat yet.

To regenerate each view with headless Blender 4.4 from the repository root:

```powershell
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b 'art/fishing/assets/fan3d_tartane/tartaneV2.blend' --python 'art/fishing/tools/render_tartane_fishing_r2.py' -- 'art/fishing/tartane_r2/fishing_furled_three_quarter.png' three-quarter
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b 'art/fishing/assets/fan3d_tartane/tartaneV2.blend' --python 'art/fishing/tools/render_tartane_fishing_r2.py' -- 'art/fishing/tartane_r2/fishing_furled_side.png' side
```

Blender logs an unrelated user extension's missing `uvicorn` import, then
completes both renders. The adjacent JSON audits list source keep/hide counts,
mast top and each deck-height ray-cast result.
