# Movement candidate 0.1.2

> Historical staging checklist, superseded by [installed and native-tested 0.1.3](MOVEMENT_0.1.3.md). The installation status below describes the earlier staging pass.

Status: **staged, not installed, not tested in the native game**. This is the first implementation
step of [the naval plan](NAVAL_IMPLEMENTATION_PLAN.md). It is not a completed transport/naval-combat release.
The installed game remains on 0.1.1 until an authorized installation.

## What changed

- Navigation now accepts only clear sea, including the starting tile. Rivers, fords, moats, land,
  walls, borders and structure-occupied tiles are rejected. Old `UseRivers=true` has no effect.
- A newly issued route primes a stationary unit's movement substep at 8. The executor at RVA
  `0x1855A0` otherwise advances the previous direction until it reaches that boundary. This is
  defensive state initialization, not a claim that it caused the reported immobility.
- Mid-step retargeting plans from the next tile. Native MoveHere (`0x196280`) uses this approach;
  planning from current coordinates can be a tile out while the ship is interpolating.
- Stop trims unread directions and lets the active tile transition finish. A rejected new move
  cancels the old route. Native Stop also clears the mod's order tracking after native processing.
- Direct diagnostic commands separate a mouse/UI problem from an executor problem. Their logs
  include native state, position, route cursor, mode, freeze flags, speed and crew assignments.
- A 512-tick no-progress watchdog and a three-replan limit prevent indefinite silent retries.
- Native binary/layout checks run before ship hooks and raw writes. Ordinary catapults are untagged
  and retain their native routing and statistics.
- Boarding is disabled by default while its spatial-list handling remains unverified.

## Validation completed

- Release plugin builds against installed SE 2.12.0 with zero warnings/errors.
- Offline test run: **7,405 assertions passed**, including 150 randomized maps checked against an
  independent Dijkstra solver, deterministic repeated searches, terrain/corner/structure rejection,
  bounded searches, routes beyond the 2,000-transition limit, idle/mid-step initialization, stops,
  empty routes, fine-position movement and stalled movement.
- The tests link production `WaterMap`, `ShipMovementState` and `MovementProgress`; dependencies
  are explicit synthetic map/unit doubles. They do not validate native ABI execution, UI, native
  spatial lists, save/load or co-existence with every installed mod.

Run offline checks:

```powershell
dotnet run --project runtime/tests/NavalOfflineTests.csproj -c Release
dotnet build runtime/ByzantineNaval.csproj -c Release --no-restore
```

The tests expect sibling `shcde-script-extender` source for the terrain/direction enum definitions.

## Small in-game review after installation

Use a **fresh disposable single-player map** with a broad area of sea and a headland. No passenger
test yet. A paused editor does not advance simulation ticks, so queued commands wait until simulation runs.

1. Place one existing placeholder ship on clear sea with its editor button or F9 fallback. Attempt
   another placement on a river and on land: both should be refused. No new art is expected.
2. Select the ship and right-click a distant sea tile. If it moves, record this as the normal-command result.
3. If right-click does nothing, keep the ship selected, hover that same sea tile and press
   **Ctrl+Alt+F10**. This queues a direct sail command. A success here with a failed right-click means
   movement works but native mouse-command dispatch needs a separate fix.
4. During movement, send another direct sea destination. Watch for a one-tile jump or wrong turn.
5. **Ctrl+Alt+F11** stops selected owned ships after their current tile transition. Restart sailing.
6. Try a land/river target and a disconnected patch of sea. The command should be rejected and the
   old route cancelled. Sail around the headland without the anchor crossing land.
7. **Ctrl+Alt+F12** requests a selected-ship state snapshot. Retain the resulting `ByzantineNaval.log`
   before another launch truncates it. It is beside the installed plugin DLL.
8. Check a normal land catapult remains unchanged. Repeat basic sailing with Dhow and Cog.

The log should show `queued`, `before order`, `plan`, periodic `progress`, then `arrived` (or a
specific rejection/stall). A loaded plugin or written plan alone is not a pass. If no ticks advance,
fix the test's paused state before diagnosing a stuck unit.

## Known limits / next steps

- Hull clearance, inter-ship collision reservations and swept turns are **not implemented**. The
  planner still follows a point with diagonal corner protection. Do not enlarge/release ships yet.
- Native execution and right-click dispatch require the above test; no end-to-end success is claimed.
- No new crew/weapon/ship models, graphics, dock production, naval AI or naval damage rules in this build.
- Save/load clears sailing orders. Passenger manifests remain experimental. Do not use a transport save
  to test this movement candidate. A dedicated transport repair is N-04, after movement proof.
- Single-player only. A game update with a different native binary disables the ship hooks for re-audit.

Deploy tooling: `runtime/install.ps1 -DryRun` builds and describes the changes without installing.
`runtime/install.ps1` installs only when authorized and refuses while the game is running. It archives
the previous naval plugin outside the active plugins folder, verifies hashes and fingerprints other mods.
