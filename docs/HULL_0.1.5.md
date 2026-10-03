# Fixed round ship footprints — 0.1.5

2026-10-02. The author requested a round cluster of square tiles that stays the same when a ship turns. All three existing ship types now use 69 navigation cells in a 9x9 bounding box, conservatively covering their 3x6 artwork in every facing. No art change or shared land-pathing patch.

## Behaviour

- Placement requires the entire hull to lie over clear sea and outside every other registered ship, including ships awaiting native initialization.
- A* validates hull clearance, diagonal swept space and other ships' current/in-flight reservations. A group receives distinct nearby berths.
- The native step guard checks again before movement; an occupied sweep waits. Replanning at a tile centre is bounded; the existing stall timeout cancels an unresolved order. It never teleports a ship or inserts it into several native tile lists.
- The movement cursor rejects a clear sea centre when the hull would touch shore. It indicates local terrain clearance, not guaranteed route reachability or berth availability.
- Old overlapping/shore-straddling placements are retained and reported, but cannot start a new unsafe route. For QA, place fresh ships in open sea at least four tiles from shore, with roughly nine tiles between centres.

Implementation and native offsets: [MULTI_TILE_HULLS.md](MULTI_TILE_HULLS.md).

## Validation

Offline production-code tests passed **31,722 assertions**, including a 7-tile channel rejection/9-tile channel acceptance, anchored-ship detour, structure/map-edge clearance, mask symmetry and independent continuous disk intersection samples through all eight directions. Existing point-planner randomized Dijkstra comparisons and movement-state tests still pass. Release build: zero warnings/errors against installed SE 2.12.0.

First native run: `runtime/test-output/20261002-230718`, PASS with clean runner exit. It demonstrated all three ship kinds navigating around an island, two group voyages into separate berths, continuously sampled full swept-hull separation, native linked-list membership at arrival, retarget/Stop, shore/river rejection, actual cursor sprite identities and ordinary Catapult controls. DLL `555026780AB5ADA0E2441D801766D9336F99E084E521D17EBFD74FC29A67AF91`. This was an intermediate candidate; the final source adds explicit arrival assertions, old-placement diagnostics, and a forced unsafe-route collision challenge. Final native validation is pending.

## Review in the game

1. Place two or three ships in a broad sea area. A second placement inside another hull or too close to shore should be refused.
2. Sail around a headland. The whole hull should stay offshore; a narrow channel should be impassable.
3. Send a group to the same location. It should spread into separate nearby berths.
4. Send ships across each other's paths; inspect waiting and spacing. Retarget and Stop while moving.

The first footprint is deliberately generous. Visual QA can tune its size later. Save/load and camera rotation are not yet native acceptance-test coverage for this change. Crowded opposing fleets can stop rather than solve every traffic jam. No combat hitbox enlargement, boarding, transport, new graphics, naval AI or multiplayer is claimed.
