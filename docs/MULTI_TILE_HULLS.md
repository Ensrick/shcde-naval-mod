# Moving ships with multi-tile hulls

2026-10-02. **Implemented, installed, and native fixture PASS in 0.1.5; awaiting author visual QA.** The author requested more than six occupied tiles, then chose a fixed rounded group of square tiles so turning does not change clearance. This supersedes the initial proposal for a heading-dependent oval. Preserve the current ship artwork. See `HULL_0.1.5.md` for the exact build, test record and remaining limits.

## Starting dimensions

All three current placeholder models were designed as a **3 by 6 tile class**, including the Dromon's oars. This is recorded in `art/sprite_config.json` (`footprint_tiles`) and `art/models/ships.py`. Runtime now uses a conservative disk of radius **4 tiles**, rasterized into **69 cells within a 9 by 9 box**. The same cells apply to all facings and all three kinds. The art envelope's half-diagonal is about 3.35 tiles, inside that disk.

The footprint includes every tile whose interior intersects the radius-four disk. Trimmed corners make it rounder than a full square; the conservative raster can reject a gap a continuous circle might just fit through. This first version intentionally needs about nine clear tiles across a straight channel, even when a thin hull points lengthwise. Artwork size, native selection bounds and collision size remain separate. Do not infer hull size from sails/masts/shadows in the full sprite rectangle.

## Keep one native unit, add a mod-owned collision grid

The native carrier remains one live unit with one global ID, HP pool, selection identity and centre position. Native movement continues to advance and interpolate that centre. The mod separately tracks every sea tile covered by its hull and its immediate movement reservation.

**Do not insert the same unit into multiple native tile lists.** A unit has only one native next-occupant link at `+0x29E`, maintained by registration routines such as RVA `0x1802A0` and `0x186AD0`. Reusing that link in several lists would not produce a valid multi-tile entity. Do not use invisible companion units or moving buildings as collision proxies.

Native evidence is specific to CrusaderDE.dll SHA-256 `FBCB93195FC7EFCA9BDAC5204852EFDD76F9818F59A6711750D77C9CEF2831E2`. See `MOVEMENT_0.1.3.md` for the adjacent-field bug and verified movement baseline.

## Navigation and turning

1. `ShipFootprint` supplies a constant 69-cell mask; use the existing sea/structure predicate for every covered tile. Camera rotation and drawing facing cannot change that mask.
2. Keep two-dimensional A*: every anchor has the same clearance requirement. An optional cached clearance predicate lets offline tests retain the old point planner as a control.
3. Validate the complete swept area between positions. Reserve the union of the start/end masks, plus both orthogonal anchor masks for diagonal moves. This conservatively covers fractional native interpolation. Native map-relative movement direction is at `GameUnit +0x2B0`; it is distinct from camera-relative drawing facing.
4. Continue to supply native packed movement directions. Preserve native interpolation and mid-step retargeting; keep an in-flight sweep reserved until the tile transition finishes. Do not reset world coordinates to the tile centre to resolve a collision.
5. Use the same footprint checks for placement and destination cursor feedback. A sea centre with part of the hull on shore must be rejected. Cursor terrain clearance is distinct from proving an entire route exists.

A heading-aware path does not itself add smooth turning graphics, inertia or realistic sailing. Those are separate follow-ups. First prove that the collision envelope is conservative for the eight existing facings.

## Ship-to-ship movement

Maintain a private grid keyed by ship global ID. Include stationary hulls and current in-flight swept reservations for every ship, irrespective of faction. Planning may use a snapshot, but execution must recheck before reserving the next step.

**Correction to the earlier research:** SE calls its event `OnUnitMovement`, but its signature resolves to **RVA 0x180230**, the registration routine called *after* world coordinates advance. Skipping it could leave spatial links inconsistent. The implementation instead hooks the actual step executor **RVA 0x1855A0**, with native SHA and entry-byte guards and exact tagged-carrier/manager checks. Stock units call the original unchanged.

The executor advances `extraSteps + signed WORD(+0x3CE) + 1` world substeps. Its substep increments before reading the next direction at 8, then resets to 0; at substep 7 it has completed eight world advances and is at the destination centre. The guard previews all directions that the call could consume (maximum audited budget 64), checking their sweeps before calling the original. A blocked ship returns success without advancing, so its carrier FSM does not replace the route with a land route. It can replan at a tile centre, with a 4,000-node budget every 32 ticks, and the existing 512-tick stall limit cancels an unresolved order.

- Reserve an immediate sweep atomically before native movement advances; never let two crossing ships reserve the same space.
- Release the previous reservation only after the transition completes. Pausing midway must retain it.
- When blocked, wait at a safe boundary and perform bounded replanning. Use stable ordering for contention; do not reserve every tile of a long voyage indefinitely.
- Give a selected group distinct nearby destinations. The current fixture intentionally sends all three ships to one tile; that behaviour must change with hull collision.
- Clear reservations on deletion and map unload, and rebuild from live ships on load. Do not trust recycled unit slots.
- Detect old saves/editor arrangements whose ships already overlap or protrude onto shore. Do not teleport or delete them silently; the prototype must report the incompatibility or provide an explicitly designed recovery path.

## Integration points

| Code | Required change |
|---|---|
| `ShipFootprint.cs` | Fixed mask, swept union and per-query cached terrain/occupancy clearance |
| `WaterMap.cs` | Optional whole-hull clearance predicate; bounded A*, point planner retained for comparison |
| `ShipController.Sail`, native move hook | Plan and validate the hull route; retain current interpolation when retargeting |
| `ShipStepGuard.cs`, `ShipCollision.cs` | Check current/in-flight hulls and next sweeps before native execution |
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
- A nine-tile straight channel is usable; a seven-tile channel is rejected even though the point planner accepts it.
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
