"""Source check for the native movement fixture (0.2.9.11, FWP-COINST-01 / APIShared #200 acceptance).

RED on 0.2.9.3 (392e429: Preview-only speech hook, direct Start-Process launch). 0.2.9.4 (342c47b) is RED
on the 0.2.9.5 checks: the ship-cursor check aborted before the speech and 0x195F4B checks (rig N1 runs
run-20261204-025203 and -025654), and no line said which answer set the cursor. 0.2.9.5 (9afb9ad) is RED
on the 0.2.9.6 checks: its synthetic hover made no reachability query on that rig (trail=none, naval=0;
run-20261204-031952) yet failed the cursor, the ground-route check ran before any release, and the direct
EngineInterface.LoadSaveFile left APIShared's AiMilitary without its prepared state and the simulation
without ticks. 0.2.9.6 (6be8ec3) is RED on the 0.2.9.7 checks: its only judged ship order ran on painted sea
(PCL 1, args 1/1/1/0), the post-load order on the rebuilt table was not judged, Pathfinding's own Shift queue
failed the native-waypoint check (run-20261204-040212) and the sea-cleanup control aborted the run without
diagnostics (run-20261204-041046). 0.2.9.7 (7a50526) is RED on the 0.2.9.8 check: it judged post-load speech by the
pre-load controls although no voice post of any type reached the observer after the reload (run-20261204-045109).
0.2.9.8 (a675dde) is RED on the 0.2.9.9 check: nothing measured whether results outside Naval's witness sites
or other 0xDB650 callers stay native (#202, Serpens66). 0.2.9.9 (b00c77f) is RED on the 0.2.9.10 check: its census
saw outside=0 over a whole no-SerpsMods run (run-20261204-052847), and nothing showed it could see an outside caller.
0.2.9.10 (f00f6c8) is RED on the 0.2.9.11 check: the census existed only inside the AI-free movement fixture, whose
natural outside count was 0 (run-20261204-061517). GREEN on 0.2.9.11.
Usage: py -3 runtime/tests/check_headless_fixture.py
"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(rel):
    path = ROOT / rel
    return path.read_text(encoding="utf-8") if path.exists() else ""


launcher = read("test-headless.ps1")
speech = read("src/HeadlessSpeechObserver.cs")
bindings = read("src/HeadlessObserverBindings.cs")
fixture = read("src/HeadlessMovementTest.cs")
failures = []


def need(ok, text):
    if not ok:
        failures.append(text)


code = re.sub(r"<#.*?#>", "", launcher, flags=re.S)
need("Start-Process" not in code and "-batchmode" not in code,
     "test-headless.ps1 must not start the game itself (CONVENTIONS section 10)")
need("tools\\selftest\\run_headless.ps1" in code and "'-Scenario', 'N1'" in code and "'-GamePath'" in code,
     "the movement fixture must be delegated to the maintained runner's N1 scenario with -GamePath")
need("[string]$GameDir" in code, "test-headless.ps1 must take -GameDir")
need(speech.index("UnitVoiceObserverBinding.TryCreate") < speech.index("new Hook(") if "new Hook(" in speech and
     "UnitVoiceObserverBinding.TryCreate" in speech else False,
     "speech observer: UnitVoiceEvents first, the Preview GenerateSpeech hook only as fallback")
need("if (voices != null)" in speech and "return;" in speech.split("if (voices != null)")[1].split("}")[0],
     "with UnitVoiceEvents bound the Preview hook must not be installed")
need("object[] args = { ownerGuid, RegistrationId, null, callback, null, null, 0 };" in bindings,
     "UnitVoiceEvents registration must be Post-only (null Pre)")
need('Enum.Parse(binding.Scope, "AllQueries")' in bindings and "if (returnRva != Rva) return;" in bindings,
     "broker observer: AllQueries, filtered to the target return RVA")
need(not re.search(r"Observe<T>\(ref T query\)[^}]*return\s+[^;]", bindings, re.S),
     "the broker observer returns nothing (cannot change a result)")
need("MoveStagerReturnRva = 0x195F4B" in fixture, "fixture targets the move stager return 0x195F4B")
stages = [fixture.find(f"if (stage == {n})") for n in (10, 30, 31, 32, 33, 2, 3)]
need(all(i >= 0 for i in stages) and stages == sorted(stages),
     "speech controls (stages 30-33) must run between the spawn (10) and the first ship order (2)")
need("stage = 30;" in fixture and "stage = 2; next = now + 2; return;" in fixture.split("if (stage == 33)")[1].split("if (stage == 2)")[0],
     "the spawn stage must go to the controls, and the controls back to the ship order")
for line in ("SPEECH-ROUTE", "SPEECH-CONTROL unit=archer", "SPEECH-CONTROL unit=catapult", "SPEECH-OBSERVABLE",
             "SPEECH-SHIP-ORDER", "SPEECH-LAND-ORDER", "BROKER-ROUTE"):
    need(line in fixture, "machine-readable trace line missing: " + line)
need("speech.Accepted" not in fixture, "the 0.2.9.3 Preview-only speech counters must be gone")
need("if (harnessDriven)" in fixture and "else Application.Quit();" in fixture,
     "under the harness the driver, not the fixture, ends the game")
need('ReachabilityRoute.StartsWith("sea reachability route: broker"' in fixture,
     "the broker observer may register only on Naval's broker route")
# 0.2.9.5: pre-order checks are recorded, never abort before the ship order; diagnostics per ship hover.
pre_order = fixture.split("CheckMovementCursor(true);")[1].split("ClickMove(targetX, targetY);")[0] if "CheckMovementCursor(true);" in fixture else ""
need("Require(" not in pre_order, "between the ship-cursor check and the first ship order nothing may abort (Check, not Require)")
stage3 = fixture.split("EvaluateShipOrder();", 1)[1].split("shipOrderChecked = true;")[0] if "EvaluateShipOrder();" in fixture else ""
need("CheckReleaseCursor(targetX, targetY, true);" in stage3 and "Check(input.GroundRouteChecks > 0" in stage3,
     "0.2.9.6: the first release judges the sea cursor and the ground-route check runs after it")
cursor = fixture.split("private void CheckMovementCursor(bool ships)")[1].split("private void Finish(")[0] if "private void CheckMovementCursor(bool ships)" in fixture else ""
ship_part = cursor.split("continue;")[-1] if "continue;" in cursor else ""
need("if (evaluated) Check(agrees," in ship_part and "Require(" not in ship_part and "HOVER-NOT-EVALUATED" in ship_part,
     "a ship hover is judged only when it made a reachability query; otherwise HOVER-NOT-EVALUATED")
need("CURSOR-SHIP at=" in ship_part and "input.ConnectivityChecks - checksBefore" in ship_part and "cursorBroker.Counts" in ship_part
     and "input.LastAnswer" in ship_part, "each ship hover logs CURSOR-SHIP with Naval's answer and the 0x8F1C4 broker result")
need("CursorFlagReturnRva = 0x8F1C4" in fixture and "CURSOR-ROUTE" in fixture, "cursor observer targets return 0x8F1C4 and logs its route")
finish = fixture.split("private void Finish(bool passed, string details)")[1].split("done = true;")[0] if "private void Finish(bool passed, string details)" in fixture else ""
need("checkFailures.Count > 0" in finish and "passed = false;" in finish, "any recorded check failure makes the final verdict FAIL")
need("hoverTrail?.Record(true);" in ship_part and "finally { hoverTrail?.Record(false); }" in ship_part and "hoverTrail.Trail" in ship_part
     and "if (!recording) return;" in bindings and "TrailLimit" in bindings,
     "the all-sites trail records only during a ship hover probe and is bounded")
need("IdFor(rva)" in bindings and 'rva == 0x195F4B ? RegistrationId' in bindings,
     "broker observers register one id per site, keeping the 0x195F4B id")
# 0.2.9.6: release cursor checks at land and river, stock load route, restored-voyage progress.
need("CheckReleaseCursor(380, 410, false" in fixture and "CheckReleaseCursor(430, 401, false" in fixture
     and "CURSOR-RELEASE at=" in fixture, "land and river releases must be judged by their release cursor")
need("LastReleaseCursorFile = LastCursorFile;" in read("src/ShipNativeNavigation.cs"), "the release cursor is captured at the release")
need("EngineInterface.LoadSaveFile(" not in fixture and "EditorDirector.instance.loadSaveGame(header.filePath, header.standAlone_filename, header);" in fixture
     and "EditorDirector.instance.stopGameSim();" in fixture and "Require(Director.instance.SimRunning" in fixture,
     "the save must be loaded through the stock in-game route and leave a running simulation")
load = fixture.split("var header = MapFileManager", 1)[1].split("stage = 18;")[0] if "var header = MapFileManager" in fixture else ""
need(load != "" and "lock (" not in load, "the stock load runs without the engine lock")
need("RESTORED-VOYAGE tile=" in fixture and "LOAD-ROUTE stock" in fixture, "restored voyage progress and the load route are logged")
need("SHIP-ORDER-PCL ship_tile_pcl=" in fixture and "args={Volatile.Read(ref LastPlayer)}" in bindings,
     "the ship order logs the native tile PCLs and the 0x195F4B query arguments")
# 0.2.9.7: judged post-load order, recorded sea-cleanup check with diagnostics, Pathfinding-aware Shift queue.
stage23 = fixture.split("else if (stage == 23)", 1)[1].split("else if (stage == 24)")[0] if "else if (stage == 23)" in fixture else ""
need("EvaluatePostLoadOrder();" in stage23 and "POSTLOAD-ORDER target=" in fixture and "postLoadMark = speech.Ledger.Mark;" in fixture,
     "the first order on the reloaded world is judged (POSTLOAD-ORDER) before the Shift click")
post = fixture.split("private void EvaluatePostLoadOrder()", 1)[1].split("private string Positions()")[0] if "private void EvaluatePostLoadOrder()" in fixture else ""
need("Check(speechVerdict" in post and "Check(brokerVerdict" in post and "Require(" not in post and "ship_tile_pcl=" in post
     and "if (input.FallbackRoute)" in post and "NOTE expected under fallback" in post,
     "the post-load order is recorded with Check (a NOTE under the documented fallback) and logs the tile PCLs")
need("Require(NativeUnit.Alive(seaCleanupControl) == null" not in fixture and "SEA-CLEANUP control=" in fixture
     and "Check(stray == null" in fixture and "input.WatchUnitId = seaCleanupControl;" in fixture,
     "the sea-cleanup control is a recorded check with diagnostics")
need("if (WatchUnitId != 0 && id == WatchUnitId) CountWatched(id);" in read("src/ShipNativeNavigation.cs"),
     "native terrain validation of the watched stock unit is counted")
need('Chainloader.PluginInfos.ContainsKey("Pathfinding_Serp")' in fixture and "if (!pathfindingQueue) Require(both" in fixture
     and "SHIFT-QUEUE owner=" in fixture, "with Pathfinding_Serp loaded the Shift queue is judged by the visited destinations")
# 0.2.9.8: post-load speech is judged only after a post-load stock control proved it observable.
stage41 = fixture.split("else if (stage == 41)", 1)[1].split("else if (stage == 22)")[0] if "else if (stage == 41)" in fixture else ""
need("postLoadSpeechObservable = speech.Ledger.Mark > postLoadControlMark;" in stage41 and "SPEECH-POSTLOAD-CONTROL" in stage41
     and "stage = 40;" in fixture and "!postLoadSpeechObservable && ship.Total == 0" in post,
     "post-load ship-order speech is judged only when a post-load archer control reached the observer")
need("SHIFT-FIRST-LEG requested=405,425" in fixture and "Chebyshev(mover->r_CurrentTilePositionX, mover->r_CurrentTilePositionY, firstBerthX, firstBerthY) <= 1" in fixture,
     "the Shift queue's first leg is judged at the berth Naval planned for it")
# 0.2.9.9: outside-scope census and 0xDB650 scope counts at Finish.
need("ReportCallerScope();" in finish and "E2610-OUTSIDE-SCOPE" in fixture and "DB650-SCOPE answered=" in fixture
     and "if (!pathfinding)" in fixture and "BrokerResultObserver.ScopeCensus" in fixture,
     "Finish reports the outside-scope census (judged without Pathfinding) and the 0xDB650 scope counts")
need("if (Rva == ScopeCensus)" in bindings and "OutsideChanged" in bindings
     and "if (inputDepth > 0) GroundRoutePassInInput++; else GroundRoutePassOutside++;" in read("src/ShipNativeNavigation.cs"),
     "the census splits witness and outside queries, and 0xDB650 pass-throughs are counted")
# 0.2.9.10: positive control for the census.
need("E2610-OUTSIDE-CONTROL direct_calls=3" in fixture and "Check(seen == 3" in fixture
     and "CallReachabilityEntryForTest" in read("src/ShipNativeNavigation.cs"),
     "the census proves it sees outside callers with direct 0xE2610 control calls")
# 0.2.9.11: the same census in any session with -naval-reachability-census (for S5 with AI lords).
census_mode = read("src/HeadlessReachabilityCensus.cs")
plugin_src = read("src/NavalPlugin.cs")
need('internal const string Flag = "-naval-reachability-census";' in census_mode
     and "if (input == null || !Environment.GetCommandLineArgs().Contains(Flag)) return null;" in census_mode,
     "the census mode exists only with -naval-reachability-census")
need("BrokerResultObserver.ScopeCensus" in census_mode and "REACHABILITY-CENSUS-CONTROL" in census_mode
     and "census.OutsideCountFor(-1)" in census_mode and "Application.quitting" in census_mode,
     "census mode: scope census, return-RVA -1 positive control, periodic and quit lines")
need("HeadlessReachabilityCensus.Create(navigation);" in plugin_src and "reachabilityCensus?.Tick();" in plugin_src,
     "the census mode is created in Naval's LibraryLoaded start-up and ticked by the per-frame driver")
# 0.2.11.1: one land release on the reloaded world (natural PCL 0 sea).
need("POSTLOAD-LAND-RELEASE ship_tile_pcl=" in fixture and "else if (stage == 44)" in fixture
     and "CheckReleaseCursor(380, 410, false);" in fixture.split("else if (stage == 44)", 1)[-1]
     and "Ship moved after the post-load land order" in fixture,
     "a post-load land release must read the refusal cursor and leave the ship in place")
# 0.2.11.2: pre-reload land/river releases are not judged with Pathfinding loaded (painted sea shares land PCL 1).
need("CheckReleaseCursor(380, 410, false, !PathfindingLoaded);" in fixture and "CheckReleaseCursor(430, 401, false, !PathfindingLoaded);" in fixture
     and "if (judged) Check(agrees," in fixture and "NOT-JUDGED (painted sea with Pathfinding_Serp" in fixture,
     "pre-reload land/river releases are reported, not judged, when Pathfinding is loaded; the post-reload release stays judged")
# 0.2.11.4 (#202): an unrelated 0xE2610 caller (stock single-unit move to another land component) in the same session.
need("else if (stage == 45)" in fixture and "GameUnitManagerAPI.Instance.MoveToTile(controlArcher, IslandX, IslandY, 0);" in fixture
     and "OUTSIDE-CALLER-MOVEHERE" in fixture and "OUTSIDE-CALLER-INPUT" in fixture and "OUTSIDE-CALLER-SUMMARY" in fixture
     and "Check(navalDelta == 0," in fixture and "Check(outsideCallerNatural > 0," in fixture
     and "if (!pathfinding) Check(outsideCallerChanged == 0," in fixture and "OUTSIDE-CALLER bound=false" in fixture,
     "after the post-load land release the fixture exercises an unrelated 0xE2610 caller, requires natural queries, "
     "no Naval transform call during the stock move and (without Pathfinding) unchanged results; skipped on the legacy route")
if failures:
    print("FAIL check_headless_fixture:\n  " + "\n  ".join(failures))
    raise SystemExit(1)
print("PASS check_headless_fixture: launch only through run_headless.ps1 N1 with -GameDir; UnitVoiceEvents Post-only "
      "speech observer with Preview fallback; AllQueries 0x195F4B broker observer; stock speech controls before the ship "
      "order; SPEECH-/BROKER- trace lines; harness-owned exit; 0.2.9.5 recorded pre-order checks (CHECK-FAIL, final FAIL) "
      "with CURSOR-SHIP diagnostics and a 0x8F1C4 observer; 0.2.9.6 release-cursor judging, HOVER-NOT-EVALUATED, "
      "stock load route and RESTORED-VOYAGE progress; 0.2.9.7 POSTLOAD-ORDER, SEA-CLEANUP and SHIFT-QUEUE; 0.2.9.8 SPEECH-POSTLOAD-CONTROL; 0.2.9.9 E2610-OUTSIDE-SCOPE and DB650-SCOPE; 0.2.9.10 E2610-OUTSIDE-CONTROL; 0.2.9.11 -naval-reachability-census mode; 0.2.11.4 OUTSIDE-CALLER stage")
