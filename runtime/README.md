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

## Proposed versioned Fish persistence

This source candidate moves the private Fishing Wharf save transport to
`APIShared.Savegames.VersionedSaveData`. It remains PROPOSED and uninstalled.
Fish stock, voyages, saved RNG, crew and boat cargo remain the private Naval
state; this change performs no shared-storage import and changes no Fish capacity.

The plugin now requires APIShared **0.85.0** or a compatible later build (0.2.11 merge, 2026-12-04:
`VersionedSaveLoad.MissionSessionId` is absent from the installed 0.73.4 and the rig's 0.84.0; this work first
declared 0.54.0). Older APIShared builds lack these contracts and cannot run this candidate.
Deployment therefore needs a separately qualified paired framework upgrade;
there is no soft fallback. Builds accept `APISharedAssemblyPath` to select the
qualified assembly. Its default is the installed `APIShared_Serp/APIShared.dll`
under `GameDir`, so qualification must explicitly override that default today.

With `General.Enabled` and `Fishing.Enabled` enabled at startup, Naval
registers `ByzantineNaval.Fisheries` once before the first load. With fishing
disabled, it registers no Fish handler and does not rewrite old Fish records.
When enabled, this managed save owner survives missing fishing art, native
controller initialization failure and controller disposal. Such failures no longer
remove the save handler. Explicit fishing fixtures also require this startup switch.

The same save key now contains a version-1 envelope with one known `state` entry.
The payload remains the existing Fish binary format: new captures write version 3,
and its existing version-1/version-2 load rules remain unchanged. The legacy reader
validates the entire old blob, including trailing bytes, before accepting it.
Gameplay saves and editor maps are both in scope. Unknown envelope entries remain
owned and preserved by APIShared. This record does not newly opt into multiplayer
`SimulationRelevant` agreement; that policy and critical-writer enrollment remain
separate work.

`Prepared` binds the exact positive `VersionedSaveLoad.MissionSessionId` before
publishing fully decoded private dock identities. Archive callbacks can precede
queued lifecycle notifications: a queued Before for the same attempt preserves
its payload, and an older Before, Start or End cannot erase the replacement.
Start also requires the notification to match freshly read lifecycle `Current`
and rejects replay. No previous native world is read by persistence preparation.

Several genuine archive windows, including nested loads, can share one mission
attempt. The latest valid pending `Prepared` replaces the managed payload;
`Loaded` acknowledges the matching accepted attempt/status without reapplying it.
APIShared's registry owns actual archive callback pairing; the attempt ID is not
an archive-generation token. Association `0` is unknown and closes Fish exposure
and capture rather than borrowing `Current`, a filename or an earlier payload.

Normal fishing ticks, paid placement, tagging, trade and capture require accepted
archive completion and a matching successful managed start. Blank editor creation
can explicitly start empty without an archive; an ordinary new game cannot.
Exact failure/end revokes exposure and capture while retaining managed bytes and
the terminal attempt identity, so delayed notices cannot revive it. APIShared
suppresses its loader's nested unload. These are managed lifecycle guarantees;
foreign native loaders, native reconstruction/coexistence and early blank-editor
reentry are not established by the offline provider model.

Unreadable or invalid data closes Naval's mutation/capture gate. The Prepared
callback then throws so APIShared's failed-preparation handling retains the original
record, including a corrupt envelope on that path. Merely receiving `Corrupt`
does not otherwise guarantee retention. Callback isolation is not a native-load
veto; this change does not prove safe native reconstruction from unreadable tags.

**Save compatibility:** after the first successful new capture, old Naval builds
cannot read this envelope with their raw Fish parser. Rewritten saves cannot be
downgraded to those builds. Keeping the entry's inner version-3 bytes unchanged does
not preserve the old outer format. An empty new-world Fish envelope can also be
written while fishing is enabled but its native controller is absent.

The registration, handle and lifecycle session IDs provide no completed archive
origin, migration marker, cutover receipt or import authority. Protected all-record
writer integration and reader enrollment remain prerequisites for any future
private-to-shared stock handoff. No game startup, native coexistence or save/load
claim follows from the offline provider checks alone.

### Versioned Fish save and sea-path source verification (2026-11-14)

These sources combine the versioned Fish save migration with sea-path exception
cleanup. The coherent private composition passed all 32,131 assertions in the
existing Naval offline suite, a normal net481 plugin build and a one-plugin member
ABI check with zero errors and warnings. The checks compiler used 21 manual plus
two generated sources and 164 references; the plugin used 41 manual plus two
generated sources, 134 references and both original PNG resources. Qualification
used installed Script Extender 2.14.3 and the exact held APIShared 0.54 provider pair.

The production cleanup and two regression assertions are byte-identical to the
separately qualified WaterMap correction. A clearance exception still propagates
unchanged; touched search entries reset in `finally` so the next order can retry.
Fish2's runtime/test sources remain unchanged, including all save-format,
private-ledger, lifecycle and downgrade limitations described above.

Direct canonical verification is now complete: the existing suite passed 32,131
assertions, followed by a fresh canonical normal plugin build and member ABI with
zero errors and warnings. No Compile or NavalSourceRoot override was used. Checks
have 23 sources and 164 references; the fresh plugin has 43 sources, 134 references
and both original PNGs, with all 20 declared primary headers verified.

The first canonical request's restore/build returned zero, but its input-admission
audit failed because five unchanged test pins were omitted. That failed request
remains failed. A separate data-only adoption audit joined those files to genuine
earlier authority and all 201 before/after compiler-input rows. Its checks DLL was
then run successfully; no checks rebuild was claimed. The later four-step run
performed that run, fresh plugin restore/build and member ABI, all returning zero.
Retained canonical audit: `cf79e1e1`; adoption audit: `07706151`.

These are source and offline binding results, not installation or native-world
acceptance. The source remains uncommitted and uninstalled. Build this tree with
`APISharedAssemblyPath` explicitly selecting the qualified APIShared.dll: the
installed 0.9.2 default lacks the required APIs. The exact unpublished 0.54 provider
pair was used for qualification. Keep the default `NavalSourceRoot` at this
repository. Native save callbacks, world reconstruction, UI and shared-storage
cutover/import authority remain unverified. A future deployment still requires its
own release version, committed bundle and paired framework upgrade; no activation,
install receipt, version metadata or current game files changed with this work.
