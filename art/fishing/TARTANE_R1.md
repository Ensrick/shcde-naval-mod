# Tartane R1: source and five-crew scale audit (PROPOSED, 2026-10-14)

**2026-10-15 review:** the author said “Good, wonderful! I like it.” after
seeing both R1 images. This approves the hull silhouette and five-crew scale as
the working base; see [APPROVALS.md](APPROVALS.md). The vessel as a whole stays
PROPOSED: the images were concept-scale Cycles previews, not several facings in
the game's renderer, and the later-period rig/fishing pose was not accepted.

The author provided `Tartane.zip` after rejecting the Iolla fishing boat. The
source is fan3d's [Tartane](https://blendswap.com/blend/14709), with a bundled
HTML licence naming **CC BY 3.0**. Archive/source hashes and attribution are in
the repo's `CREDITS.md`. The original `.blend` is retained unchanged in ignored
`assets/fan3d_tartane/`; this round does not replace installed art.

## What we verified

- Blender 4.4 opens `tartaneV2.blend` headlessly. The scene has 181 separate
  meshes, 42,552 vertices, and packed wood/canvas/deck/rope textures. It has no
  sailing or fishing action; the listed actions concern camera, text, and a
  door. An unrelated user-installed Blender add-on emitted an `uvicorn` import
  warning during startup, but the audit and Cycles renders completed.
- The source hull object `coque` spans **22.36 x 6.78** Blender units. Its deck
  is separately named `pont`. Scene units are unspecified; treating one unit
  as one metre makes the cabin, crew and mast plausible.
- A **uniform 0.67 scale**, applied only to the boat, produces a **14.98 x 4.54 m**
  hull. Five 1.7018 m crew markers were placed on the deck by ray cast. One is
  the existing R12 fisherman, uniformly scaled to 1.7018 m; four are schematic
  height markers. Their positions are visually clear in the review, but no
  walking/net-casting collision or animation was validated.
- At this scale the entire raised rig, including yard/bowsprit, spans about
  **24.01 x 7.65 x 21.58 m**. That is a meaningful art problem, not a rig ready
  for the current game atlas. The existing `ship_fishing` canvas is 512 x 448
  pixels at 57.37 px/m, with a 3 x 6 tile footprint. A 14.98 m hull alone is
  about 19 map tiles long at the documented 0.789 m/tile. Atlas canvas, pivot,
  path footprint and Wharf berth must be redesigned together before install.

## Review images

![Deck and five crew, one using the actual R12 fisherman](tartane_r1/deck_five_crew_15m.png)

![Full source sail at the same hull and crew scale](tartane_r1/full_sail_five_crew_15m.png)

The deck image hides the two sail cloth meshes only to expose crew space.
The ropes dangling above them are an expected artifact of that visibility
check, **not a proposed fishing animation**. The preview material nodes were
rebuilt from the source's packed textures because its Blender Internal shader
configuration predates current Cycles. Neither preview modifies the source.

## Next candidate changes before game art

1. Preserve the hull and deck as the candidate. Simplify the later-period
   rigging and identify a believable raised-sail travel pose plus a properly
   furled/secured fishing pose; no rope should float or dangle after furling.
2. Add working positions for five actual fishermen, nets and mackerel tubs;
   verify the whole fishing motion for each facing at sprite scale.
3. Compute a new eight-facing canvas/pivot and navigation footprint from the
   reviewed hull and rig, then check the Wharf has a matching sea berth and
   keep-to-boat worker path. Do not install against the old 3 x 6 footprint.
4. Present the modified model and all-facing, game-size stills for author
   review. The hull and scale have a limited author approval; rig and complete
   art remain open.

Reproduce the inventory with `tools/audit_boat_scene.py` and the headless scale
views with `tools/render_tartane_scale_review.py`; the latter accepts the output
path, boat scale, `deck`/`full`, and optional `fisherman` marker. The scripts
do not save the source blend or touch the game.
