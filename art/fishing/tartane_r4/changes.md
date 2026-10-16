# Tartane R4 — deck walk into net cast (PROPOSED, 2026-10-15)

This is one reviewable addition to the R3 cast: the net-carrying deckhand walks
1.32 m along the port-side deck, turns toward the rail, settles, and performs
the preserved R3 net throw. The other four R12 fishermen remain in placeholder
`Idle_Loop` poses. The hull, five-crew scale, R2 secured rig, R12 outfit and R3
cast geometry are unchanged. This is **3D art review**, not an installed ship
animation or a complete fishing work cycle.

![R4 walk-to-cast, close angle](deck_walk_cast.gif)

![End of deck walk, true side](deck_walk_side.png)

![Opened net, true side](cast_open_side.png)

The walk uses the human-authored Quaternius UAL1 `Walk_Loop` full-body action on
the fisherman's matching 65-bone rig. The rig follows a deck-height ray-cast
path; a six-frame full-pose transition turns the body from walking direction to
the rail-side rest before UAL2 `OverhandThrow` and the R3 local-pose blend begin.
The handline is attached to the moving right-hand bone. No finger joints or
individual limb rotations were invented for this round. The earlier straight
walk across the deck failed because a foot entered a deck opening; it was
replaced with the clear rail-side route and is not kept as a candidate.

**Checks:** 70 consecutive frames at 24 fps were audited headlessly. All five
rigs are present; every sampled foot bone ray-casts onto the preserved deck,
with bone-to-deck gaps of **0.0516–0.3264 m** across standing, gait and cast.
The handline starts on the right-hand bone in every frame. Twenty-one Cycles
frames were rendered for the close GIF, and six true-side frames were inspected.
The foot check tests bone positions, not all boot/rail mesh triangles. A shroud
passes in front of the caster in some close frames; the true-side review shows
his action and net unobstructed. Source `.blend` and installed game files were
not modified.

**Open:** a complete, convincing net haul and fish-to-tub transfer; other crew
working rather than standing in the same idle; sailing/relocation between stops;
and eight-facings/game-size sprite export for the new large hull. Source 0.2.10
already proposes two or three cast/haul *logic* stops per voyage, but it has no
visual binding yet. Review this walk/cast and the R3 net before approving either
for sprite work. The installed legacy fishing-boat image remains in place.

Reproduce from the repository root with the unchanged ignored Tartane source:

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
& $blender -b 'art/fishing/assets/fan3d_tartane/tartaneV2.blend' --factory-startup --python-exit-code 3 --python 'art/fishing/tools/render_tartane_deck_walk_r4.py' -- 'art/out/tartane_deck_walk_r4_review_close' close '0,4,8,12,16,20,24,26,28,30,31,35,39,43,47,51,55,59,63,67,69'
py -3 'art/fishing/tools/make_tartane_r4_gif.py' 'art/out/tartane_deck_walk_r4_review_close' 'art/fishing/tartane_r4/deck_walk_cast.gif'
& $blender -b 'art/fishing/assets/fan3d_tartane/tartaneV2.blend' --factory-startup --python-exit-code 3 --python 'art/fishing/tools/render_tartane_deck_walk_r4.py' -- 'art/out/tartane_deck_walk_r4_review_side' side '0,16,24,30,43,69'
```

The source assets and their licences are recorded in
[`../SOURCES.md`](../SOURCES.md) and the repository `CREDITS.md` (fan3d Tartane,
CC BY 3.0; Quaternius character and UAL clips, CC0).
