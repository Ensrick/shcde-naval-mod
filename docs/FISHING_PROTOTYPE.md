# Fishing dock prototype — 2026-10-03

**Historical record only (2026-10-14):** the author rejected the Iolla boat and
its tracked review/render scripts have been retired. The Iolla commands below no
longer reproduce current art and must not be run. Preserve the fisherman and
fish work; see `art/fishing/BOAT_SOURCE_SEARCH_2026-10-14.md` for replacement
research. Ignored local source and preview files still await cleanup. The
installed game still has the old fishing atlas until a reviewed
replacement passes the shared install gate.

Requested by the author: Quaternius fisherman, downloaded Iolla boat, several
actual civilian workers gathering at a coastal fishing dock, boarding, making
varied fishing trips close to home, returning, and carrying Fish to a granary.
Civilian and military boats must ignore one another's collision reservations.

## Status and boundaries

The original headless prototype passed. Version 0.2.0 adds a skirmish Food-menu
button, paid coast-only placement, a five-person Iolla fishing boat atlas, and a
Fish icon/count on selected granaries; see [skirmish test](FISHING_WHARF_SKIRMISH.md).
The candidate runner temporarily substitutes its DLL only while running its
own hidden test process and restores the accepted DLL afterwards. Do not launch
a visible game or replace a running user session. No sibling source or assets
are modified.

The executable prototype uses an individually tagged native Hunter's Hut as its
land workplace, five mod-owned crew identities, a separate fishing ship identity, and a Fish
ledger keyed by stable granary identity. No ordinary Hunter's Hut is retagged.
The native carrier is still a tagged Catapult, but its visible fishing atlas
is rendered from the licensed Iolla hull and Quaternius crew. The native
Hunter Hut remains a placeholder for the shore building art.

The provisional constants are five workers, twelve Fish per trip, a 24-tile
radius from the home berth, and 480 simulation ticks fishing (64 in the test).
The full existing 69-cell hull must fit entirely in sea. Route finding and
shoreline checks remain active. Dynamic civilian/military reservations are
filtered symmetrically, while both military/military and civilian/civilian
avoidance remain. These are test values, not a balance decision.

**Fish is not native meat.** The separate granary ledger has a provisional
capacity of 100 and a read-only HUD placeholder. It is not integrated into
native food consumption, variety, capacity sharing, trade, or AI. No vanilla
food enum or array has been extended blindly.

## Running the evidence

```powershell
dotnet run --project runtime/tests/NavalOfflineTests.csproj -c Release
pwsh -NoProfile -File runtime/test-fishing-candidate.ps1
```

The second command refuses an already running game. It builds, backs up the
installed DLL, invokes `test-headless.ps1 -Scenario fishing`, and restores the
exact baseline hash in a finally block. Only its owned game PID may be stopped.
Allow a few seconds for Windows to release the exited process entry before
asserting that the game is closed. Logs, candidate hash, and results are under
`runtime/test-output/<timestamp>/`.

The native test uses the real sea painter, a keep/camp (otherwise idle peasants
are removed by the native peasant FSM), a granary, a coastal tagged workplace,
and an ordinary Hunter's Hut control. It checks:

- Inland placement rejected; full berth clear of shore.
- Five real peasants assigned; departure waits for all five.
- Boarded workers removed through the native occupancy unlink routine, not by
  overwriting the tile's linked-list head.
- Civilian/military overlap allowed in both reservation views; military
  placement still rejects another military ship.
- Sailing, fishing, return, disembarkation, actual native land walking, and
  delivery to the owner's granary before Fish stock increases.
- Native meat unchanged and ordinary hunting workforce unchanged.
- Actual native save/load followed by a second delivery without duplicate cargo.

Only a recorded PASS proves a check. Earlier interrupted/failed runs are not
success evidence. Update the result section below after the native run finishes.

## Native contracts discovered

All RVAs refer to CrusaderDE.dll SHA-256
`FBCB93195FC7EFCA9BDAC5204852EFDD76F9818F59A6711750D77C9CEF2831E2`.
`NativeBuildGuard` must pass before installing the adapter.

| Contract | Location / meaning |
|---|---|
| Assign idle peasant to a workplace | `0x190B30(manager, nextType, buildingId, owner, slot)`; returns an existing unit, not a new free worker |
| Register worker slot | `0xB62D0(buildingManager, buildingId, unitId, slot)` |
| Slot validation | `0xC9550`; stable global identity and registered workplace required |
| Recount workforce | `0xC98A0`; override only tagged docks with the five-person saved roster; preserve native player shortage accumulation |
| Default job allocation | `0xB6340`; multi-worker cases are hardcoded for vanilla industries; custom five-person hunter dock needs its own assignment calls |
| Hunter FSM | `0x12FC70`; skip only for workers linked to the exact tagged dock global and owner |
| Hunter building FSM | `0xAE570`, building index image + `0x8F9BE4`; must also be scoped out for docks because it spawns type 52 into slot 1 and reuses production fields |
| Current native unit ID | image + `0x9302C4` |
| Remove unit from current tile list | `0x186AD0` -> `0x186AF0`; repairs predecessor links, including non-head occupants |
| Resume/reinsert | `0x196FD0`; resets movement and clears unit `+0x354`, registering it once if that field was nonzero |
| Native managers | units image + `0x67E8400`; buildings image + `0x64CCBB0` |
| Unit slots | manager + `0x65C + id * 0x490` |
| Building slots | manager + `0x5C + id * 0x32C` |
| Native worker identities | building + `0x19E + slot*2` and `0x1A8 + slot*4`; **only four global-ID entries are safe**. Never write a fifth global to `+0x1B8`: this is production state. Dock roster uses mod save data instead. |
| Registered workplace | unit `+0x394`; current job destination `+0x334` can change during the native transition |

`GetBuildingsAsSpan()[0]` corresponds to game building **ID 1**. Do not use a
span index directly with `TryGetBuildingById`. Granary is
`eStructs.STRUCT_GRANARY` (19), not 35. Prefer checked enums over copied numbers.

Peasant-to-worker conversion briefly uses `NeedsInit`. Preserve that registered
slot; do not treat it as a dead or missing worker and recruit a replacement.
Reserve the worker's global identity immediately after assignment so its slot
cannot be hired twice; board only after Hunter initialization and actual arrival.
The dock's workforce hook counts reserved living/initializing crew, and updates
the per-player shortage at image + `0x379AE38 + owner*0x583C`, mirroring `0xC98A0`.
This extension and the building FSM hook are test-gated until fully verified.
Civilian terrain/movement uses native `MoveToTile`; fishing
voyages use the verified ship planner with an exact destination (no group berth
fan-out beyond the configured range).

## Art and reproducibility

Read `art/fishing/SOURCES.md` and `source_manifest.json`. Boat “Iolla” by Satellitm
is CC BY 4.0 and requires attribution; Quaternius outfit/base/UAL clips are CC0.
The Iolla source is a Barents Sea museum boat, used as a test asset, not a claim
of Byzantine historical accuracy.

```powershell
python art/tools/prepare_fishing_assets.py --boat-zip "$env:USERPROFILE/Downloads/boat-iolla.zip" --characters-dir ../shcde-byzantine-mod/art/shared_humanoid/assets
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b -t 2 --python art/tools/build_fishing_preview.py
& 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe' -b -t 2 --python art/tools/build_fishing_dock_preview.py
```

Original assets are preserved under ignored `art/fishing/assets/`. The script
imports the source outfit, original base head/eyes/brows and UAL1 Idle_Loop;
transfers the full pose in hierarchy order with rest-relative rotations;
assembles the fisherman aboard the boat; and renders front/side/fitting views
under `art/fishing/review/`. The UAL/outfit rest matrices differ (maximum matrix
element difference about 0.192), so direct action copying was rejected. This
one-frame review is **not** certification of a finished retargeted animation.
Do not deform individual fingers. Separate removable floorboards are fitted to
the actual hull cross-sections; source hull geometry remains unchanged.

Next art gates: five-person layout, natural seated/working poses, nets/catch,
timber dock/boarding reach, walking with a basket, then reviewed eight-direction
sprite renders. No expensive full bake before review.

## Remaining release gates

- Paid coastal placement, native full-trip and save/load gates passed; normal
  skirmish GUI and art review remain.
- Missing/dead crew replacement, boat loss, dock destruction/capture,
  disconnected/full/destroyed granary, blocked berth, and bounded retry states.
- Safe unload on plugin disable and removal; no permanently hidden workers.
- Native coastal placement preview, paid build button and boat sprites are in
  0.2.0; the shore building still uses Hunter art. Manually review the button,
  selection readout and granary Fish placeholder in skirmish.
- Real Fish food adapters described in `COASTAL_STRUCTURES_AND_FISH.md`.
- Regression run of the accepted military movement suite after final changes.

## Results

- Installed 0.2.1 native **PASS**: durable result, trace, checksum and the
  Archipelago shoreline audit are in
  `docs/evidence/shoreline-0.2.1/`. The installed DLL matches receipt
  `runtime/installed.json` and source commit `67c4338`. Visible skirmish
  placement, shoreline art and Granary HUD remain in author QA.
- Version 0.2.1 shoreline candidate **PASS**:
  `runtime/test-output/20261004-185231/result.txt` loaded the author's
  `Archipelago.map` headlessly. Ten of 23 shoreline clicks from the failed
  skirmish session now resolve to a 3×3 land carrier and full 69-cell sea berth.
  Native creation succeeded at shore `(492,336)` with a walkable worker
  entrance `(493,339)`. `runtime/test-output/20261004-185715/result.txt`
  passed paid water-side placement, two Fish deliveries, and native save/load.
  The candidate DLL was restored after each hidden run; the visible cursor and
  building appearance still need player QA.
- Installed 0.2.0 native **PASS**: `runtime/test-output/20261004-004110/result.txt`.
  The packaged four-atlas build attached the Food-page button at `(10,-42)`
  above the native Hunter, charged 5 wood for the coastal wharf, completed two
  12-Fish deliveries, and preserved crew and stock through a real save/load.
  Tested installed DLL SHA-256:
  `61E511CA126E4E1BA53683E0EDAE7BE5D1CBC7265302C3917F8144CBAB829E01`.
  The button's visual appearance and selected-Granary readout still require
  the author's visible skirmish QA. Fish is not yet consumable food.
- Native **PASS**: `runtime/test-output/20261004-002348/result.txt`. A paid
  coast-only wharf rejected inland placement, deducted exactly 5 wood (50 to
  45), recruited/boarded five existing peasants, completed two 12-Fish
  deliveries, and preserved Fish and crew across a real native save/load.
  This test temporarily installed candidate DLL
  `6981EC503521BA0D32601599B6D55B10C8DDAE2EFBF542BDB6F3B6F9F6E296A6`
  and restored the accepted 0.1.6 DLL after exit. It does not certify the
  visible build button or granary panel; those need the author's skirmish QA.
- Offline: 31,845 assertions passed, including new coast/traffic/cargo/save tests.
- Native **PASS**: `runtime/test-output/20261003-232232/result.txt`, finished
  23:28 local. Five existing peasants were assigned, walked to the dock and
  boarded; two sea voyages delivered twelve Fish each. A real native save/load
  occurred between deliveries. Both civilian/military reservation views passed;
  a military ship was parked on the home berth throughout the voyages. Native
  meat was unchanged; the ordinary Hunter's Hut retained its normal staffing.
- Earlier prototype DLL SHA-256:
  `124DD997F963C3B4109DF601B12D20332E0894433961D045FCF38760FD4CF122`.
  Rebuilding that earlier prototype source reproduced this exact hash.
- Earlier accepted 0.1.6 DLL was restored and hash-verified before the 0.2.0 install:
  `9AE7CA4E3132B3DA5CF01311EF92155B67764E7059C2FDF555BF6F47231BDFC6`.
- Compact durable evidence: `docs/fishing-prototype-validation.json` and
  `docs/fishing-prototype-native-pass.txt`. Detailed runtime logs remain ignored.
- Earlier runs: first fixture scan used the wrong span-to-ID conversion;
  the next hit an enum unboxing error; then absent keep/camp and conflicting
  native Hunter's Hut state prevented gathering. Native production/worker hooks
  and a mod-owned roster solved these conflicts. One startup stall was stopped
  using only the owned test PID; the following guarded startup and full test passed.
  Do not use any of these failed/interrupted runs as positive evidence.
