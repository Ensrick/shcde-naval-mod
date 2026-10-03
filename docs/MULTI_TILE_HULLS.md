# Moving ships with multi-tile hulls

2026-10-02. **Design researched; not implemented or installed.** The author wants ships to occupy more than one tile while retaining movement. The working 0.1.4 runtime remains unchanged. A game session is active; do not interrupt it for testing.

## Starting dimensions

All three current placeholder models were designed as a **3 by 6 tile class**, including the Dromon's oars. This is already recorded in `art/sprite_config.json` (`footprint_tiles`) and `art/models/ships.py`. That metadata currently affects art and previews, **not runtime collision**. Runtime `WaterMap.TryFindPath` only checks the ship's centre tile and diagonal neighbours.

Proposed initial scope: match the current artwork, then tune dimensions against a visible tile overlay. A question about also enlarging the artwork is pending. Keep beam, length, hull pivot and any extra oar clearance explicit per ship kind. Do not infer ground footprint from the full sprite rectangle: sails, masts and shadows inflate it. The 3 by 6 dimensions are a continuous world-space envelope; rasterization can cover more than 18 tiles when rotated or centred between grid boundaries.

## Keep one native unit, add a mod-owned collision grid

The native carrier remains one live unit with one global ID, HP pool, selection identity and centre position. Native movement continues to advance and interpolate that centre. The mod separately tracks every sea tile covered by its hull and its immediate movement reservation.

**Do not insert the same unit into multiple native tile lists.** A unit has only one native next-occupant link at `+0x29E`, maintained by registration routines such as RVA `0x1802A0` and `0x186AD0`. Reusing that link in several lists would not produce a valid multi-tile entity. Do not use invisible companion units or moving buildings as collision proxies.

Native evidence is specific to CrusaderDE.dll SHA-256 `FBCB93195FC7EFCA9BDAC5204852EFDD76F9818F59A6711750D77C9CEF2831E2`. See `MOVEMENT_0.1.3.md` for the adjacent-field bug and verified movement baseline.

## Navigation and turning

1. Precompute conservative covered-cell masks for each hull and all eight **map-relative** headings. Use the existing sea/structure predicate for every covered tile. Rendering facing is camera-relative (`NativeUnit.Facing`); do not use it directly as map heading. Verify the conversion after all four camera rotations.
2. Plan over `(x, y, heading)`, so a ship can fit lengthwise down a channel without being allowed to turn sideways there. Existing A* only indexes by tile and cannot make that distinction.
3. Validate the complete swept area between poses, including the bow/stern during a turn. Merely checking the old and new rectangles misses corner collisions. A conservative circular turning envelope is acceptable for the first prototype but can reject otherwise feasible turns; document that tradeoff. A fixed large square for every pose would unnecessarily reject narrow straight channels.
4. Continue to supply native packed movement directions. Preserve native interpolation and mid-step retargeting; keep an in-flight sweep reserved until the tile transition finishes. Do not reset world coordinates to the tile centre to resolve a collision.
5. Use the same footprint checks for placement and destination cursor feedback. A sea centre with part of the hull on shore must be rejected. Cursor terrain clearance is distinct from proving an entire route exists.

A heading-aware path does not itself add smooth turning graphics, inertia or realistic sailing. Those are separate follow-ups. First prove that the collision envelope is conservative for the eight existing facings.

## Ship-to-ship movement

Maintain a private grid keyed by ship global ID. Include stationary hulls and current in-flight swept reservations for every ship, irrespective of faction. Planning may use a snapshot, but execution must recheck before reserving the next step.

The inspected Script Extender implementation raises `UnitR3EventHooks.OnUnitMovement` before the native movement handler and honours `SkipOriginalFunction`. This is the candidate gate for validating/reserving movement; it is not yet a tested multi-tile collision hook. It must remain scoped to registered ships and preserve unrelated mods' skip decisions. Verify the installed handler's step timing before relying on substep boundaries.

- Reserve an immediate sweep atomically before native movement advances; never let two crossing ships reserve the same space.
- Release the previous reservation only after the transition completes. Pausing midway must retain it.
- When blocked, wait at a safe boundary and perform bounded replanning. Use stable ordering for contention; do not reserve every tile of a long voyage indefinitely.
- Give a selected group distinct nearby destinations. The current fixture intentionally sends all three ships to one tile; that behaviour must change with hull collision.
- Clear reservations on deletion and map unload, and rebuild from live ships on load. Do not trust recycled unit slots.
- Detect old saves/editor arrangements whose ships already overlap or protrude onto shore. Do not teleport or delete them silently; the prototype must report the incompatibility or provide an explicitly designed recovery path.

## Integration points

| Code | Required change |
|---|---|
| `ShipCatalog.cs` | Explicit per-kind hull dimensions and pivot, separate from passenger capacity and sprite size |
| `WaterMap.cs` / new hull planner | Heading-aware clearance, swept turns and bounded search; preserve point planner for comparison |
| `ShipController.Sail`, native move hook | Plan and validate the hull route; retain current interpolation when retargeting |
| New pre-movement gate | Reserve/check the next sweep before the engine advances |
| `ShipPlacement.cs` | Whole-hull sea clearance and overlap rejection before spawning |
| `ShipMovementCursor.cs` | Whole-hull destination feedback using the same policy |
| `ShipRegistry.cs` / map lifecycle | Stable identity; rebuild transient occupancy/reservations, do not alter native tile lists |
| Group command handling | Separate reachable, non-overlapping destinations |
| `HeadlessMovementTest.cs` | Replace shared-destination success with spaced hull destinations; retain stock Catapult control |

Selection/click bounds, attack range, projectile collision and shoreline troop transfer require their own hull-aware integration. A navigation footprint does not automatically make native combat hit every part of the hull. Transport stays disabled while its separate spatial-lifecycle issues remain unresolved.

## Required evidence before calling it game-ready

First use offline geometry/planner tests, then the isolated headless game, then author visual QA. Do not install over an active game.

- A complete hull moves across open sea in all eight headings; its native position actually advances.
- A one-tile passage that the old point planner accepts is rejected.
- A straight channel wide enough for the beam is usable, while an undersized turning basin is rejected.
- Diagonal movement and a 90-degree turn near an island never sweep over land, rivers, walls or structures.
- Two ships crossing or meeting head-on cannot overlap; waiting/replanning is bounded and recorded.
- Group orders arrive at separate positions; Stop and mid-step retarget preserve reservations and interpolation.
- Placement on the sea/land boundary and inside another hull is rejected.
- Save/load, camera rotation, deletion, pause/resume and changing game speed retain consistent hulls.
- Ordinary Catapults and land-unit movement remain native; no shared navigation grid changes.

The previous headless run completed its assertions but hit the wrapper's 400-second limit at shutdown. Allow a larger explicit startup/teardown allowance for this expanded fixture rather than dropping checks or calling a timeout a clean pass.

## Sources checked

- Local `shcde-script-extender/src/SHCDESE.BepInEx/EventAPI/UnitR3EventHooks.cs`, `EventAPI/Units/UnitMovementEventArgs.cs`, and `Detours/BulkUnitDetours.cs` around `c_game_unit_handle_movement_hook_impl`: Pre event, original-handler gate, Post event.
- Local `API/GamePathingManagerAPI.cs`: packed path views, transition direction reads and `ReplaceUnitPathPlan`.
- [Published unit event API](https://rawra-stronghold-crusader.gitlab.io/shcde-script-extender/api/SHCDESE.EventAPI.UnitR3EventHooks.html#SHCDESE_EventAPI_UnitR3EventHooks_OnUnitMovement).
- [Published pathing API](https://rawra-stronghold-crusader.gitlab.io/shcde-script-extender/api/SHCDESE.API.GamePathingManagerAPI.html).
- This repository's current movement, cursor and placement source; native registration evidence in `MOVEMENT_0.1.3.md` and its validation record.
