# Ship movement and engineer requirement fix

Version 0.1.3 replaces the installed 0.1.1 ships; these are the same Dromon, Dhow and Cog editor entries, not a separate prototype.

**PASS, deployed 2026-10-02:** run `20261002-165848` verified the exact installed DLL built from commit `5676d51a84360c4f257fdd401508f6d878ff9293`. See [the validation record](MOVEMENT_0.1.3_VALIDATION.json) for its SHA-256 and native evidence. All three ships sailed from `(405,405/412/419)` to `(430,412)`, then returned to `(401,401)`. The native query reported zero engineers required for ships and two for the stock Catapult. Retarget, complete Stop interpolation, land/river rejection and shared-tile registration also passed. 7,405 offline routing/state assertions passed separately.

**Use:** select the existing ships and right-click a sea destination. No engineers or diagnostic hotkeys are required.

## Changes

- `EngineInterface.TroopSelection` now routes owned tagged ships' map orders into their sea planner. Right-click works; the game's classic left-click mode is also handled. Native selection remains in use. Other units retain the original handler.
- Native missing-engineer query `0x198780` returns zero for live registered ships only. The original query still handles ordinary siege equipment. No engineer units or fabricated crew pointers are added.
- `FatControler.getChimpActionText` reports `At anchor` or `Sailing` for registered ships, instead of the carrier's siege status.
- Native movement still consumes the packed path and updates positions, facing and tile registration. No coordinate teleport loop is used.
- Corrected the unavailable field to a **16-bit** write at unit `+0x29C`. The following word at `+0x29E` is the native tile occupant link, despite the SE struct exposing both as one uint. Clearing that uint could lose occupants when ships shared a tile.
- Stop trims future path steps and preserves an unfinished tile transition, including native pending-stop state 5.

The native DLL is pinned to SHA-256 `FBCB93195FC7EFCA9BDAC5204852EFDD76F9818F59A6711750D77C9CEF2831E2`; the crew hook additionally verifies its live entry bytes. Script Extender remains 2.12.0.

## Reproduce the native test

With the user's game closed, run `powershell -NoProfile -ExecutionPolicy Bypass -File runtime/test-headless.ps1` after installing the build. It starts the actual game executable with `-batchmode`, hidden, using the existing installed mods. It refuses an existing game process, checks that its own process has no window, and stops only that process on failure/timeout. It never sends physical mouse/keyboard events.

The fixture creates an unsaved disposable editor map and deterministic sea terrain. It selects the three ships through the Script Extender's native selection gesture, calls the **real managed mouse-order entry point** with a mapped tile, and waits for the native executor to move them. It also checks a native tribe return order, shared-tile linked-list integrity, mid-route retarget, Stop, rejected land/river orders, all four empty engineer slots, zero required crew, ship status text, and an unchanged ordinary Catapult requiring two engineers.

Full logs and native position samples are in `runtime/test-output/<run>/`. The final validation record is kept beside this document. This test covers the managed input boundary, not a physical desktop click or a visual screenshot review.

## Scope still unfinished

Transport is experimental and disabled. Hull-size collision clearance, ship combat, docks, fleet AI, multiplayer and visual polish are separate tasks. The current route tests the ship's anchor tile, not the full visible hull. Existing save identities use the same registry as earlier versions; save/load regression is not covered by this movement fixture.
