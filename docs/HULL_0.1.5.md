# Fixed round ship footprints — 0.1.5

**Superseded on 2026-10-03:** author testing exposed native input/feedback failures despite the hull tests below passing. This historical report does not certify complete movement. See [native movement integration](NATIVE_MOVEMENT_INTEGRATION.md) for the defect, replacement and actual input-cycle evidence.

2026-10-02. **Installed, final native test PASS, ready for author visual QA.** The author requested a round cluster of square tiles that stays the same when a ship turns. All three existing ship types now use 69 navigation cells in a 9x9 bounding box, conservatively covering their 3x6 artwork in every facing. No art change or shared land-pathing patch.

## Behaviour

- Placement requires the entire hull to lie over clear sea and outside every other registered ship, including ships awaiting native initialization.
- A* validates hull clearance, diagonal swept space and other ships' current/in-flight reservations. A group receives distinct nearby berths.
- The native step guard checks again before movement; an occupied sweep waits. Replanning at a tile centre is bounded; the existing stall timeout cancels an unresolved order. It never teleports a ship or inserts it into several native tile lists.
- The movement cursor rejects a clear sea centre when the hull would touch shore. It indicates local terrain clearance, not guaranteed route reachability or berth availability.
- Old overlapping/shore-straddling placements are retained and reported, but cannot start a new unsafe route. For QA, place fresh ships in open sea at least four tiles from shore, with roughly nine tiles between centres.

Implementation and native offsets: [MULTI_TILE_HULLS.md](MULTI_TILE_HULLS.md).

## Validation

Offline production-code tests passed **31,722 assertions**, including a 7-tile channel rejection/9-tile channel acceptance, anchored-ship detour, structure/map-edge clearance, mask symmetry and independent continuous disk intersection samples through all eight directions. Existing point-planner randomized Dijkstra comparisons and movement-state tests still pass. Release build: zero warnings/errors against installed SE 2.12.0.

Final deployed source: `0b1cfe8770df1b9ba5f97c3c5c42c41db7f58b81`. Installed DLL SHA-256 **`FA4D0CEBCD8B326B555ED5F4908D23C4F89E1C09280184494646CC3013B372FB`**, matching the Release output and `runtime/installed.json`. Installer compared **1,936** other plugin/config files: none changed. Previous naval installs are backed up outside the plugin scan directory.

Final native run: **`runtime/test-output/20261002-232722` — PASS, clean runner exit**. Owned windowless PID 10316; no user game session replaced. Unsaved disposable editor map. Native DLL SHA `FBCB93195FC7EFCA9BDAC5204852EFDD76F9818F59A6711750D77C9CEF2831E2`.

- All three ships traversed an island detour and returned on a native tribe order. Each group order ended in three separate berths. Native occupant linked lists retained each carrier.
- Full swept hulls were checked for terrain clearance and separation at 0.25-second fixture samples, with **2,094 pre-execution guard calls** over the run.
- Deliberately bypassed the planner with a straight eastward point path from `(416,430)` into an anchored ship at `(436,430)`. The guard held the mover at tile `(427,430)`, world `(3420,3444)`, with **20 blocked calls**. It did not creep during the two-second hold. Native deletion removed the obstruction; the mover resumed and reached `(436,430)`.
- Mid-route retarget and native Stop preserved interpolation and ended at tile centres. Full shoreline and repeated-placement rejection, seven-tile channel rejection with a successful point-path control, sea/land/river cursor frames, ordinary/mixed/UI/attack/placement sprite controls passed. Ordinary Catapult still required two engineers and did not move; ships required zero and had no fabricated crew.

First native run: `runtime/test-output/20261002-230718`, PASS with clean runner exit. It demonstrated the same sailing/clearance/control checks before adding the forced unsafe-route challenge. Intermediate DLL `555026780AB5ADA0E2441D801766D9336F99E084E521D17EBFD74FC29A67AF91`; superseded by the tested final build above.

Retained unsuccessful runs:

- `20261002-231541`: process exited with code 1 during startup, before creating a test map. No fixture result, crash explanation or relevant Windows crash/resource event was found. It is not counted as a pass; cause remains unclassified.
- `20261002-231958`: sailing/arrival/Stop/cursor checks passed, then the new collision fixture rejected its own starting position at `(436,440)`. The complete radius-four hull crossed the diamond-shaped map boundary even though its centre lay in the rectangular sea fixture. The fixture was corrected to use `y=430`; the production collision code was unchanged by that correction.

## Review in the game

1. Place two or three ships in a broad sea area. A second placement inside another hull or too close to shore should be refused.
2. Sail around a headland. The whole hull should stay offshore; a narrow channel should be impassable.
3. Send a group to the same location. It should spread into separate nearby berths.
4. Send ships across each other's paths; inspect waiting and spacing. Retarget and Stop while moving.

The first footprint is deliberately generous. Visual QA can tune its size later. Save/load and camera rotation are not yet native acceptance-test coverage for this change. Crowded opposing fleets can stop rather than solve every traffic jam. No combat hitbox enlargement, boarding, transport, new graphics, naval AI or multiplayer is claimed.
