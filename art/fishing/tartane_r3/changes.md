# Tartane R3 — crew and cast-net review (PROPOSED, 2026-10-15)

This round places **five actual R12 fisherman rigs** on the author's approved
Tartane R1 hull and five-crew scale. One deckhand casts a weighted circular net
over the port rail; the other four use Quaternius `Idle_Loop` as temporary crew.
The R2 shortened/furled fishing rig is reused. These are headless Blender concept
renders for **art review**, not game sprites or an installed fishing work cycle.
The hull/deck vertices, 0.67 hull scale, source fisherman, fish and game files
are unchanged.

![Whole vessel and five fishermen](crew_overview.png)

![One fisherman casting the net](cast_close.gif)

![Net clearing the rail during release](net_release_close.png)

![Net open on the water](net_open_overview.png)

The net has 48 weighted perimeter points, 48 radial strands, ten concentric
rings and a handline attached to the caster's right-hand bone on every frame.
It starts bundled, opens outward during the throw and settles as a roughly
3.3 m wide disc. This follows the basic cast-net sequence and weighted-rim
construction described by [FAO](https://www.fao.org/fishery/docs/CDrom/ARTFIMED/ArtFiWeb/descript/Gear/geartype/gt217.htm)
and [NOAA's cast-net guide](https://spo.nmfs.noaa.gov/sites/default/files/legacy-pdfs/leaflet609.pdf).
The [Taranto museum's fishing-tools overview](https://museotaranto.cultura.gov.it/storie-dalle-acque-Taranto.pdf)
also records circular weighted cast nets in Mediterranean antiquity. Those
sources support the **net type**, not every detail of this later-period Tartane.

The caster uses Quaternius UAL2 `OverhandThrow` blended in local rig space with
UAL1 `Idle_Loop`. Both are full-body clips on the same 65-bone skeleton. The
blend reduces the library throw's deep lunge while retaining torso/arm/leg
motion. No fingers or wrists were independently posed. A raw UAL2 throw and
UAL1 `Farm_Harvest`, `Push_Loop` and `Interact` haul probes were rejected; they
do not make a credible boat-side haul. Do not treat those temporary probes as
approved animations or repeat them as finished work.

**Checks:** Blender 4.4 rendered 20 frames for the close-view GIF and two
whole-vessel stills. A separate all-39-frame audit found five distinct rigs,
ten attached body/outfit meshes each, 39 preserved hull/deck meshes, ten foot
bones above the deck in every sampled frame (bone-to-deck range 0.0516–0.1041 m),
and no detached handline or moving source cabin door. This is a bone/deck
clearance check, **not** a proof that every clothing vertex avoids every rail.
The review water is a temporary plane. The script renders only and never saves
over the source `.blend` or touches the installed game.

**Still open before game art:** credible hauling, fish entering the net and
being transferred to a tub, distinct crew roles and variations, the travel
sail, eight facing directions and actual sprite-size readability. The large
boat also needs a new atlas canvas/pivot, navigation footprint and Wharf berth.
Author review of the cast and fishing rig is pending. Existing Iolla graphics
remain installed as legacy until a complete replacement passes those gates.

From the repository root, with the unmodified ignored source at
`art/fishing/assets/fan3d_tartane/tartaneV2.blend`, reproduce the renders and
audit headlessly:

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
& $blender -b 'art/fishing/assets/fan3d_tartane/tartaneV2.blend' --factory-startup --python-exit-code 3 --python 'art/fishing/tools/render_tartane_cast_r3.py' -- 'art/out/tartane_cast_r3_review_close' close '0,2,4,6,8,10,12,14,16,18,20,22,24,26,28,30,32,34,36,38'
py -3 'art/fishing/tools/make_tartane_r3_gif.py' 'art/out/tartane_cast_r3_review_close' 'art/fishing/tartane_r3/cast_close.gif'
& $blender -b 'art/fishing/assets/fan3d_tartane/tartaneV2.blend' --factory-startup --python-exit-code 3 --python 'art/fishing/tools/render_tartane_cast_r3.py' -- 'art/out/tartane_cast_r3_overview' overview '0,16,32'
& $blender -b 'art/fishing/assets/fan3d_tartane/tartaneV2.blend' --factory-startup --python-exit-code 3 --python 'art/fishing/tools/render_tartane_cast_r3.py' -- 'art/out/tartane_cast_r3_audit' close '0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38' no-render
```

The original hull is fan3d's Tartane (CC BY 3.0). The fisherman model, hair,
outfit and UAL1/UAL2 clips are Quaternius CC0. See
[`../SOURCES.md`](../SOURCES.md) and the repository `CREDITS.md` for source and
licence records.
