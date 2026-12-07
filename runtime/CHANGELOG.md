# ByzantineNaval changelog

Every change gets its own version and entry, released or not. Versions live in three places that
install.ps1 cross-checks: `ByzantineNaval.csproj` (`<Version>`), `info.json` and `src/NavalPlugin.cs`.

## 0.2.11.4 - 2026-12-07 (movement fixture: an unrelated 0xE2610 caller in the same session; fixture only)

- Production behavior is unchanged. `ShipNativeNavigation.BrokerTransformCallsForTest` and the census snapshots are test-only reads.
- Why: APIShared #202, Serpens66 2026-12-04: "a fixture with the owned-ship rule active while at least one of the unrelated reachability callers is exercised". N1 so far had no natural outside queries (`natural_outside=0` in every run), and the S5 census had AI callers but no ships.
- New stages 45 to 47, after the post-load land release, on the reloaded world (natural PCLs), with owned ships still selected:
  - `OUTSIDE-CALLER-MOVEHERE`: a stock single-unit move (SE `MoveToTile`, native MoveHere 0x196280) sends the mainland archer to the island tile 420,411. For different path components MoveHere calls 0xE7C40 (return 0xE7EC1 inside) or 0xE2610 at return 0x196528. Logs the tile PCLs, the plan, the natural callers seen in that synchronous window and how often the broker invoked Naval's transform (CHECK: 0).
  - `OUTSIDE-CALLER-TICKS`: what the move pipeline queried in the next 2 s.
  - `OUTSIDE-CALLER-INPUT`: the same target through the real input path with the archer selected.
  - `OUTSIDE-CALLER-SUMMARY`: CHECK natural queries > 0; without Pathfinding also CHECK unchanged results (report-only with Pathfinding, like E2610-OUTSIDE-SCOPE).
- On the legacy route (no broker census) the stage is skipped with `OUTSIDE-CALLER bound=false`.
- Tests: `check_headless_fixture.py` covers the stage; `HeadlessObserverBindingTests` covers the window deltas. Release build 0 warnings and 0 errors against the rig references and APIShared 417c523. Offline suite 35,023 assertions PASS (APIShared 0.84.0 legacy, 417c523 and ed0c11c broker).

## 0.2.11.3 - 2026-12-04 (movement fixture: fallback cost is a NOTE; compiled and offline-tested, not staged: line parked)

- Production behavior is unchanged. `ShipNativeNavigation.FallbackRoute` is a test-only read.
- Why: confirmation run-20261204-084619 on 0.2.11.2, with APIShared ed0c11c, Landscape themes 0.4.2.3 and the SerpsMods develop pack (without Bugfixes and QoL).
  - The fallback was detected: the `sea reachability FALLBACK` warning was logged, and the route was DispatcherBoolean only.
  - Pathfinding logged 0 MOD_FAILUREs (load positions: Naval #21, Pathfinding #34, LT #35), and Landscape themes started.
  - The pre-reload land releases were NOT-JUDGED, and the post-reload land release read 172/65 error=-10 (PASS).
  - The only FAILs were the documented fallback cost: refusal speech after the reload and 0x195F4B 0/0.
- On the fallback route those two post-load results are now logged as `NOTE expected under fallback: ...` instead of `CHECK-FAIL`, so the run works as a regression check. On the full route they stay judged.
- Tests: source checks pass. Release build has 0 warnings and 0 errors (against APIShared 417c523). Offline suite: 35,027 PASS. Not staged or run on the rig: that waits for a released APIShared with #202.

## 0.2.11.2 - 2026-12-04 (Pathfinding detection that does not depend on load order; pre-reload land releases not judged with Pathfinding; PROPOSED, staged, not installed)

- Why: two rig runs on 0.2.11.1 with Landscape themes 0.4.2.3 and the SerpsMods develop pack (without Bugfixes and QoL).
  - run-20261204-080040 (APIShared ed0c11c) took the LEGACY route although Pathfinding was installed, and Pathfinding logged 4 MOD_FAILUREs.
    - Naval decides its route inside LibraryLoaded while the chainloader is still loading plugins. Naval's route line is LogOutput L3306, before `Loading [Pathfinding 0.1.18]` at L3833.
    - So `Chainloader.PluginInfos` did not contain the later Pathfinding yet.
  - run-20261204-075307 (APIShared 417c523, full route) shows the result that matters: with Pathfinding active, the post-reload land release at 380,410 reads 172/65 error=-10 (PASS).
- Detection: an installed Pathfinding now also counts when `Pathfinding.dll` is found under `BepInEx.Paths.PluginPath`, so the answer no longer depends on load order. The broker query and `PluginInfos` stay.
- Fixture: with `Pathfinding_Serp` loaded, the pre-reload land and river releases are logged with `verdict=NOT-JUDGED (painted sea ...)` instead of failing.
  - Pathfinding's 0xE2CA0 replacement authorizes equal positive regions, and the painted sea shares land's PCL 1. Those releases read 107 on both Naval routes (075307 full, 080040 legacy).
  - The post-reload release on natural PCL 0 sea stays judged.
- Tests: source checks updated. Offline suite 35,027 assertions PASS. The plugin compiles against 417c523 with 0 warnings and 0 errors.

## 0.2.11.1 - 2026-12-04 (no load-order dependency on Pathfinding; post-load land-release check; PROPOSED, staged, not installed)

- Why: rig run-20261204-073226 ran 0.2.11 on APIShared ed0c11c with the SerpsMods develop pack (without Bugfixes and QoL), on the fallback route.
- 0.2.11's soft `BepInDependency("Pathfinding_Serp")` moved Pathfinding from load position #38 to #23, ahead of Landscape themes.
  - Both need native 0xD90D0: Landscape themes guards and detours it itself, and APIShared's `Pathfinding.TileRefresh` broker needs it for Pathfinding. Whoever loads first wins.
  - With Pathfinding first, Landscape themes failed with "Native terrain observer site already patched", and every map kept the stock ground.
  - The earlier order explains Pathfinding's three init failures in every previous rig run. The rig probe logged `RIG_APISHARED_REFUSAL Pathfinding.TileRefresh UnexpectedBytes` at 0xD90D0 in run-20261204-063038.
- Fix: the soft dependency is removed. An installed `Pathfinding_Serp` (`Chainloader.PluginInfos`) now counts as another broker owner for the fallback rule, as well as the broker query, so no load order is forced.
- Same run: with Pathfinding fully initialized, the pre-reload land and river release cursor read valid (107/error 0). The ships did not move (Naval answered `seaReachable=False`). Cause:
  - Pathfinding's replacement of the dispatcher's tile-pair check 0xE2CA0 (called at 0x8F350) authorizes equal positive regions.
  - The fixture's pre-reload painted sea shares land's PCL 1.
- New `POSTLOAD-LAND-RELEASE` check after the Shift-queue leg:
  - one land order at 380,410 on the reloaded world, where the sea is natural PCL 0;
  - `CURSOR-RELEASE` must read 172 with -10, and the ship must not move.
- Tests: the source checks are updated, and `tests/check_pcl_broker_route.py` refuses a `Pathfinding_Serp` load dependency. Offline suite 35,027 assertions PASS. The plugin compiles against 417c523 with 0 warnings and 0 errors.

## 0.2.11 - 2026-12-04 (one line again: main 0.2.10 + Sol's Fish saves + the 0.2.9.x broker route; PROPOSED, staged, not installed)

Plan: `docs/RECONCILE_0.2.11_PLAN.md` (accepted by team-lead 2026-12-04). Branch `claude/naval-0.2.11-reconcile`.

What it merges:
- main 0.2.10, multi-stop fishing.
- The N-04b registry guards and N-14 installer retirement.
- Sol's uncommitted 2026-11-14 versioned Fish save integration and WaterMap cleanup. It came via `claude/sol-fish-save-wip`, whose tree is identical to the preserve-codex snapshot 059af68.
- The 0.2.9.1 arrow guard installed on the live game, and the 0.2.9.2-0.2.9.11 broker route and fixtures.

Route rule, the one production behavior change beyond the merged lines:
- The PclReachabilityBroker route needs both scopes, DispatcherBoolean and DispatcherCalleeBoolean (APIShared #202).
- Without the callee scope, or if its registration is refused, Naval keeps its own 0xE2610 detour, as installed in 0.2.9.1. That keeps the move acknowledgment for valid ship orders.
- Fallback, decided by team-lead 2026-12-04: when another owner already holds the broker hook (`PclReachabilityBroker.HasRegisteredForeignUnrestrictedTransform`, for example SerpsMods Pathfinding), Naval registers DispatcherBoolean only, the 0.2.9.2 route. A start-up warning, `sea reachability FALLBACK`, names the consequence: valid ship orders on natural sea can get refusal speech (rig run-20261204-050938). Reason: that beats Naval refusing start-up for Pathfinding users if APIShared 0.85.0 ships without #202.
- New soft `BepInDependency("Pathfinding_Serp")`, so Pathfinding's registration is visible when Naval decides.

Merge resolutions:
- Sol's hard `BepInDependency("APIShared_Serp", "0.54.0")` replaces the branch's soft one; it also orders LibraryLoaded.
- The project keeps Sol's compile-time APIShared reference, for VersionedSaveData. The broker binding stays reflection-only; `tests/check_pcl_broker_route.py` now checks that instead of "no APIShared reference".
- Test lists use the union of both sides.
- `test-headless.ps1` delegates to the maintained runner (SELFTEST-OWNLAUNCH-01).

Install gate: no install on the live game until a released APIShared contains #202.

Tests:
- `PclBrokerRouteTests`: legacy route for a broker without the callee scope and without another owner. Legacy route, with the DispatcherBoolean registration released, for a refused callee registration without another owner. DispatcherBoolean only with another owner. Full coverage on both builds.
- `tests/check_pcl_broker_route.py` checks the rule and the warning.
- Offline suite 35,027 assertions PASS against APIShared 0.73.4, 0.84.0, ed0c11c and 417c523, including Sol's FishingTests. The plugin compiles against ed0c11c and 417c523 with 0 warnings and 0 errors.
- APIShared minimum raised to 0.85.0 (`BepInDependency("APIShared_Serp", "0.85.0")`). Sol's versioned Fish saves read `VersionedSaveLoad.MissionSessionId`, which APIShared 0.73.4 (live) and 0.84.0 (rig cohort) lack. The merge's first compile against the rig's 0.84.0 failed with CS1061. Sol's work had declared 0.54.0.
  - Builds therefore pass `APISharedAssemblyPath` to a 0.85.0 APIShared. `stage_from_commit.py` gains `--apishared-dll` for that.
  - On an older APIShared, BepInEx skips Naval instead of failing at the first Fish save.

## 0.2.10 - 2026-10-15 (multi-stop fishing voyage; PROPOSED, not installed)

- Staged from committed source `7ff380d` to ignored `runtime/stage/0.2.10-7ff380d/`; DLL SHA-256 `8C9E7F323955E05963612DA523E0FAB1E77D326FFBDE91FB529A1A75DF442EFF`. Candidate AbiCheck `PASS: 1 assemblies link against SE 2.14.1.0; 1 warnings` (the known shared native site at 0xE2610). The installed 0.2.8 DLL and art were not touched.
- A fully crewed fishing boat now plans two or three sea stops per voyage. At each clear, reachable stop it casts, then hauls; after the final haul it returns to the Wharf and its carrier delivers the catch. The second stop must be at least eight tiles from the previous one. If no further spot can be reached, the boat returns with the catch already aboard; a blocked home berth is retried without awarding Fish again.
- Divide the existing **12 Fish per voyage** among the planned hauls, so multiple casts do not multiply Fish production. Divide the existing 480 work ticks across those stops; extra sailing adds travel time. The saved Fish data format is v3, with v1/v2 one-stop voyages loaded as one remaining cast. A persistent total-casts counter supports headless voyage evidence.
- This changes timing and catch accounting only. The installed boat still has its legacy visual; Tartane deck movement, cast/haul sprite frames, eight facings and the larger hull/Wharf footprint are separate art/runtime gates. No game install or visible test has been performed. Offline tests include v2 migration, v3 roundtrip, per-voyage yield and over-haul rejection; the native batch fixture now requires repeated casts across both deliveries.

## 0.2.9.11 - 2026-12-04 (test-only reachability census mode for scenarios with AI lords; PROPOSED, staged, not installed)

- Production behavior is unchanged. Without `-naval-reachability-census` on the command line nothing new is created.
- Why: #202 item 2 (Serpens66) asks for the unrelated reachability callers from #200. 0.2.9.10's movement fixture proved the census sees outside calls (`E2610-OUTSIDE-CONTROL seen_outside=3`). In that AI-free fixture, though, no unrelated caller ran (`natural_outside=0`, run-20261204-061517).
- `src/HeadlessReachabilityCensus.cs`: with the flag, Naval registers the same AllQueries scope census during its LibraryLoaded start-up. On the legacy route it logs `bound=false`. Naval then logs:
  - `REACHABILITY-CENSUS-ROUTE` once.
  - `REACHABILITY-CENSUS-CONTROL direct_calls=3 seen=.. changed=.. results_ok=..` once a simulation runs. The direct entry calls are filed under return RVA -1, so concurrent AI queries cannot blur the count.
  - `REACHABILITY-CENSUS reason=periodic|quit witness=.. witness_changed=.. outside=.. outside_changed=.. outside_top=.. outside_changed_top=.. db650_answered=.. db650_passed_in_input=.. db650_passed_outside=.. control_seen=n/3 control_changed=..` every 30 s and when the game quits.
- Intended run: harness S5 with 2 AI lords, Naval enabled, no SerpsMods, APIShared 417c523. The harness passes the flag through an optional switch, agreed with stress-harness. The answer for item 2 is `outside > 0` with `outside_changed=0` and `control_seen=3/3`.
- Tests: `tests/check_headless_fixture.py` RED on 0.2.9.10, GREEN here. `HeadlessObserverBindingTests` adds per-RVA outside counts. Offline suite 34,907 assertions PASS (APIShared 0.73.4, 0.84.0, ed0c11c, 417c523).

## 0.2.9.10 - 2026-12-04 (movement fixture: positive control for the outside-scope census; PROPOSED, staged, not installed)

- Production behavior is unchanged. `ShipNativeNavigation` only also exposes a test call of the patched 0xE2610 entry.
- Why: 0.2.9.9's A' run (run-20261204-052847, 417c523, no SerpsMods) PASSed with `witness=99 witness_changed=44 outside=0 outside_changed=0`.
  - The APIShared source shows the census is not structurally scoped. The entry bridge forwards every call while demand is set: `PclQueryBridge` guards only the demand byte and has no return-address filter. `Invoke`/`Apply` then notify AllQueries observers for every query. Only nested queries on the same thread skip, because `notifying` is `[ThreadStatic]`.
  - Still, nothing in that run showed the census can see an outside caller. That run had no AI lords and only short land moves.
- E2610-OUTSIDE-CONTROL: at Finish, before the census line, the fixture calls the patched entry 3 times from managed code.
  - It uses the native callers' manager `image + 0x60AD660` and first == second == 1, which returns at 0xE2641 without reading the manager.
  - These calls have no native return site, so they are never witnesses. Each must appear as exactly one outside query with result 1. Without Pathfinding, none may be changed.
  - The line also reports `natural_outside`, the outside queries before the control.
- Tests: `tests/check_headless_fixture.py` RED on 0.2.9.9, GREEN here. Offline suite 34,905 assertions PASS (APIShared 0.73.4, 0.84.0, ed0c11c, 417c523).

## 0.2.9.9 - 2026-12-04 (movement fixture: unrelated reachability callers stay native; PROPOSED, staged, not installed)

- Production behavior is unchanged. In `ShipNativeNavigation`, the 0xDB650 hook only also counts the calls it passes to native: inside owned-ship input dispatch but not at the cursor destination, and outside it.
- Why: #202, Serpens66, after the identical-fixture pair: "let's also check the unrelated reachability callers discussed in #200".
- E2610-OUTSIDE-SCOPE: a whole-run AllQueries census splits every 0xE2610 query into two groups.
  - Naval's witness sites, by the broker's own `IsDispatcherBoolean` / `IsDispatcherCalleeBoolean` flags.
  - Every other caller, counted with how many final results differ from native, and the top return RVAs for both.
  - Finish logs `E2610-OUTSIDE-SCOPE witness=.. witness_changed=.. outside=.. outside_changed=.. outside_top=.. outside_changed_top=.. judged=..`.
  - Without SerpsMods Pathfinding, `outside_changed` must be 0, recorded with `Check`. With Pathfinding loaded its own AllQueries transform may change results, so the line is reported only.
- DB650-SCOPE: `answered` (input-scope cursor destination), `passed_in_input` and `passed_outside`. Every pass-through returns the native call's result unchanged.
- Tests: `tests/check_headless_fixture.py` RED on 0.2.9.8, GREEN here. `HeadlessObserverBindingTests`: the census registers beside the other observers. It splits witness and outside queries (0x195F4B is a witness only with the callee scope) and lists changed outside sites by RVA. Offline suite 34,905 assertions PASS (APIShared 0.73.4, 0.84.0, ed0c11c, 417c523).

## 0.2.9.8 - 2026-12-04 (movement fixture: post-load speech control, post-load target, queue berth; PROPOSED, staged, not installed)

- Production behavior is unchanged; only the fixture changes.
- Why: on 0.2.9.7, run-20261204-045109 (APIShared 417c523 + nobqol pack) judged the first order after the reload on natural PCL 0 for the first time: `ship_tile_pcl=0 target_tile_pcl=0`, `args=1/0/0/0`, `b195F4B last=0/1`. Native 0xE2610 returned 0 there, and Naval's DispatcherCalleeBoolean transform made it 1.
  - The same order logged no voice post of any type (`speech=accepted=0 refused=0 other=0 hist=`). The fixture judged that silence as FAIL only because the pre-load controls had proved speech observable in the first session.
- After the restored voyage, a stock Archer order back to 376,412 (stages 40-41) logs `SPEECH-POSTLOAD-CONTROL ... observable=yes|no`. The post-load ship-order speech is judged only when that control reached the observer. Otherwise it is `UNOBSERVED`. The 0x195F4B result is judged either way.
- The post-load control also logs its own 0x195F4B result and args. A stock selection is outside Naval's owned-ship scope, so that result shows native behavior outside the scope.
- Speech window: 0.2.9.7 judged the post-load order 1 s after its click. The first order uses 3 s, and APIShared's UnitVoice registrations persist across sessions (they are only gated by the mission session). The post-load order now goes to its own sea target 421,430, on the restored voyage's path, with a 3 s window. The Shift-queue legs (405,425, then Shift 438,425) follow from there, so the ship is still under way when the Shift click lands.
- Shift queue: the first leg is judged at the berth Naval planned for 405,425, read from the unit's target tile and logged as `SHIFT-FIRST-LEG requested=405,425 berth=x,y offset=n`. It is no longer judged within 1 tile of 405,425 itself.
  - In both 0.2.9.7 runs the cog stopped at 402,421, and the hull berth moved to 408,428. In October the cog stopped at 398,414.
  - The ship reached that berth, and the queued order to 438,425 followed when it arrived. That happened on the native queue (run-20261204-045557, new=False at t604) and with Pathfinding's queue (run-20261204-045109, t619) alike. The 'skipped its first waypoint' FAIL came from that geometry, not from the queue.
- Tests: `tests/check_headless_fixture.py` RED on 0.2.9.7, GREEN here. Offline suite 34,897 assertions PASS (APIShared 0.73.4, 0.84.0, ed0c11c, 417c523).

## 0.2.9.7 - 2026-12-04 (movement fixture: judged post-load order on rebuilt PCLs, sea-cleanup diagnostics, Pathfinding-aware Shift queue; PROPOSED, staged, not installed)

- Production behavior unchanged. `ShipNativeNavigation` only also counts how often native terrain validation (0x182EE6) reached one watched stock unit (`WatchUnitId`, test-only), and how often on PCL 0.
- Why: two rig runs on 0.2.9.6.
  - run-20261204-040212: APIShared 417c523 plus the nobqol pack.
  - run-20261204-041046: develop ed0c11c, no pack.
  - Both ran the stock load correctly. The restored voyage arrived and simulation ticks advanced.
  - Both judged the only ship order on painted sea, which keeps the land PCL until a load rebuilds the table: `SHIP-ORDER-PCL 1/1`, `args=1/1/1/0`. Native 0xE2610 returned 1 there, so #200's refusal cannot occur. The order after the reload, on the rebuilt table, was not judged.
  - With Pathfinding loaded, the Shift click left no native queued waypoint. Pathfinding's `ExtendedShiftCommandQueueRuntime` hooks the native waypoint append and holds queued orders itself.
  - Without the pack, the stock Catapult placed on sea was still alive after the restored voyage, and the run aborted there without diagnostics.
- POSTLOAD-ORDER: the first order on the reloaded world (405,425) is judged like the first order. The line carries speech, the 0x195F4B result and `args=player/first/second/mode`, and the ship and target tile PCLs. Failures are recorded with `Check`. If its PCL is 0, an A/B over APIShared 417c523 and ed0c11c is the real negative control for #202.
- SEA-CLEANUP: the stock Catapult on sea is a recorded check. If it is still alive, the line logs its tile, PCL, flags, whether it is a registered ship, type, owner, the native validations of that unit and how many of them saw PCL 0.
- SHIFT-QUEUE: with `Pathfinding_Serp` loaded, the line names Pathfinding as the queue owner and lists the native waypoints. The native-waypoint requirement is skipped, and stage 25 judges whether the ship visits 405,425 and then 438,425. Without Pathfinding, the native-waypoint requirement still applies.
- Tests: `tests/check_headless_fixture.py` is RED on 0.2.9.6 (5 findings) and GREEN here. Offline suite 34,897 assertions PASS (APIShared 0.73.4, 0.84.0, ed0c11c, 417c523).

## 0.2.9.6 - 2026-12-04 (movement fixture: cursor judged at real releases, stock save load route, restored-voyage progress; PROPOSED, staged, not installed)

- Production behavior unchanged. `ShipNativeNavigation` only also keeps the cursor state of the latest owned-ship release (`LastRelease*`) for the fixture.
- Why: 0.2.9.5 on the rig (run-20261204-031952, APIShared 417c523 + SerpsMods develop pack) showed:
  - Every synthetic ship hover made no reachability query at all: Naval was not consulted, there was no 0xDB650 check, and the broker trail was empty. So its cursor 107 is the dispatcher's default, not an answer.
  - The real input releases in the same run gave 172/65 error=-10 at land 380,410 and at the shore/river targets, and 107/0 error=0 at sea. There is no route coverage gap.
  - The restored-voyage stage then timed out. The fixture loaded its save with a direct `EngineInterface.LoadSaveFile` from the running editor world. APIShared's mission lifecycle has no managed load operation for that call: unloading the old map ends the editor session mid-load, AiMilitary clears its prepared record, and `OnLoaded` fails ("Early AI military save preparation did not execute"). After the load, simulation ticks never advanced (harness count 9508 at the load and at the end).
- Cursor: each ship hover is judged only when it made a reachability query (Naval consulted, a 0xDB650 check, or a broker trail entry). Otherwise `CURSOR-SHIP ... verdict=HOVER-NOT-EVALUATED`. The cursor is now judged at the releases (`CURSOR-RELEASE at=x,y expect=valid|invalid ... verdict=PASS|FAIL`, recorded with `Check`):
  - the first sea order at 435,412: 107, no -10;
  - the land order at 380,410: 172 with -10;
  - the river order at 430,401: 172 with -10.
- The ground-route check moved from before the first order to after its release.
- Load: the stock in-game route that harness scenario S5 uses. In order: unpause, `EditorDirector.stopGameSim`, clear `Platform_Multiplayer.gameMembers`, `EditorDirector.loadSaveGame` with the parsed header, `InitObjectiveGoodsPanelDelayed`. It runs on the main thread without the engine lock, and the fixture requires a running simulation afterwards. The pre-load Stop is unchanged. It logs `LOAD-ROUTE stock loadSaveGame ...`. The save call is unchanged.
- Stage 21 logs `RESTORED-VOYAGE tile=.. moving=.. index=.. sim_tick=.. paused=..` every 5 s, so a timeout shows how far the restored ship got.
- 0x195F4B arguments: in runs A and B the native result there was already 1 (`last=1/1`; B has no callee scope and Pathfinding's broker transform was disposed). Native 0xE2610 returns `first` when both components are equal and 0 when either is 0. The stager passes the unit tile's PCL as the second argument. So whether a ship order can meet the #200 refusal depends on the components.
  - `BROKER-195F4B` now ends with `args=player/first/second/mode` of the last query.
  - The order logs `SHIP-ORDER-PCL ship_tile_pcl=.. target_tile_pcl=..` from the native PCL table (0x50EC690).
- Tests: `tests/check_headless_fixture.py` is RED on 0.2.9.5 (7 findings) and GREEN here. Offline suite 34,897 assertions PASS (APIShared 0.73.4, 0.84.0, ed0c11c, 417c523).

## 0.2.9.5 - 2026-12-04 (movement fixture keeps judging the ship order after a ship-cursor mismatch, and logs which answer set the cursor; PROPOSED, staged, not installed)

- Production behavior is the same as 0.2.9.3 and 0.2.9.4. Only the test-only movement fixture (`-naval-movement-test`) changed.
- Why: rig N1 runs A (APIShared PR #202, `417c523`) and B (develop `ed0c11c`) with SerpsMods develop `906021c` (pack without Bugfixes and QoL) both stopped at the stage-2 ship-cursor check: ships hovering land 380,410 showed cursor 107/0 error=0 where the check needs 172. That ended the fixture before the first ship order, so the speech and 0x195F4B checks it exists for were never judged (run-20261204-025203, run-20261204-025654). The check is right. October's legacy-route passes showed 172/65 error=-10 there, which only the input dispatcher's block at 0x8F3DA writes, after the move flag set from the direct E2610 call returning to 0x8F1C4 stays 0. Which later step turns the flag on in that stack is the open question. Candidates are 0xE2CA0 (called at 0x8F350) and 0xE9D90/0xE9FF0, which Pathfinding detours, and the 0xEA23B call inside 0xE9FF0 that stays native on the broker route.
- Recorded checks: the ship-cursor checks and the ground-route check between the speech controls and the first ship order now record `CHECK-FAIL <message>` and continue. `Finish` turns any recorded failure into a final FAIL that lists every message (`CHECK-FAIL xN: ... | <details>`). Everything else still aborts as before, including the stock/mixed-selection cursor control.
- Diagnostics: every ship hover logs `CURSOR-SHIP at=x,y expect=valid|invalid cursor=file/frame error=e naval=<Naval answers computed> answer=<last ship answer> ground=<0xDB650 checks> b8F1C4=<calls/ones/zeros/others last=original/current> verdict=PASS|FAIL reason=<ship answer reason>`. `b8F1C4` comes from a second AllQueries broker observer filtered to return 0x8F1C4, which is registered only on Naval's broker route and never changes a result. `trail=` lists every broker query made during that hover probe as `<return rva>:<original>><final>` (at most 48, then `+N`). It comes from a third AllQueries observer that records only while a ship hover probe runs. Its route is logged as `CURSOR-ROUTE`. Observers now register one id per site (`naval-test-<rva>-observer`, `naval-test-any-observer`; 0x195F4B keeps `naval-test-195f4b-observer`).
- The self-test harness parses only `SPEECH-` and `BROKER-195F4B` lines, so the new lines are not read by it and its N1 mapping is unchanged.
- Tests: `tests/check_headless_fixture.py` is RED on 0.2.9.4 (8 findings) and GREEN here. `tests/HeadlessObserverBindingTests.cs`: the 0x8F1C4 observer and the trail register beside the 0x195F4B one in the broker's own registry (ed0c11c and 417c523). Each site observer counts only its own site's final result, and the trail records only while recording, stops at its limit and counts the rest.

## 0.2.9.4 - 2026-12-03 (movement fixture judges ship-order speech again; launch only through the maintained runner; PROPOSED, staged, not installed)

- Production behavior is the same as 0.2.9.3. Only the test-only native movement fixture (`-naval-movement-test`) and its launcher changed. It is the acceptance check for FWP-COINST-01 / APIShared #200: a valid ship order gets the acknowledgment, not refusal speech.
- Speech observer (`src/HeadlessSpeechObserver.cs`, `src/HeadlessObserverBindings.cs`): the 0.2.9.3 observer hooked ByzantinePreview's managed `HopliteAudioRuntime.GenerateSpeech`. When APIShared provides UnitVoiceEvents, Preview takes its APIShared voice route and installs no 0x3BC0 detour (shcde-byzantine-mod runtime/preview/src/HopliteAudioRuntime.cs:88-90, `InstallApiShared`). That method then never ran, so stage 3 could not see any speech. The fixture now registers a Post-only `APIShared.Audio.UnitVoiceEvents` callback by reflection. It reads `Context.Source.RequestedUnitType` and `Situation`: `Move`/`MoveDistant` count as acknowledgment, `MoveUnreachable` as refusal. The Preview hook is kept only as the fallback when UnitVoiceEvents is absent or refuses the registration.
- Speech controls run first, after the ships spawn and before the first ship order. A stock Archer at 376,412 is ordered to 374,416, and a second stock Catapult at 378,418 to 376,422. The fixture records `SPEECH-CONTROL` lines and `SPEECH-OBSERVABLE yes|no`. That answers whether unit speech is observable at all under `-batchmode -nosound`, and whether the Catapult type (39, the ship carrier) is attributed.
- First valid ship order (stage 2 to 3): `SPEECH-SHIP-ORDER ... verdict=PASS|FAIL|UNOBSERVED` for type 39 in that window. Unfiltered counts and a type histogram are logged too, in case APIShared reports a different requested type. `BROKER-195F4B ... verdict=PASS|FAIL|NOT-REACHED|UNBOUND` comes from an AllQueries `PclReachabilityBroker` observer filtered to return 0x195F4B. It registers only on Naval's broker route and never changes a result. AllQueries rather than DispatcherCalleeBoolean, so the same fixture reads the site on a broker without the callee scope (the A/B negative control). The fixture fails if speech is observable and the order was not acknowledged, or if any observed 0x195F4B result was 0. Unobservable speech is reported as `UNOBSERVED`, never PASS. The later land order logs `SPEECH-LAND-ORDER` (informational: whether native refuses that by speech is [unverified]).
- Under the self-test harness (`-byz-selftest` present), the fixture writes its result and leaves the exit to the harness driver instead of calling `Application.Quit()`.
- `test-headless.ps1` no longer launches the game. Its direct `Start-Process -WindowStyle Hidden` on the user's desktop had no private desktop, install lock, runner lock, memory floors or restore, which breaks shcde-byzantine-mod CONVENTIONS.md section 10. `-Scenario movement` now delegates to `shcde-byzantine-mod/tools/selftest/run_headless.ps1 -Scenario N1 -GamePath <GameDir>` (new `-GameDir`, plus `-WorkLogClaim`, `-TimeoutSeconds`, `-EvidenceRoot`, `-DryRun`, `-Detach`, `-ByzantineRepo`). The N1 scenario needs self-test harness 0.1.33 or later. The fishing, shore-audit and shipyard-audit fixtures are refused until they get a maintained-runner scenario. That includes `test-fishing-candidate.ps1`, which calls them.
- Tests: `tests/HeadlessObserverBindingTests.cs`. The classifier and ledger windows are checked. UnitVoiceEvents resolves Post-only against APIShared 0.73.4, 0.84.0, ed0c11c and 417c523, and a Post built from the real types reaches the ledger. The broker observer runs in the broker's own registry for ed0c11c and 417c523: it counts only 0x195F4B, sees the final result after a transform, never changes it, does not count as an unrestricted transform, and sets the callee flag only on 417c523. `tests/check_headless_fixture.py`: RED on 0.2.9.3, GREEN here. Offline suite 34,877 assertions PASS. The in-game fixture itself is unrun.

## 0.2.9.3 - 2026-12-03 (move acknowledgment through APIShared's dispatcher-callee scope; PROPOSED, staged, not installed)

- Branch `claude/naval-0.2.9.3-callee-scope` from 0.2.9.2 (`461af8b`), which contains 0.2.9.1 (`51139a4`, installed). It must merge into naval main together with both.
- FWP-COINST-01, APIShared issue #200: Serpens66 asked to keep `DispatcherBoolean` limited to its eight direct calls and to add an opt-in scope for verified dispatcher-callee calls, starting with 0x195F4B. APIShared draft PR #202 adds `PclReachabilityScope.DispatcherCalleeBoolean`. Its first site is the move stager 0x195E30's acknowledgment check at return 0x195F4B. When the loaded APIShared has that scope, Naval registers the same transform there as well (id `naval-ship-sea-reachability-callee`, order 0, enabled with the first registration after the hook transaction commits). That restores the 0.2.9.1 answer at 0x195F4B, so a valid ship order should again take the acknowledgment branch. The broker rechecks that site's CALL and consumer bytes. Naval's answer still applies only inside its own 0x8C5F0 scope (owned ships only, single player).
- Without the scope (APIShared develop 0.85.0 at `ed0c11c`), or if the broker refuses the second registration, Naval behaves as 0.2.9.2 did: `DispatcherBoolean` only, and 0x195F4B stays native. It does not fall back to its own 0xE2610 detour, because APIShared already owns that entry once the first registration succeeds. Without the broker at all (APIShared 0.73.4, 0.84.0), the 0.2.9.1 legacy route runs unchanged.
- The route line now names the scopes: `sea reachability route: broker (APIShared <v> PclReachabilityBroker, scopes DispatcherBoolean + DispatcherCalleeBoolean, ids naval-ship-sea-reachability + naval-ship-sea-reachability-callee); no 0xE2610 entry detour`. In the reduced case it reads `... scope DispatcherBoolean only, id naval-ship-sea-reachability; move acknowledgment 0x195F4B stays native: <reason>); ...`.
- Still native on every broker route: the other nine callee sites from #200 (B7273, B7394, C2227, E7EC1, EA23B, 181EE0, 181F22, 181F60, 181F9A). APIShared admits each only after its CALL, consumer and context audit.
- Tests: `tests/PclBrokerRouteTests.cs` now runs the production registration code (`PclBrokerRoute.TryCreate(binding, ..., register)`) against the broker's own registry for every DLL in `NAVAL_APISHARED_BROKER_DLL` (';'-separated). With develop `ed0c11c`, Naval answers at exactly the eight witnesses and differs from 0.2.9.1 at the ten callee sites. With the PR #202 build (`417c523`), it answers at nine sites (the eight plus 195F4B), at most once per query, and differs at the other nine. A refused callee registration keeps the DispatcherBoolean route. Disposal drops native demand. `tests/check_pcl_broker_route.py`: RED on 0.2.9.2, GREEN here. Offline suite: 34,817 assertions PASS against APIShared 0.73.4 (installed) and 0.84.0 (release ZIP, sha256 a4e05878...) on the legacy route, and against ed0c11c and 417c523 on the broker route.

## 0.2.9.2 - 2026-12-03 (0xE2610 through APIShared's reachability broker when present; PROPOSED, staged, not installed)

- Branch `claude/naval-0.2.9.2-pcl-broker` from the installed 0.2.9.1 (`51139a4`, branch `claude/naval-0.2.9.1-arrow-guard`). It must merge into naval main together with `51139a4`.
- FWP-COINST-01: Naval's own entry detour at 0xE2610 made SerpsMods Pathfinding 0.1.16 refuse its hooks (`Command detour prefix changed: E2610`, rig run-20261128-143027). When the loaded APIShared exposes `APIShared.Pathfinding.PclReachabilityBroker` with scope `DispatcherBoolean` (APIShared develop 0.85.0, PR #168), Naval now registers its ship answer there (owner `ByzantineNaval`, id `naval-ship-sea-reachability`, order 0, enabled after the hook transaction commits) and installs NO detour and no prologue check at 0xE2610. The binding is by reflection only (`src/PclBrokerRoute.cs`): the DLL still has no APIShared reference, so it loads and passes AbiCheck with APIShared 0.73.4 and 0.84.0, which lack the broker. Without the broker, or when the broker refuses the registration, the 0.2.9.1 path runs unchanged (same Verify, same four detours plus the inline hook).
- One new log line names the route: `sea reachability route: broker (APIShared 0.85.0.0 PclReachabilityBroker, scope DispatcherBoolean, id naval-ship-sea-reachability); no 0xE2610 entry detour` or `sea reachability route: legacy 0xE2610 entry detour (broker unavailable: <reason>)`. The existing `native navigation extension: ...` line is unchanged.
- New soft `BepInDependency("APIShared_Serp")`: APIShared already loads first; this pins it, because the broker accepts registrations only inside APIShared's LibraryLoaded startup patch window.
- The 0x8C5F0 dispatcher logic, the 0x459D0 cursor target, the 0xDB650 ground-route answer and the 0x182EE6 terrain branch are unchanged. `Reachable` was split: the input-scope answer (`InputScopeReachable`, same code and cache) now serves the legacy detour, the broker transform and the 0xDB650 hook.
- Known gap of the broker route (static, CrusaderDE.dll FBCB9319; not yet seen in game): the 0.2.9.1 detour answered EVERY 0xE2610 call while Naval's dispatcher scope was active. Besides the eight direct calls in 0x8C5F0 (the broker's DispatcherBoolean witnesses), that includes ten boolean calls in seven direct callees of 0x8C5F0 (returns B7273, B7394, C2227, E7EC1, EA23B, 181EE0, 181F22, 181F60, 181F9A, 195F4B). The broker route leaves those native. 0x195F4B is the move stager 0x195E30's acknowledgment check (NATIVE_MOVEMENT_INTEGRATION.md: speech categories 6/10/9): native 0xE2610 returns 0 whenever a component argument is 0 (sea), before its bookkeeping at 0xE2660, so on the broker route a valid ship order is expected to take the refusal-speech branch while the move itself still queues. Closing it needs APIShared to admit that call site (upstream change, Serpens's approval).
- Tests: `tests/PclBrokerRouteTests.cs` binds the production code against the real APIShared 0.73.4 and 0.84.0 DLLs (legacy route chosen, reason logged) and a 0.85.0 build with the broker sources of develop `ed0c11c` (contract bound; the static TryRegister outside LibraryLoaded refuses and Naval falls back; in the broker's own registry Naval's transform runs at exactly the eight witnesses with the 0.2.9.1 answer, never outside input scope, and differs from 0.2.9.1 at exactly the ten callee sites). `tools/audit_e2610_scope.py` regenerates `tests/fixtures/e2610_call_scope_FBCB9319.json` (84 direct E2610 calls, 18 in 0x8C5F0's static scope, all boolean consumers; 84 indirect transfers in scope are unresolved). `tests/check_pcl_broker_route.py`: RED on 0.2.9.1, GREEN here. Offline suite 32,045 -> 32,762 assertions with `NAVAL_APISHARED_BROKER_DLL` and `NAVAL_APISHARED_LEGACY_DLLS` set (without them the broker part prints SKIPPED).

## 0.2.9.1 - 2026-11-27 (ships immune to ordinary arrows; PROPOSED, staged, not installed)

- Release branch `claude/naval-0.2.9.1-arrow-guard` from 0.2.9 (`28e003b`, the staged candidate for the installed 0.2.8), so it carries only 0.2.9 plus this change; main's 0.2.10 fishing voyage and later N-04 work are not in it. Merge the commit into main before the next main release.
- N-15 (author, 2026-10-05: "I'd like for the ships to be invulnerable to arrows. It's pointless to have enemy archers shoot at them I think."): an ordinary arrow (SE `ProjectileType.ArcherArrow`, 0x1) now deals no damage to a registered ship of any kind, including the fishing boat. `ShipController` subscribes `UnitR3EventHooks.OnUnitTakeProjectileDamageEx` and, in the Pre phase, for a registered ship outside multiplayer, sets `Damage` to 0 when the new `ShipArrowGuard` says so; the Extender writes that value back into the native damage register (SE v2.14.6 BulkUnitDetours.cs:96-110). Crossbow and ballista bolts, siege rocks, fire and melee keep their native damage, so ships stay destructible. Other installed projectile writers only scale a positive value and return 0 unchanged, so 0 holds in any subscription order.
- Archers can still choose a ship as a target (native target selection is unchanged), and whether Arab archers and horse archers fire `ArcherArrow` is [unverified]; both are open in N-15.
- Log: `hook installed: UnitR3EventHooks.OnUnitTakeProjectileDamageEx (Pre); ordinary arrows deal no damage to ships (N-15)` at startup and `arrow blocked: ship ...` for the first eight blocks, then every 500th.
- Tests: `tests/ShipArrowGuardTests.cs` (offline suite) and `tests/check_ship_arrow_guard.py` (source check: RED on 0.2.9, GREEN here). The Fish contract check pins 0.2.9.1.

## 0.2.9 - 2026-10-11 (ship spawn owner guard; PROPOSED, staged, not installed)

- Ship placement (`ShipPlacement.TrySpawn`, reached from the spawn hotkey and the map-editor click) no longer turns a local player id outside 1..8 into player 1. When the requested owner was not a player, 0.2.8 used `Math.Max(1, GetLocalPlayerId())`, so with no local slot the ship was created for player 1. SE v2.14.1 `GamePlayerManagerAPI.GetLocalPlayerId` returns the native slot unchecked (GamePlayerManagerAPI.cs:1600-1604) and `GameNetworkAPI.GetLocalPlayerId` returns -1 when no slot is known (GameNetworkAPI.cs:1278-1299). The owner now comes from the new `ShipSpawnOwner`: the requested owner if it is a player, else the local id if it is a player, else refuse with one `not placed` warning and spawn nothing. Players are 1..8 as in SE (`MAX_PLAYERS = 8`, GamePlayerManagerAPI.cs:103; `IsPlayerIdValid`, :1176-1178). No new per-tick work; multiplayer placement stays refused as before. Framework finding U-37 (naval part); naval row N-20.
- The other `GetLocalPlayerId` callers in `src` were re-checked: each range-checks 1..8 (Granary and Market panels, ship commands, Wharf `CanAfford`) or compares with a unit or event owner (ship selection, Wharf placement events). `tests/check_ship_spawn_owner.py` lists them, so a new caller fails until it is reviewed.
- Tests: `tests/ShipSpawnOwnerTests.cs` adds 76 offline assertions (suite 32,017) and `tests/check_ship_spawn_owner.py` checks the source. Both are RED against 0.2.8 (the source check on the 0.2.8 export, the offline test with the helper mutated back to the clamp) and GREEN here. The in-game hotkey path is unverified.
- `tests/check_fish_market_contract.py` pins 0.2.9; its comment no longer says the KillSwitch preloader patches Assembly-CSharp (its Patch body is empty, SE v2.14.1 KillSwitchPatcher.cs:160).

## 0.2.8 - 2026-10-11 (Fish Market hash source fix; INSTALLED, author QA pending)

- Installed 2026-10-11 22:42 by the guarded installer after a dry run (game closed, install lock): DLL D4A83D4B -> A8CDE536, info.json 9DE64A73 -> 9D4A434D, rollback `BepInEx/plugins_archive/abi-migration-20261011-224235`, local receipt `art/fishing/review/install_receipts/20261011-224235.json`, whole-install AbiCheck `PASS: 28 assemblies link against SE 2.14.1.0; 5 warnings.`; `installed.json` recorded by `record_install.py` with a fresh official SE currency receipt (2.14.1 CURRENT).
- Fix the Fish Market extension refusing to start at every launch since 0.2.7 (`[NAVAL] Fish Market extension disabled; fishing and ships continue: System.ArgumentException: Path is empty`, launches at 17:28 and 20:49; the 20:49 log was the cdt-gh5 windowless self-test run 5, install journal 20:48:02 to 21:07:46). The UI contract check hashed `typeof(MainViewModel).Assembly.Location`, which is empty in game because Assembly-CSharp is loaded from memory when the SE KillSwitch preloader targets it (its Patch body is empty, SE v2.14.1 KillSwitchPatcher.cs:160; `LogOutput.log` line 11; `BepInEx.cfg` DumpAssemblies and LoadDumpedAssemblies are false). It now hashes `Managed/Assembly-CSharp.dll` through `BepInEx.Paths.ManagedPath`. The on-disk file already equals the existing pin `bc8b6a39...`, so no re-pin. Shared framework finding FWP-D1-02 (naval part); naval row N-19.
- `tests/check_fish_market_contract.py` now refuses any `Assembly.Location` read in `runtime/src` and requires the panel's on-disk path: RED on the 0.2.7 source, GREEN here. Offline suite 31,941 assertions pass; the native Market behaviour is unchanged and still needs the author's in-game test.

## 0.2.7 - 2026-10-11 (Fish Market candidate; INSTALLED, author QA pending)

- Promote the European-mackerel 48×32 icon into embedded normal/hover Fish art. The native Granary food report uses this icon; the Market Food and Prices panels gain a Fish entry in their existing grid.
- Manual Fish buying and selling now use the native trade panel and a separate, owner-checked Fish ledger. The prototype price is 4 gold to buy and 2 gold to sell one Fish; ordinary orders are 5 and Shift orders 25. The transaction plans the whole lot across live Granaries, then changes stock and gold together. No Fish ID enters the game's fixed native goods arrays.
- Native Buy/Sell and arrow commands are held only during a validated Fish selection and restored on exit. The Market extension loads after Medium armor; the old read-only Fish overview returns if the extension disables itself. Installed from commit `7d4273a` under the shared lock; whole-install AbiCheck passed 26 assemblies with five pre-existing warnings. The game was not launched; author UI QA remains pending.
- Fish is still not edible, in native ration/variety calculations, or shown as a world Granary pile. The 100-Fish-per-Granary cap is still provisional and separate from native capacity. Those requirements remain open.

## 0.2.6 - 2026-10-09 (Fish stock identity and overview; INSTALLED, author QA pending)

- Fish stock now saves the owning player with each Granary ID. Version-one Fish saves load and adopt the live Granary owner; deleted or captured Granaries discard their old Fish instead of exposing it to another player.
- Add read-only Fish counts to the native Granary food report and Trading Food overview, using the existing placeholder Fish icon. The selected Granary still shows its own count and explicitly says Fish is not yet edible. These displays need author review in game.
- The opt-in native Fishing test now records the Granary's real stack capacity and food fields for the next capacity/consumption adapter. Fish remains a separate 100-per-Granary ledger; actual shared capacity, trading, consumption, food variety and AI are **not implemented**.
- Installed from `e577c06` with a guarded receipt and whole-install ABI PASS (25 assemblies, five pre-existing warnings). The native fishing fixture wrote PASS for paid construction, two deliveries and save/load; its launcher timed out after PASS because Unity did not quit. See `docs/incidents/2026-10-09_FISHING_TEST_COMPLETION.md`. The read-only GUI still needs the author's visual test.

## 0.2.5 - 2026-10-09 (strict Dock occupancy audit; PROPOSED, not installed)

- Strengthen the opt-in native Dock probe: it now requires a nonzero global ID, actual native structure occupancy on both land and sea halves, a corrected player owner, a walkable land access tile, and full-hull clearance at spawn and the first sailing step after construction.
- The previous 0.2.4 staging bundle is superseded. No game installation or headless test has been performed for this source.

## 0.2.4 - 2026-10-09 (shipyard production ledger; PROPOSED, not installed)

- Add a one-slot paid order ledger keyed by the stable Dock global ID. Blocked berths and failed spawns retain payment and order; save/load does not debit twice; cancellation, demolition and capture refund once.
- The ledger is offline-tested but not connected to a native building or UI. The 0.2.3 Dock audit remains opt-in and unrun; ordinary gameplay retains the installed 0.2.2 behaviour until a guarded update.

## 0.2.3 - 2026-10-09 (Dock carrier audit candidate; PROPOSED, not installed)

- Add an explicit batch-only native Dock probe for all four coast orientations. It searches a loaded map for the mixed 7×7 footprint, asks the unmodified native builder to place each Dock mapper, then records building identity, owner correction and land access. Ordinary sessions do not invoke it.
- Extend `test-headless.ps1` with `shipyard-audit` and require a map path. No shipyard button, recruitment or production was enabled. This is a carrier feasibility gate, not a playable shipyard.
- The Script Extender currency gate passed on 2026-10-09 against official stable v2.14.1 and the installed 2.14.1 assembly. Build and offline geometry tests pass; native probe execution and author QA are pending.

## 0.2.2 - 2026-10-08 (Wharf access candidate; INSTALLED, author QA pending)

- Reject fishing sites whose fixed native Hunter entrance is water or disconnected from the owner's Keep. On a south-facing shore, keep one land access tile between the 3×3 carrier and the sea berth.
- Scope visibility restoration and bounded diagnostics to assigned Wharf workers before boarding; the native worker walk still needs the author's visual review.
- Port the source's mapper and simulation references to the installed ByzantineSdk on official Script Extender 2.14.1. No Script Extender or other plugin is changed by this source commit.
- Offline shoreline regression and ABI/build checks pass. Guarded install passed whole-install ABI verification. Native placement, actual entrance connectivity and visible walking remain unverified pending the author's test.

## 0.2.1 - 2026-10-04 (shoreline placement repair)

- Resolve a Fishing Wharf click on shore or adjacent sea to an unoccupied 3×3 land worker carrier and a full-clearance sea berth, without shrinking the 69-cell ship footprint.
- Override only the armed Fishing Wharf placement preview; the paid native Hunter creation still validates the actual land footprint. Preserve ordinary Hunter behavior.
- Native headless tests cover water-side paid placement, two Fish deliveries and save/load. A read-only audit loaded the author's Archipelago map: 10 of 23 previously rejected shoreline clicks resolved, and native Hunter construction at one resolved site produced a walkable worker entrance. The building still uses temporary Hunter art.

## 0.2.0 - 2026-10-04 (Fishing Wharf prototype)

- Add a Food-menu Fishing Wharf button, five-worker civilian fishing voyage, Iolla boat atlas, and separate saved Fish count in the selected Granary. Fish is a storage placeholder, not consumable food.
- Preserve ordinary Hunters and military ships; validate paid coastal placement and actual save/load headlessly.

## 0.1.6 - 2026-10-03 (native movement integration)

- Retain complete native input cycles, move acknowledgment and destination markers. Remove gameplay mouse diversion and cursor-art substitution.
- Extend native cursor target resolution and both land-connectivity checks for owned ship movement, using the same full-hull sea planner as execution. The second siege-only ground BFS was the cause of the author's latest blocked orders.
- Invoke the existing native outside-land-component group mover for ship-only tribes, preserving waypoint records and initializing uncrewed carriers correctly.
- Restore sailing state from native saved paths; do not discard active interpolation at load.
- Extend the native terrain-validity branch for ships on sea, preventing the stock outside-land-navigation despawn after PCL rebuilding. Ordinary land units retain the original cleanup.
- Replace synthetic-sea acceptance fixtures with actual native terrain painting. Record modern/classic input, speech, markers, hull collision, save/load and queued-waypoint outcomes in `docs/NATIVE_MOVEMENT_INTEGRATION.md`. Historical synthetic-fixture passes are not proof of real-sea functionality.

## 0.1.5 - 2026-10-02 (fixed round multi-tile hull)

- Use a radius-four disk rasterized to 69 cells in a 9x9 box, unchanged by heading. Keep current art.
- Validate the full hull for placement, route search and shoreline cursor feedback; plan groups into separate berths.
- Check native movement at RVA 0x1855A0 before it advances, including the swept area of diagonal moves and other ships' in-flight reservations. Preserve native tile linked lists and ordinary units.
- Wait/replan under congestion, bounded by the existing stall limit. Reject incompatible old arrangements safely; no automatic teleport/deletion.
- Add offline continuous sweep coverage, narrow-channel and ship detour tests; expand the real headless fixture. See `docs/HULL_0.1.5.md` for verified deployment and remaining limits.

## 0.1.4 - 2026-10-02 (sea movement cursor)

- For a selection containing only owned tagged ships, the primary map cursor uses the native movement frames over clear sea and the blocked frames over land/river.
- Reuse the existing sprite hook; do not change native land navigation, global cursor state, attack/placement cursors, mixed selections or ordinary troops.
- Extend the headless fixture to inspect the actual cursor renderer's native sprite identity, including all 16 animation frames and preservation controls. See `docs/CURSOR_0.1.4.md` for validation/deployment status.

## 0.1.3 - 2026-10-02 (engineer gate and native movement validation)

- Tagged-ship mouse-order handling, native missing-engineer query override and ship status text. Ordinary Catapults keep their native crew requirement.
- Correct the unavailable field width; preserve the adjacent native tile occupant link.
- Finish the current tile transition when native Stop has set pending-stop state 5.
- Add an opt-in windowless native-game fixture and process-owned runner, recording movement/arrival/Stop/retarget/sea-only checks and a stock Catapult control.
- See `docs/MOVEMENT_0.1.3.md` and its validation record. No art or Script Extender update.

## 0.1.2 - 2026-10-02 (initially staged; superseded by 0.1.3)

- Clear sea tiles only: reject rivers/fords, land, moat/swamp, map borders, structures and walls;
  validate both endpoints, including zero-length routes. Ignore legacy `UseRivers=true`.
- Initialize idle interpolation at the native direction-read boundary. Retarget moving ships
  from their in-flight destination, as native MoveHere does, without resetting their current interpolation.
- Add Ctrl+Alt+F10 direct sail, Ctrl+Alt+F11 stop and Ctrl+Alt+F12 state snapshot for selected
  owned ships. Commands execute on simulation ticks, check stable IDs/ownership, and expire on map changes.
- Stop discards unread path steps; invalid replacement orders cancel the previous route. Log
  native AI/crew/freeze/path fields and bounded progress. Stop after a stall or repeated native replans.
- Gate raw writes on the audited native DLL SHA-256 and key SE struct offsets. Complete remaining
  multiplayer entry-point guards; do not claim multiplayer support.
- Disable new experimental boarding by default pending the passenger spatial-lifecycle repair.
  Existing manifests remain readable. Use a fresh disposable map for this movement trial.
- Correct the A* queue to use indexed decrease-key, keeping its capacity bounded by unique tiles.
- Offline tests use the production planner/state helpers with explicit engine doubles; they check
  terrain rules, detours, path limits, 150 randomized maps against Dijkstra, retarget/stop and stalls.
  They do not load the native game and do not establish working sailing or input handling.

See `docs/MOVEMENT_0.1.2.md` for the review gate and controls. No graphics changed.

## 0.1.1 - 2026-09-27 (installed; movement not verified)

Author change: no separate "Place Ships" tab. Each ship has one button above the troop row of its
culture's existing editor tab: Cog on the European troops tab (SubMode 26 / screen 16, anchor
`ButtonBuildMEArcher`), Dhow on the Arabian troops tab (29 / 12, `ButtonBuildMEArabBow`), Dromon
above the Byzantine row of ByzantineUnits (51 / 20, shown only while its public
`ByzantineEditorMenuApi.IsAvailable && IsActive`, read through reflection; absent plugin = no Dromon
button, logged once, F9 still spawns one). The Bedouin tab gets no ship. Buttons use the row's
native `BTN_Building` style and width, 55 px high, at the anchor's x and y - 50 (the HUD clip
`Rect(-147,-50,496,150)` shows exactly 50 px above `BuildMenuGrid`); `[Editor] ButtonOffsetX/Y`,
`ButtonHeight` in the config. `EditorTab.cs` replaced by `EditorButtons.cs`.

## 0.1.0 - 2026-09-27 (staged, not installed, not tested in game)

Milestone 1, ship part, built from docs/NAVAL_FEASIBILITY.md hooks H0-H7.

- Carrier: `CHIMP_TYPE_CATAPULT` (39, sprite file GM 62), tagged by global unit ID and kept in a
  registry saved through `ModSaveDataAPI` (`ByzantineNaval.Ships`, "NAVL" v1).
- Editor: a "Place Ships" tab beside the native troop tabs with Dromon, Dhow and Cog buttons. A
  button arms the Catapult troop tool (`MAPPER_PEOPLE_CATAPULTS` 281); the click on a sea tile spawns
  the carrier through `CreateUnitWorld` (no terrain check) and tags it. F9 (configurable) spawns the
  armed or default kind on the hovered water tile, in the editor and in a skirmish.
- Art: one atlas per ship packed by `tools/pack_ship_atlases.py` from `art/out/ship_*/final`
  (5 phases x 8 facings, 64 PPU, mask for the Unlit/TeamColour shader). A `SpriteMapping.SetBodySprite`
  hook draws the frame by facing and a bob phase on registered ships and on the editor cursor.
- Sailing: `OnTribeIssueOrderMoveHere` (Pre) plans an A* path over Sea (and river) tiles for each
  ship in the tribe, writes it into the native packed path plan and the movehere fields, sets the
  per-unit movement mode (+0x90 = 2) so the step executor accepts water tiles, and skips the native
  order. A land target sails to the nearest water tile and unloads there. `OnUnitMoveHere` (Pre)
  re-plans the game's own requests for a ship on water and refuses land tiles.
- Boarding: troops right-clicked onto or beside an own ship walk to the shore next to it and board
  on arrival (per-ship capacity, default 10): hidden (+0x64), unavailable (+0x29C), unselectable,
  parked on the ship tile every tick. Unload puts them on free land around the target. A destroyed
  or deleted ship kills its passengers (configurable) or puts them ashore.
- Session: single-player gate, re-apply on `OnStartMap`/`OnLoadSave` Post, clear on unload.
- Log: every hook install and every spawn, order, plan, board, unload, arrival and loss goes to
  `BepInEx\plugins\ByzantineNaval\ByzantineNaval.log` (truncated per game start) and the BepInEx log.
- Scripts: `install.ps1 -DryRun` / `install.ps1`, `rollback.ps1`; replaced folders go to
  `BepInEx\plugins_archive\`. Build: 0 warnings against Script Extender 2.10.4.
