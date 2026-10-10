# Land fisherman sleeve straps, round 7 — PROPOSED

The author asked to remove the strap on the tunic sleeve. In the round-6
scene (SHA-256 `FA24AD728DA37EAF3A3E4A5BF38588777915A5FC1E9C09FA2A02564517E2A692`), matching vertical straps sit over both upper sleeves. Each strap is
two disconnected mesh islands (27 and 66 vertices) in `Male_Peasant_Body`.
This round removes those four islands only: 186 vertices total. The cloth
sleeves, their hem bands, arms, rig, hood, hair, rope belt and other outfit
parts remain unchanged.

The build script checks the island sizes, upper-sleeve bounds and one pair on
each side before deleting them. It renders a full-body four-view turnaround
plus close front/back sleeve checks under the existing Cycles lighting.
The front, three-quarter, side and back images were inspected: no strap or
obvious gap remains at either sleeve. The saved round-7 scene SHA-256 is
`35A317CE995DACCA4FA62BD1E858887A442E222383EC1294566B6D4671336987`.

Build headlessly from the repository root:

```powershell
& $BlenderExe -b art/fishing/review/fisherman_land_v6.blend -t 2 --python art/tools/preview_fisherman_land_v7.py
```

The editable packed scene and renders are in the ignored
`art/fishing/review/` directory. This is an appearance proposal. Walking
animation clearance and game sprite rendering remain untested.
