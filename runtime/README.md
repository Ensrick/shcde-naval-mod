# ByzantineNaval (milestone 1 plugin)

Source 0.2.10 is **PROPOSED, staged from `7ff380d`, not installed** (2026-10-15): the Fishing Wharf's boat plans two or three separated cast/haul stops before each 12-Fish delivery. Existing v1/v2 Fish saves migrate to the v3 voyage state without multiplying their pending catch. The committed-source bundle is in ignored `runtime/stage/0.2.10-7ff380d/` (DLL SHA-256 `8C9E7F323955E05963612DA523E0FAB1E77D326FFBDE91FB529A1A75DF442EFF`); candidate AbiCheck passed against official SE 2.14.1 with one pre-existing shared-site warning. This is the voyage logic only; the author-reviewed Tartane hull, onboard fishermen and net-casting concept have not replaced the installed legacy boat sprite. Deck movement, haul/catch art, eight facings and the matching Wharf footprint remain open. The author tests the game; offline checks do not prove visible behavior.

Source 0.2.9 is **PROPOSED: built and staged from a commit, not installed** (2026-10-11): ship placement (the spawn hotkey and the map-editor click) refuses with one `not placed` warning when the local player id is outside players 1..8, where 0.2.8 spawned the ship for player 1 (framework finding U-37, ISSUES.md N-20). Offline checks only; the in-game hotkey path is unverified. 0.2.8 stays installed until the author has checked it in game.

Version 0.2.8 is **INSTALLED, author QA pending** (2026-10-11 22:42, from committed source `1af3f11`): it targets the Fish Market extension that 0.2.7 disabled at every launch with "Path is empty" (FWP-D1-02, ISSUES.md N-19) by hashing the on-disk `Managed/Assembly-CSharp.dll`. Whether the extension now starts and trades Fish in game is still the author's check. The guarded installer changed only this plugin's DLL and info.json, kept a rollback (`BepInEx/plugins_archive/abi-migration-20261011-224235`; local receipt `art/fishing/review/install_receipts/20261011-224235.json`) and passed whole-install AbiCheck; `record_install.py` verified all 20 naval files. The game was not launched.

Previous installation (2026-10-11 03:09): **0.2.7** from committed source `7d4273a`, whose Market extension never started in game (N-19): the European-mackerel icon now enters the native Market Food and Prices panels, and a separate Fish ledger backs manual 5/25-lot buy/sell actions in the native trade view. Prices are provisional (4 buy / 2 sell). The guarded installer changed only this plugin's DLL and manifest, kept a rollback, and passed whole-install AbiCheck. The game was not launched. Fish still does not affect rations or render a pile on the world Granary. The visual scale comparison under `art/fishing/review/fish_granary_native_comparison.png` is a local mockup, not a game screenshot. See `art/fishing/round11/changes.md`.

Previous installation (2026-10-09): **0.2.6** for Wharf entrance/worker visibility and the read-only Fish report. `installed.json` now records 0.2.8 on official Script Extender 2.14.1. The prior native fishing fixture wrote PASS for two deliveries and save/load, though its old launcher timed out after that result; see [the completion incident](../docs/incidents/2026-10-09_FISHING_TEST_COMPLETION.md). Fish is still not edible. The older instructions below document the sailing baseline.

Source 0.2.6 is now installed. It adds owner-aware Fish stock and read-only Fish icons/counts to the native Granary food report and Trading Food overview. These UI placements need author review. The source also retains the strict opt-in Dock carrier probe and offline-tested paid ship order ledger from 0.2.5. `shipyard-audit` runs only in explicit batch mode on a map supplied through `-AuditMap`. It does not add a shipyard to normal play. See [the one-slot shipyard contract](../docs/SHIPYARD_ONE_SLOT.md).

`install.ps1` is retired: every mode, including `-DryRun`, refuses before helper loading, builds or game access. After committing, `stage_from_commit.py` exports and builds that exact revision and emits a hash-pinned `new-files.json`. The main project's guarded `tools/abi/install_abi_migration.py` installs that two-file bundle under the game lock, preserving current ship atlases and other plugins. `record_install.py --game <game> --receipt <guarded receipt> --staging <staging.json> --se-currency <fresh official currency receipt>` verifies every installed naval file and updates this repo's canonical `installed.json`. No source build or install proves the author's visible Wharf test.

Placeholder ships on a tagged Catapult carrier for Stronghold Crusader DE. Native headless checks and
author testing confirmed sailing in 0.1.3. Version 0.1.6 replaces the incomplete mouse interception
with native input and scoped sea navigation, retaining the fixed round multi-tile hull.
Transport remains experimental and disabled; `installed.json` records the deployed version and hashes.

Start with [the current implementation plan](../docs/NAVAL_IMPLEMENTATION_PLAN.md), including the
sea-only requirement and transport audit. Earlier native evidence: `docs/NAVAL_FEASIBILITY.md`.
The old `docs/TEST_PLAN_M1.md` describes prototype behaviour and must be revised as fixes land.
The author requested deployment and evidence after reporting immobile ships and an engineer requirement.
Use only the isolated headless test; never launch a visible game or replace a running user session.

Historical sailing source: **0.1.6**. Start with [native movement integration and acceptance evidence](../docs/NATIVE_MOVEMENT_INTEGRATION.md).
The 0.1.4/0.1.5 cursor substitution and mouse diversion are superseded. Passenger boarding remains off by default.
`installed.json` records the actual installed DLL hash; the runtime fixture writes a separate PASS/FAIL and position trace.

| Path | Role |
|---|---|
| `ByzantineNaval.csproj`, `src/*.cs` | The BepInEx 5 plugin (net481). `dotnet build runtime\ByzantineNaval.csproj -c Release`, zero warnings. |
| `src/NavalPlugin.cs` | Entry point, config (BepInEx\config\ByzantineNaval.cfg), start-up after the SE's native library loads. |
| `src/ShipController.cs` | Orders, water planner hand-off, boarding, unloading, loss, save/load, session events (simulation thread). |
| `src/ShipNativeNavigation.cs` | Scoped native target/connectivity/ground-route extension and native group fallback; exact registered ships only. |
| `src/WaterMap.cs` | Water predicate and A* over tile flags in the executor's tile grid. |
| `src/NativeUnit.cs` | Raw reads/writes of the unnamed unit fields (+0x90, +0x29A, +0x29C, +0x36C, +0x3F0, +0x474). |
| `src/ShipPlacement.cs` | Editor tool arming, `PlaceMapperItem` interception, spawn hotkey. |
| `src/ShipSprites.cs`, `src/ShipArt.cs` | `SetBodySprite` hook and atlas loading. |
| `src/EditorButtons.cs`, `src/NavalDriver.cs` | One ship button above each culture's editor troop row (Dromon gated on ByzantineUnits' `ByzantineEditorMenuApi` via reflection); per-frame driver. |
| `tools/pack_ship_atlases.py` | Packs `art/out/ship_*/final` into `art/out/packed/` (atlas.png, atlas_m.png, atlas.txt, menu icons). |
| `install.ps1` | Retired compatibility command; every mode refuses. Use the guarded staging/install route above. |
| `stage_from_commit.py`, `record_install.py` | Prepare a committed-source bundle and reconcile its guarded install receipt. The main project owns locking, ABI checks, backup and journaling. |
| `rollback.ps1`, `common.ps1` | Legacy rollback helpers for historical naval receipts. Deployment uses the guarded route above. |
| `info.json`, `CHANGELOG.md` | Manifest and history; the version also lives in the csproj and `NavalPlugin.Version`. |

Install layout in the game: `BepInEx\plugins\ByzantineNaval\{ByzantineNaval.dll, info.json,
art\ship_<kind>\atlas.*, assets\menu_<kind>.png}`; the log is written next to the DLL.
