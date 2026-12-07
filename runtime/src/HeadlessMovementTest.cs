using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CrusaderDE;
using SHCDESE.API;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;
using UnityEngine;

namespace ByzantineNaval
{
    // Explicit opt-in, disposable map and save inside the test output directory; no desktop input.
    // 0.2.9.4 (FWP-COINST-01): stock-unit speech controls run first (is unit speech observable at all in
    // this launch mode?), then the ship order is judged by UnitVoiceEvents speech and by the move
    // stager's 0xE2610 input at return 0x195F4B (APIShared broker observer). Machine-readable trace
    // lines start with SPEECH- or BROKER-. Launch only through the maintained runner (test-headless.ps1).
    // 0.2.9.5: the ship-cursor and ground-route checks before the first ship order are recorded
    // (CHECK-FAIL, final verdict FAIL) instead of aborting, so the speech and 0x195F4B checks still run.
    // Each ship hover logs a CURSOR-SHIP line: Naval's answer and the broker's final result at 0x8F1C4,
    // the dispatcher's direct E2610 call that sets the cursor move flag.
    // 0.2.9.6: the ship cursor is judged at the real input releases (CURSOR-RELEASE), because the
    // synthetic hover probe made no reachability query at all on the 2026-12-04 rig stack; such a hover
    // is reported HOVER-NOT-EVALUATED instead of failing. The ground-route check moved after the first
    // release. The save is loaded through the stock in-game route (EditorDirector.loadSaveGame), not a
    // direct EngineInterface.LoadSaveFile, and the restored voyage logs RESTORED-VOYAGE progress.
    // 0.2.9.7: the first order on the reloaded world is judged like the first order (POSTLOAD-ORDER: speech,
    // 0x195F4B result/args, tile PCLs); the sea-cleanup control is a recorded check with SEA-CLEANUP
    // diagnostics; with SerpsMods Pathfinding loaded the Shift queue is judged by the visited destinations.
    // 0.2.9.8: a stock Archer order after the reload (SPEECH-POSTLOAD-CONTROL) decides whether post-load speech is
    // observable; without it the post-load ship-order speech is UNOBSERVED rather than FAIL.
    internal sealed unsafe class HeadlessMovementTest
    {
        internal const int MoveStagerReturnRva = 0x195F4B;
        internal const int CursorFlagReturnRva = 0x8F1C4;
        // 0.2.9.8: the post-load order's sea target, a tile of the restored voyage's own path (RESTORED-VOYAGE 421,430).
        private const int PostLoadX = 421, PostLoadY = 430;
        // 0.2.11.4: a tile of the painted island (land 418..423 x 407..416 inside the sea), the archer's unreachable target.
        private const int IslandX = 420, IslandY = 411;
        private System.Collections.Generic.Dictionary<int, int> outsideMark, outsideChangedMark;
        private long outsideCallerNatural, outsideCallerChanged;
        private readonly ShipController controller;
        private readonly ShipNativeNavigation input;
        private readonly HeadlessOrderInput orderInput;
        private readonly HeadlessSpeechObserver speech;
        private readonly BrokerResultObserver broker;
        private readonly BrokerResultObserver cursorBroker, hoverTrail, scopeCensus;
        private readonly string brokerRefusal, cursorRefusal;
        private readonly System.Collections.Generic.List<string> checkFailures = new System.Collections.Generic.List<string>();
        private readonly bool harnessDriven;
        private int controlArcher, controlCatapult;
        private long controlMark, shipOrderMark, landOrderMark, postLoadMark;
        private SpeechLedger.Counts archerControl, catapultControl;
        private bool speechObservable, shipOrderChecked, landOrderChecked, postLoadSpeechObservable;
        private long postLoadControlMark;
        private int firstBerthX = 405, firstBerthY = 425;
        private float shipOrderEvaluateAt;
        private string observations = "";
        private int expectedReleases;
        private readonly ShipCrewRequirement crewRequirement;
        private int controlId;
        private int seaCleanupControl;
        private int collisionMover, collisionAnchor;
        private string collisionHeldPosition;
        private string pausedPosition;
        private bool sawQueuedCorner;
        private int previousFrameRate;
        private readonly System.Collections.Generic.Queue<(int mapper, int x, int y)> fixturePaint =
            new System.Collections.Generic.Queue<(int, int, int)>();
        private readonly string result;
        private int stage, tribe;
        private int targetX = 435, targetY = 412, pass;
        private string stoppedPositions;
        private readonly int[] ids = new int[3];
        private float next, deadline, nextVoyageNote;
        private bool done;
        private Type counterType;
        internal static HeadlessMovementTest Create(ShipController controller, ShipNativeNavigation input, ShipCrewRequirement crew)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-naval-test-result");
            if (!args.Contains("-naval-movement-test")) return null;
            if (!Application.isBatchMode || index < 0 || index + 1 >= args.Length)
                throw new InvalidOperationException("Naval test requires batch mode and an explicit result path.");
            return new HeadlessMovementTest(controller, input, crew, args[index + 1], args.Contains("-byz-selftest"));
        }
        // Runs inside Naval's LibraryLoaded handler, after APIShared's: the broker accepts the observer only there.
        private HeadlessMovementTest(ShipController ships, ShipNativeNavigation mouseInput, ShipCrewRequirement crew, string path, bool harness)
        {
            controller = ships; input = mouseInput; crewRequirement = crew; result = Path.GetFullPath(path); deadline = Time.realtimeSinceStartup + 200;
            harnessDriven = harness;
            input.ObserveTestMarkers = true;
            orderInput = new HeadlessOrderInput();
            speech = new HeadlessSpeechObserver(NavalPlugin.Guid);
            // Only on Naval's broker route: on the legacy route Naval itself owns 0xE2610.
            if (input.ReachabilityRoute.StartsWith("sea reachability route: broker", StringComparison.Ordinal))
            {
                broker = BrokerResultObserver.TryCreate(PclBrokerContract.FindLoaded(), NavalPlugin.Guid, MoveStagerReturnRva, out brokerRefusal);
                broker?.Enable();
                cursorBroker = BrokerResultObserver.TryCreate(PclBrokerContract.FindLoaded(), NavalPlugin.Guid, CursorFlagReturnRva, out cursorRefusal);
                cursorBroker?.Enable();
                hoverTrail = BrokerResultObserver.TryCreate(PclBrokerContract.FindLoaded(), NavalPlugin.Guid, BrokerResultObserver.AnyRva, out _);
                hoverTrail?.Enable();
                scopeCensus = BrokerResultObserver.TryCreate(PclBrokerContract.FindLoaded(), NavalPlugin.Guid, BrokerResultObserver.ScopeCensus, out _);
                scopeCensus?.Enable();
            }
            else brokerRefusal = cursorRefusal = "legacy 0xE2610 route";
            Note("START batch-mode native integration test (complete native input cycle)" + (harnessDriven ? " under the self-test harness" : ""));
            Note($"SPEECH-ROUTE route={speech.Route} bound={speech.Bound} {speech.State}");
            Note(broker != null ? $"BROKER-ROUTE bound=true observer=AllQueries rva=0x{MoveStagerReturnRva:X} ({broker.Describe}; callee flag {(broker.HasCalleeFlag ? "present" : "absent")})"
                : $"BROKER-ROUTE bound=false reason={brokerRefusal}");
            Note(cursorBroker != null ? $"CURSOR-ROUTE bound=true observer=AllQueries rva=0x{CursorFlagReturnRva:X} trail={(hoverTrail != null ? "bound" : "unbound")}"
                : $"CURSOR-ROUTE bound=false rva=0x{CursorFlagReturnRva:X} reason={cursorRefusal}");
        }
        private void Note(string text) { NavalLog.Info("NATIVE_TEST " + text); File.AppendAllText(result + ".trace", text + Environment.NewLine); }
        private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        // A recorded failure: the fixture continues, and Finish reports FAIL with every recorded message.
        private void Check(bool ok, string message)
        {
            if (ok) return;
            checkFailures.Add(message);
            Note("CHECK-FAIL " + message);
        }
        internal void Tick()
        {
            if (done) return;
            try
            {
                float now = Time.realtimeSinceStartup;
                if (now < next) return;
                next = now + 0.25f;
                if (counterType == null) counterType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("CodeStage.AdvancedFPSCounter.AFPSCounter", false)).FirstOrDefault(t => t != null);
                if (counterType != null) foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(counterType)) if (o is Behaviour b) b.enabled = false;
                Require(now < deadline, "Timed out at stage " + stage);
                MainViewModel vm = MainViewModel.Instance;
                if (stage == 0)
                {
                    if (vm == null || !MainViewModel.viewModelLoaded || vm.HUDmain == null || vm.IngameUI == null ||
                        Director.instance == null || EditorDirector.instance == null || GameMap.instance == null ||
                        spriteLoader.instance == null || !spriteLoader.instance.spritesLoaded) return;
                    Require(!Director.instance.SimRunning, "Refusing to replace a running map");
                    Director.instance.SetWaitCursor();
                    vm.InitNewScene(Enums.SceneIDS.MapEditor);
                    EditorDirector.instance.createNewMap(160, Enums.GameModes.BUILD, false, false);
                    stage = 1; next = now + 2; Note("Created disposable editor map"); return;
                }
                if (stage == 17)
                {
                    // SaveSaveGame obtains the engine lock itself, after waiting for outstanding
                    // ticks. Do not hold that lock while its SafeToSave drain is running.
                    string save = Path.Combine(Path.GetDirectoryName(result), "moving-ship.sav");
                    Require(EngineInterface.SaveSaveGame(save, 405, 435, 405, 435), "Native save failed");
                    lock (controller.EngineLock)
                        Require(GameTribeManagerAPI.Instance.Stop(NativeUnit.Alive(collisionMover)->r_TribeId), "Pre-load Stop failed");
                    // The stock in-game Load (HUD_IngameMenu/KeyManager, as harness scenario S5 uses it): unpause,
                    // stop the simulation, clear the game members, load, then the delayed objective panel. Main
                    // thread, no engine lock held. A direct EngineInterface.LoadSaveFile bypasses the managed load
                    // operation that APIShared's mission lifecycle tracks (2026-12-04 rig, AiMilitary OnLoaded).
                    var header = MapFileManager.Instance.GetFileInfoFromFileName(save, save, 0, false);
                    Require(header != null, "The header parser returned no header for the written save");
                    int ticksBefore = Director.instance.getSimTickCount();
                    Director.instance.SetPausedState(false);
                    EditorDirector.instance.stopGameSim();
                    Platform_Multiplayer.Instance.gameMembers = null;
                    EditorDirector.instance.loadSaveGame(header.filePath, header.standAlone_filename, header);
                    MainViewModel.Instance.InitObjectiveGoodsPanelDelayed();
                    Require(Director.instance.SimRunning, "The stock load route left no running simulation");
                    Director.instance.ClearWaitCursor();
                    stage = 18; next = now + 2;
                    Note($"LOAD-ROUTE stock loadSaveGame sim_running=true tick_before={ticksBefore} tick_after={Director.instance.getSimTickCount()}");
                    Note("Saved a moving ship, stopped it, and loaded the actual native save file"); return;
                }
                lock (controller.EngineLock)
                {
                    if (orderInput.Pending) return;
                    Require(input.ReleaseCount >= expectedReleases, "Native release was not processed");
                    if (stage == 1)
                    {
                        if (!vm.IsMapEditorMode || !Director.instance.SimRunning) return;
                        // Use the real editor's sea painter, keeping its native navigation layers consistent.
                        int sea = (int)Enum.Parse(typeof(Enums.eMappers), "MAPPER_SEA");
                        // Mouse state 1 paints; state 3 is only the release. Use real terrain,
                        // not derived logic flags that the native loader reconstructs on load.
                        for (int y = 385; y <= 460; y++) for (int x = 385; x <= 460; x++)
                            if (WaterMap.InBounds(x, y)) fixturePaint.Enqueue((sea, x, y));
                        int land = (int)Enums.eMappers.MAPPER_LAND;
                        for (int y = 385; y <= 460; y++) if ((y < 418 || y > 424) && WaterMap.InBounds(450, y))
                            fixturePaint.Enqueue((land, 450, y));
                        for (int y = 407; y <= 416; y++) for (int x = 418; x <= 423; x++)
                            fixturePaint.Enqueue((land, x, y));
                        stage = 101; deadline = now + 180; return;
                    }
                    if (stage == 101)
                    {
                        // MapAction enqueues packets; let the native queue drain between small
                        // batches. Thousands of clicks in one locked tick overflow that queue.
                        for (int n = 0; n < 32 && fixturePaint.Count > 0; n++)
                        {
                            var p = fixturePaint.Dequeue();
                            EngineInterface.StartMapperItem(p.mapper);
                            EngineInterface.PlaceMapperItem(p.mapper, p.x, p.y, 1, 1, false, false, 1);
                        }
                        if (fixturePaint.Count != 0) return;
                        MainControls.instance.StopAllPlacement();
                        stage = 10; next = now + 2; return;
                    }
                    if (stage == 10)
                    {
                        Note("painted sea flags=" + GameTileManagerAPI.Instance.GetTilePropertyFlag(GameTileManagerAPI.Instance.GetTileId(405, 405)));
                        Require(WaterMap.IsWater(405, 435), "Actual sea painter failed; refusing a synthetic-flag substitute");
                        foreach (var c in ShipFootprint.Cells)
                            if (!WaterMap.IsWater(435 + c.x, 438 + c.y))
                                Note($"FIXTURE edge at {435 + c.x},{438 + c.y}: " + GameTileManagerAPI.Instance.GetTilePropertyFlag(GameTileManagerAPI.Instance.GetTileId(435 + c.x, 438 + c.y)));
                        Require(WaterMap.TryFindPath(435, 421, 455, 421, 60000, out _, out _), "Point control failed at narrow channel");
                        var channelClearance = new ShipClearance(new System.Collections.Generic.HashSet<long>());
                        Require(!WaterMap.TryFindPath(435, 421, 455, 421, 60000, out _, out _, channelClearance.Fits), "Hull fits forbidden seven-tile channel");
                        Require(WaterMap.IsWater(387, 400) && !controller.CanPlaceShip(387, 400), "Shoreline placement accepted water centre with land under hull");
                        Note("HULL planner: seven-tile channel rejected (point control succeeds); shoreline placement rejected; island prepared");
                        tribe = (int)GameTribeManagerAPI.Instance.Create(1);
                        Require(tribe > 0, "No native tribe");
                        for (int i = 0; i < ids.Length; i++)
                        {
                            int x = 405, y = 400 + i * 12;
                            Require(controller.CanPlaceShip(x, y), "Clear placement blocked");
                            Require(WaterMap.IsWater(x, y) && WaterMap.IsWater(430, y), "Sea painter did not create clear sea");
                            ids[i] = (int)GameUnitManagerAPI.Instance.CreateUnitWorld(1, 1, x * 8, y * 8, 8, eChimps.CHIMP_TYPE_CATAPULT);
                            Require(controller.TagShip(ids[i], ShipCatalog.Kinds[i], "native test") != null, "Tag failed");
                            Require(!controller.CanPlaceShip(x, y), "Repeated placement overlaps a newly created ship");
                            Require(GameTribeManagerAPI.Instance.AssignUnit(tribe, ids[i]), "Tribe assignment failed");
                        }
                        GamePlayerManagerAPI.Instance.SetSelectedChimps(ids.ToList());
                        controlId = (int)GameUnitManagerAPI.Instance.CreateUnitWorld(1, 1, 380 * 8, 410 * 8, 8, eChimps.CHIMP_TYPE_CATAPULT);
                        // An ordinary land unit on sea must retain native invalid-terrain
                        // cleanup after load rebuilds PCL. It is deliberately NOT tagged.
                        seaCleanupControl = (int)GameUnitManagerAPI.Instance.CreateUnitWorld(1, 1, 455 * 8, 415 * 8, 8, eChimps.CHIMP_TYPE_CATAPULT);
                        input.WatchUnitId = seaCleanupControl;
                        // Speech controls on land, never ordered again: a stock Archer and a second stock Catapult.
                        controlArcher = (int)GameUnitManagerAPI.Instance.CreateUnitWorld(1, 1, 376 * 8, 412 * 8, 8, eChimps.CHIMP_TYPE_ARCHER);
                        controlCatapult = (int)GameUnitManagerAPI.Instance.CreateUnitWorld(1, 1, 378 * 8, 418 * 8, 8, eChimps.CHIMP_TYPE_CATAPULT);
                        Require(controlArcher > 0 && controlCatapult > 0, "Speech control units were not created");
                        GamePlayerManagerAPI.Instance.SetSelectedChimps(new System.Collections.Generic.List<int> { controlArcher });
                        stage = 30; next = now + 2; Note("Spawned three real native ship carriers, tribe=" + tribe + "; speech controls archer=" + controlArcher + " catapult=" + controlCatapult); return;
                    }
                    if (stage == 30)
                    {
                        Require(GamePlayerManagerAPI.Instance.GetSelectedChimps().Single().UnitId == controlArcher, "Archer control selection failed");
                        controlMark = speech.Ledger.Mark;
                        orderInput.Click(374, 416); // Plain native land move; ReleaseCount counts only ship selections.
                        stage = 31; next = now + 3; return;
                    }
                    if (stage == 31)
                    {
                        archerControl = speech.Ledger.Count(controlMark, (int)eChimps.CHIMP_TYPE_ARCHER);
                        Note($"SPEECH-CONTROL unit=archer type={(int)eChimps.CHIMP_TYPE_ARCHER} {archerControl} all={speech.Ledger.Count(controlMark, null)} hist={speech.Ledger.Histogram(controlMark)} {speech.State}");
                        GamePlayerManagerAPI.Instance.SetSelectedChimps(new System.Collections.Generic.List<int> { controlCatapult });
                        stage = 32; next = now + 2; return;
                    }
                    if (stage == 32)
                    {
                        Require(GamePlayerManagerAPI.Instance.GetSelectedChimps().Single().UnitId == controlCatapult, "Catapult control selection failed");
                        controlMark = speech.Ledger.Mark;
                        orderInput.Click(376, 422);
                        stage = 33; next = now + 3; return;
                    }
                    if (stage == 33)
                    {
                        catapultControl = speech.Ledger.Count(controlMark, ShipCatalog.CarrierChimp);
                        Note($"SPEECH-CONTROL unit=catapult type={ShipCatalog.CarrierChimp} {catapultControl} all={speech.Ledger.Count(controlMark, null)} hist={speech.Ledger.Histogram(controlMark)} {speech.State}");
                        speechObservable = speech.Ledger.Mark > 0;
                        Note($"SPEECH-OBSERVABLE {(speechObservable ? "yes" : "no")} entries={speech.Ledger.Mark} archer={archerControl.Total} catapult={catapultControl.Total} route={speech.Route}");
                        observations = $"speech observable={(speechObservable ? "yes" : "no")} (archer {archerControl}; catapult {catapultControl})";
                        GamePlayerManagerAPI.Instance.SetSelectedChimps(ids.ToList());
                        stage = 2; next = now + 2; return;
                    }
                    if (stage == 2)
                    {
                        Note("Native selection=" + string.Join(",", GamePlayerManagerAPI.Instance.GetSelectedChimps().Select(s => s.UnitId)));
                        Require(GamePlayerManagerAPI.Instance.GetSelectedChimps().Length == 3, "Native selection did not include all ships");
                        foreach (int id in ids) Require(crewRequirement.ReadNativeRequired(id) == 0, "Ship still requires engineers");
                        Require(crewRequirement.ReadNativeRequired(controlId) == 2, "Ordinary Catapult engineer requirement changed");
                        var state = new EngineInterface.PlayState { in_chimp = ids[0], inchimp_n_text = 1 };
                        Require(FatControler.instance.getChimpActionText(state, false) == "At anchor", "Ship status text not wired");
                        state.in_chimp = controlId;
                        Require(FatControler.instance.getChimpActionText(state, false) != "At anchor", "Stock status text was overwritten");
                        Note("Native crew query: ships=0/0/0; ordinary Catapult=2. Ship-specific status text passed.");
                        CheckMovementCursor(true);
                        tribe = NativeUnit.Alive(ids[0])->r_TribeId; // Selection creates/reassigns the native tribe.
                        shipOrderMark = speech.Ledger.Mark;
                        broker?.Reset();
                        ClickMove(targetX, targetY);
                        shipOrderEvaluateAt = now + 3;
                        stage = 3; deadline = now + 120; Note("Issued real managed group mouse-order to 435,412; current tribe=" + tribe);
                        return;
                    }
                    if (stage == 3)
                    {
                        if (!shipOrderChecked)
                        {
                            if (now < shipOrderEvaluateAt) return;
                            EvaluateShipOrder();
                            CheckReleaseCursor(targetX, targetY, true);
                            Check(input.GroundRouteChecks > 0, "Real sea did not exercise native siege ground-route validation by the first release");
                            shipOrderChecked = true;
                        }
                        else if (speechObservable)
                            Require(speech.Ledger.Count(shipOrderMark, ShipCatalog.CarrierChimp).Refused == 0, "Valid native ship move generated refusal speech");
                        Note("NATIVE tribe destination=" + input.TribeDestinationForTest(tribe));
                        bool reached = true;
                        CheckHullSeparation();
                        for (int i = 0; i < ids.Length; i++)
                        {
                            GameUnit* u = NativeUnit.Alive(ids[i]); Require(u != null, "Ship died");
                            Require(u->r_AssignedEngineer1 == 0 && u->r_AssignedEngineer2 == 0, "Unexpected crew");
                            Require(WaterMap.IsWater(u->r_CurrentTilePositionX, u->r_CurrentTilePositionY), "Ship left sea");
                            Note($"ship={ids[i]} tick={Director.instance.getSimTickCount()} tile={u->r_CurrentTilePositionX},{u->r_CurrentTilePositionY} world={u->r_CurrentWorldPositionX},{u->r_CurrentWorldPositionY} path={u->r_PathPlanStateBitFlags} sub={u->r_MovementSubstep} index={u->r_CurrentPathPlanIndex}/{u->r_PathPlanLength} ai={u->r_AIState} frozen={NativeUnit.ReadU16(u, NativeUnit.FrozenOffset)} unavailable={NativeUnit.ReadU16(u, NativeUnit.UnavailableOffset)}");
                            reached &= u->r_CurrentTilePositionX == u->r_TargetTilePositionX && u->r_CurrentTilePositionY == u->r_TargetTilePositionY && u->r_PathPlanStateBitFlags == 0;
                        }
                        if (reached)
                        {
                            Require(NativeUnit.Alive(ids[0])->r_CurrentTilePositionX == targetX &&
                                NativeUnit.Alive(ids[0])->r_CurrentTilePositionY == targetY, "Lead ship did not reach requested group destination");
                            foreach (int shipId in ids)
                            {
                                GameUnit* parked = NativeUnit.Alive(shipId);
                                Require(NativeUnit.Chebyshev(parked->r_CurrentTilePositionX, parked->r_CurrentTilePositionY, targetX, targetY) <= 18,
                                    "Group ship did not reach a berth near the requested destination");
                                int occupant = GameTileManagerAPI.Instance.GetTileUnitId((int)parked->r_CurrentPositionTileId);
                                var occupants = new System.Collections.Generic.HashSet<int>();
                                while (occupant != 0 && occupants.Add(occupant) && occupants.Count < 20)
                                {
                                    GameUnit* other = NativeUnit.Alive(occupant); Require(other != null, "Broken native tile occupant chain");
                                    occupant = NativeUnit.ReadU16(other, 0x29E);
                                }
                                Require(occupant == 0 && occupants.Contains(shipId), "Native tile occupant chain lost a ship");
                            }
                            Require(controller.HullChecks > 0, "Native pre-step hull hook was never called");
                            Require(input.DestinationMarkerFrames > 0, "No native destination-marker output was observed");
                            Note("ARRIVED leg=" + pass + " three separate berths near " + targetX + "," + targetY + "; hullChecks=" + controller.HullChecks + " waits=" + controller.HullWaits);
                            if (pass++ == 0)
                            {
                                targetX = 401; targetY = 401;
                                expectedReleases++;
                                orderInput.Click(targetX, targetY, true);
                                Note("Returning through a complete CLASSIC left-click cycle");
                                deadline = now + 120;
                            }
                            else
                            {
                                ClickMove(430, 435); // Keep full hull away from native map-edge band.
                                stage = 4; next = now + 2; deadline = now + 60;
                            }
                        }
                    }
                    else if (stage == 4)
                    {
                        CheckHullSeparation();
                        Require(ids.All(id => NativeUnit.IsMoving(NativeUnit.Alive(id))), "Ships did not start the stop-test voyage");
                        ClickMove(430, 405); // Retarget during native interpolation.
                        stage = 5; next = now + 2; Note("Retargeted all three ships while moving");
                    }
                    else if (stage == 5)
                    {
                        CheckHullSeparation();
                        Require(GameTribeManagerAPI.Instance.Stop(NativeUnit.Alive(ids[0])->r_TribeId), "Native Stop failed");
                        stage = 6; next = now + 2;
                    }
                    else if (stage == 6)
                    {
                        CheckHullSeparation();
                        Require(ids.All(id => !NativeUnit.IsMoving(NativeUnit.Alive(id))), "Ships did not stop");
                        foreach (int id in ids)
                        {
                            GameUnit* u = NativeUnit.Alive(id);
                            Require(u->r_MovementSubstep == 8 && u->r_CurrentWorldPositionX == u->r_CurrentTilePositionX * 8 + 4 &&
                                u->r_CurrentWorldPositionY == u->r_CurrentTilePositionY * 8 + 4, "Stop left an incomplete native interpolation");
                        }
                        stoppedPositions = Positions();
                        landOrderMark = speech.Ledger.Mark;
                        ClickMove(380, 410); // Land control tile.
                        stage = 7; next = now + 2; Note("Stopped; testing land rejection at " + stoppedPositions);
                    }
                    else if (stage == 7)
                    {
                        Require(stoppedPositions == Positions(), "Ship moved after land order");
                        if (!landOrderChecked)
                        {
                            CheckReleaseCursor(380, 410, false, !PathfindingLoaded);
                            landOrderChecked = true; // Informational: whether native refuses an unreachable ship order by speech is unverified.
                            Note($"SPEECH-LAND-ORDER type={ShipCatalog.CarrierChimp} {speech.Ledger.Count(landOrderMark, ShipCatalog.CarrierChimp)} all={speech.Ledger.Count(landOrderMark, null)}");
                        }
                        GameTileManagerAPI.Instance.SetTilePropertyFlag(GameTileManagerAPI.Instance.GetTileId(430, 401), TilePropertyFlag.Sea | TilePropertyFlag.River);
                        ClickMove(430, 401);
                        stage = 8; next = now + 2;
                    }
                    else if (stage == 8)
                    {
                        Require(stoppedPositions == Positions(), "Ship moved after river order");
                        CheckReleaseCursor(430, 401, false, !PathfindingLoaded);
                        Require(crewRequirement.ReadNativeRequired(controlId) == 2, "Stock Catapult crew changed");
                        Require(NativeUnit.Alive(controlId)->r_CurrentTilePositionX == 380, "Stock Catapult moved");
                        foreach (int id in ids)
                        {
                            GameUnit* u = NativeUnit.Alive(id);
                            Require(u != null && WaterMap.IsWater(u->r_CurrentTilePositionX, u->r_CurrentTilePositionY), "Ship left sea");
                            Require(u->r_AssignedEngineer1 == 0 && u->r_AssignedEngineer2 == 0 && u->r_AssignedEngineer3 == 0 && u->r_AssignedEngineer4 == 0, "Crew fabricated");
                        }
                        GamePlayerManagerAPI.Instance.SetSelectedChimps(new System.Collections.Generic.List<int> { controlId });
                        stage = 9; next = now + 2;
                    }
                    else if (stage == 9)
                    {
                        Require(GamePlayerManagerAPI.Instance.GetSelectedChimps().Single().UnitId == controlId, "Stock cursor control selection failed");
                        CheckMovementCursor(false);
                        GamePlayerManagerAPI.Instance.SetSelectedChimps(new System.Collections.Generic.List<int> { controlId, ids[0] });
                        stage = 11; next = now + 2;
                    }
                    else if (stage == 11)
                    {
                        Require(GamePlayerManagerAPI.Instance.GetSelectedChimps().Length == 2, "Mixed cursor control selection failed");
                        CheckMovementCursor(false);
                        // Keep the complete hull inside the diamond-shaped map, not just
                        // inside the rectangular sea fixture's coordinate range.
                        Require(controller.CanPlaceShip(416, 430) && controller.CanPlaceShip(436, 430), "No room for native collision challenge");
                        collisionMover = (int)GameUnitManagerAPI.Instance.CreateUnitWorld(1, 1, 416 * 8, 430 * 8, 8, eChimps.CHIMP_TYPE_CATAPULT);
                        collisionAnchor = (int)GameUnitManagerAPI.Instance.CreateUnitWorld(1, 1, 436 * 8, 430 * 8, 8, eChimps.CHIMP_TYPE_CATAPULT);
                        Require(controller.TagShip(collisionMover, ShipCatalog.Kinds[0], "collision challenge") != null &&
                            controller.TagShip(collisionAnchor, ShipCatalog.Kinds[1], "collision challenge") != null, "Collision challenge tag failed");
                        stage = 12; next = now + 2; deadline = now + 70;
                    }
                    else if (stage == 12)
                    {
                        // The author's failures were single newly placed ships, not a group.
                        GamePlayerManagerAPI.Instance.SetSelectedChimps(new System.Collections.Generic.List<int> { collisionAnchor });
                        input.ProbeHoverForTest(436, 435);
                        Require(input.LastCursorFile == 107 && input.LastError != -10, "Newest single ship still has blocked move feedback");
                        // Deliberately bypass A* occupancy to test the execution guard itself.
                        // This unsafe plan must NOT carry the ship into an occupied hull.
                        var unsafePath = Enumerable.Repeat((PackedPathDirection)2, 20).ToList();
                        Require(ShipController.WritePlan(NativeUnit.Alive(collisionMover), collisionMover, unsafePath, 436, 430), "Could not seed collision challenge");
                        stage = 13; Note("HULL challenge: deliberately seeded a point path straight into an anchored ship");
                    }
                    else if (stage == 13)
                    {
                        GameUnit* mover = NativeUnit.Alive(collisionMover);
                        Require(controller.Registry.TryGet(NativeUnit.Global(mover), out ShipRecord record), "Collision ship lost identity");
                        CheckCollisionPair();
                        if (!record.HullWaiting) return;
                        Require(mover->r_CurrentTilePositionX > 416 && mover->r_CurrentTilePositionX < 436, "Guard stopped without demonstrating approach");
                        collisionHeldPosition = $"{mover->r_CurrentWorldPositionX},{mover->r_CurrentWorldPositionY}";
                        stage = 14; next = now + 2;
                    }
                    else if (stage == 14)
                    {
                        CheckCollisionPair();
                        GameUnit* mover = NativeUnit.Alive(collisionMover);
                        Require(collisionHeldPosition == $"{mover->r_CurrentWorldPositionX},{mover->r_CurrentWorldPositionY}", "Blocked ship crept into occupied hull");
                        Require(controller.HullWaits > 0, "No native collision block recorded");
                        Require(GameUnitManagerAPI.Instance.DeleteUnitSafe(collisionAnchor), "Could not remove test obstacle through native delete");
                        stage = 15; Note("HULL collision blocked safely at " + collisionHeldPosition + "; obstacle deleted natively, testing reservation release");
                    }
                    else if (stage == 15)
                    {
                        GameUnit* mover = NativeUnit.Alive(collisionMover);
                        Require(mover != null, "Collision mover disappeared");
                        if (NativeUnit.IsMoving(mover)) return;
                        Require(mover->r_CurrentTilePositionX == 436 && mover->r_CurrentTilePositionY == 430, "Collision mover did not resume after obstacle deletion");
                        GamePlayerManagerAPI.Instance.SetSelectedChimps(new System.Collections.Generic.List<int> { collisionMover });
                        stage = 16; next = now + 1; deadline = now + 600;
                    }
                    else if (stage == 16)
                    {
                        ClickMove(405, 435);
                        stage = 17; next = now + 3;
                    }
                    else if (stage == 18)
                    {
                        GameUnit* mover = NativeUnit.Alive(collisionMover);
                        Require(mover != null && NativeUnit.IsMoving(mover), "Native saved voyage did not resume");
                        Require(controller.Registry.TryGet(NativeUnit.Global(mover), out ShipRecord restored) && restored.HasOrder &&
                            restored.TargetX == 405 && restored.TargetY == 435, "Restored ship bookkeeping disagrees with saved native route");
                        Director.instance.SetPausedState(true);
                        stage = 19; next = now + 1;
                    }
                    else if (stage == 19)
                    {
                        GameUnit* mover = NativeUnit.Alive(collisionMover);
                        pausedPosition = $"{mover->r_CurrentWorldPositionX},{mover->r_CurrentWorldPositionY}";
                        stage = 20; next = now + 1;
                    }
                    else if (stage == 20)
                    {
                        GameUnit* mover = NativeUnit.Alive(collisionMover);
                        Require(pausedPosition == $"{mover->r_CurrentWorldPositionX},{mover->r_CurrentWorldPositionY}", "Ship moved while game paused");
                        previousFrameRate = Director.instance.EngineFrameRate;
                        Director.instance.SetEngineFrameRate(80);
                        Director.instance.SetPausedState(false);
                        stage = 21; Note("Native pause held position; resumed at 80 simulation ticks per second");
                    }
                    else if (stage == 21)
                    {
                        GameUnit* mover = NativeUnit.Alive(collisionMover);
                        Require(mover != null, "Saved ship was deleted during its restored voyage");
                        if (now >= nextVoyageNote)
                        {
                            nextVoyageNote = now + 5;
                            Note($"RESTORED-VOYAGE tile={mover->r_CurrentTilePositionX},{mover->r_CurrentTilePositionY} target=405,435 moving={NativeUnit.IsMoving(mover)} " +
                                $"index={mover->r_CurrentPathPlanIndex}/{mover->r_PathPlanLength} sim_tick={Director.instance.getSimTickCount()} paused={Director.instance.Paused}");
                        }
                        if (NativeUnit.IsMoving(mover)) return;
                        Require(mover->r_CurrentTilePositionX == 405 && mover->r_CurrentTilePositionY == 435, "Saved voyage did not reach destination after speed change");
                        Require(input.TerrainDomainChecks > 0, "Restored sea did not exercise native terrain-domain validation");
                        Require(ids.All(id => NativeUnit.Alive(id) != null), "An anchored saved ship was deleted by native terrain cleanup");
                        Require(NativeUnit.Alive(controlId) != null, "Ordinary catapult on valid land disappeared");
                        GameUnit* stray = NativeUnit.Alive(seaCleanupControl);
                        if (stray == null) Note($"SEA-CLEANUP control={seaCleanupControl} deleted validations={input.WatchChecks} pcl0={input.WatchPcl0}");
                        else
                        {
                            int strayTile = (int)stray->r_CurrentPositionTileId;
                            Note($"SEA-CLEANUP control={seaCleanupControl} ALIVE tile={stray->r_CurrentTilePositionX},{stray->r_CurrentTilePositionY} " +
                                $"pcl={input.TilePclForTest(strayTile)} flags={GameTileManagerAPI.Instance.GetTilePropertyFlag(strayTile)} " +
                                $"registered_ship={controller.Registry.IsShip(NativeUnit.Global(stray))} type={stray->r_UnitChimp} owner={NativeUnit.Owner(stray)} " +
                                $"validations={input.WatchChecks} pcl0={input.WatchPcl0} moving={NativeUnit.IsMoving(stray)}");
                        }
                        Check(stray == null, "Ship terrain override leaked to an ordinary catapult on sea, or native cleanup did not remove it");
                        Director.instance.SetEngineFrameRate(previousFrameRate);
                        // 0.2.9.8: prove unit speech observable on the reloaded world before judging the post-load order.
                        GamePlayerManagerAPI.Instance.SetSelectedChimps(new System.Collections.Generic.List<int> { controlArcher });
                        deadline = now + 300;
                        stage = 40; next = now + 1; Note("SAVE/LOAD/Pause/speed voyage arrived correctly");
                    }
                    else if (stage == 40)
                    {
                        Require(NativeUnit.Alive(controlArcher) != null, "The archer speech control did not survive the reload");
                        Require(GamePlayerManagerAPI.Instance.GetSelectedChimps().Single().UnitId == controlArcher, "Post-load archer control selection failed");
                        postLoadControlMark = speech.Ledger.Mark;
                        broker?.Reset();
                        orderInput.Click(376, 412); // Back to its spawn tile; ReleaseCount counts only ship selections.
                        stage = 41; next = now + 3;
                    }
                    else if (stage == 41)
                    {
                        SpeechLedger.Counts archer = speech.Ledger.Count(postLoadControlMark, (int)eChimps.CHIMP_TYPE_ARCHER);
                        postLoadSpeechObservable = speech.Ledger.Mark > postLoadControlMark;
                        Note($"SPEECH-POSTLOAD-CONTROL unit=archer type={(int)eChimps.CHIMP_TYPE_ARCHER} {archer} all={speech.Ledger.Count(postLoadControlMark, null)} " +
                            $"hist={speech.Ledger.Histogram(postLoadControlMark)} observable={(postLoadSpeechObservable ? "yes" : "no")} " +
                            $"b195F4B={(broker == null ? "unbound" : broker.Counts + $" args={broker.LastPlayer}/{broker.LastFirst}/{broker.LastSecond}/{broker.LastMode}")} {speech.State}");
                        GamePlayerManagerAPI.Instance.SetSelectedChimps(new System.Collections.Generic.List<int> { collisionMover });
                        stage = 22; next = now + 1;
                    }
                    else if (stage == 22)
                    {
                        // The first order on the reloaded world, whose PCL table the native load rebuilt. Its own sea
                        // target (on the restored voyage's path) and the same 3 s speech window as the first order;
                        // the Shift-queue legs follow from there, so the ship is still under way for them.
                        postLoadMark = speech.Ledger.Mark;
                        broker?.Reset();
                        ClickMove(PostLoadX, PostLoadY);
                        stage = 23; next = now + 3;
                    }
                    else if (stage == 23)
                    {
                        EvaluatePostLoadOrder();
                        ClickMove(405, 425);
                        stage = 43; next = now + 1;
                    }
                    else if (stage == 43)
                    {
                        // The first leg goes to the berth Naval chose for 405,425. An anchored ship nearby displaces it
                        // (2026-12-04 runs: cog stopped at 402,421, berth 408,428), so the queue is judged against that berth.
                        GameUnit* leg = NativeUnit.Alive(collisionMover);
                        Require(leg != null, "Queued-move ship vanished");
                        firstBerthX = leg->r_TargetTilePositionX; firstBerthY = leg->r_TargetTilePositionY;
                        Note($"SHIFT-FIRST-LEG requested=405,425 berth={firstBerthX},{firstBerthY} " +
                            $"offset={NativeUnit.Chebyshev(firstBerthX, firstBerthY, 405, 425)}");
                        Require(NativeUnit.Chebyshev(firstBerthX, firstBerthY, 405, 425) <= 18, "First queued leg berth is not near its requested destination");
                        expectedReleases++;
                        orderInput.Click(438, 425, queue: true);
                        stage = 24;
                    }
                    else if (stage == 24)
                    {
                        GameUnit* mover = NativeUnit.Alive(collisionMover);
                        var points = GameTribeManagerAPI.Instance.GetPatrolPath(mover->r_TribeId);
                        bool both = points.Any(p => p.X == 405 && p.Y == 425) && points.Any(p => p.X == 438 && p.Y == 425);
                        // SerpsMods Pathfinding replaces the native Shift queue (its ExtendedShiftCommandQueueRuntime hooks the
                        // waypoint append and holds the queued orders itself): judge the visited destinations (stage 25) instead.
                        bool pathfindingQueue = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("Pathfinding_Serp");
                        Note($"SHIFT-QUEUE owner={(pathfindingQueue ? "Pathfinding_Serp" : "native")} native_waypoints=" +
                            (both ? "both" : string.Join(";", points.Select(p => p.X + "," + p.Y))));
                        if (!pathfindingQueue) Require(both, "Shift-click did not retain both native waypoints");
                        stage = 25; Note(pathfindingQueue ? "Shift-click queue owned by Pathfinding_Serp; judged by the visited destinations"
                            : "Native Shift-click retained both queued destinations");
                    }
                    else if (stage == 25)
                    {
                        GameUnit* mover = NativeUnit.Alive(collisionMover);
                        if (NativeUnit.Chebyshev(mover->r_CurrentTilePositionX, mover->r_CurrentTilePositionY, firstBerthX, firstBerthY) <= 1) sawQueuedCorner = true;
                        if (NativeUnit.IsMoving(mover) || mover->r_CurrentTilePositionX != 438 || mover->r_CurrentTilePositionY != 425) return;
                        Require(sawQueuedCorner, "Queued move skipped its first waypoint");
                        // 0.2.11.1: one land order on the reloaded world (natural PCL 0 sea), where SerpsMods Pathfinding's
                        // 0xE2CA0 replacement no longer finds a shared positive region. Before the reload the painted
                        // sea shares land's PCL 1, so with Pathfinding active the pre-load land cursor reads valid.
                        postLoadLandPositions = Positions(collisionMover);
                        ClickMove(380, 410);
                        stage = 44; next = now + 2;
                    }
                    else if (stage == 44)
                    {
                        GameUnit* mover = NativeUnit.Alive(collisionMover);
                        Note($"POSTLOAD-LAND-RELEASE ship_tile_pcl={(mover == null ? "n/a" : input.TilePclForTest((int)mover->r_CurrentPositionTileId).ToString())} " +
                            $"land_tile_pcl={input.TilePclForTest((int)GameTileManagerAPI.Instance.GetTileId(380, 410))} " +
                            $"pathfinding={BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("Pathfinding_Serp")}");
                        CheckReleaseCursor(380, 410, false);
                        Require(postLoadLandPositions == Positions(collisionMover), "Ship moved after the post-load land order");
                        stage = 45; next = now + 1; deadline = now + 60;
                    }
                    else if (stage == 45)
                    {
                        // 0.2.11.4 (#202, Serpens66 2026-12-04): an unrelated 0xE2610 caller in the session where Naval's
                        // owned-ship rule answered. The stock single-unit move (native MoveHere 0x196280) checks the
                        // unit's and the target's path components; for different components it calls 0xE7C40 (return
                        // 0xE7EC1 inside) or 0xE2610 directly (return 0x196528). Mainland archer -> island tile: on the
                        // reloaded world (natural PCLs) those are different land components. Owned ships stay selected.
                        if (scopeCensus == null)
                        {
                            Note("OUTSIDE-CALLER bound=false (legacy 0xE2610 route or no broker): stage skipped");
                            FinishVoyage();
                            return;
                        }
                        outsideMark = scopeCensus.OutsideSnapshot(false);
                        outsideChangedMark = scopeCensus.OutsideSnapshot(true);
                        long navalBefore = input.BrokerTransformCallsForTest;
                        GameUnitManagerAPI.Instance.MoveToTile(controlArcher, IslandX, IslandY, 0);
                        long navalDelta = input.BrokerTransformCallsForTest - navalBefore;
                        var direct = BrokerResultObserver.NaturalDelta(outsideMark, scopeCensus.OutsideSnapshot(false));
                        var directChanged = BrokerResultObserver.NaturalDelta(outsideChangedMark, scopeCensus.OutsideSnapshot(true));
                        GameUnit* archer = NativeUnit.Alive(controlArcher);
                        Require(archer != null, "The archer control vanished before the outside-caller stage");
                        Note($"OUTSIDE-CALLER-MOVEHERE unit=archer from={archer->r_CurrentTilePositionX},{archer->r_CurrentTilePositionY} " +
                            $"to={IslandX},{IslandY} unit_tile_pcl={input.TilePclForTest((int)archer->r_CurrentPositionTileId)} " +
                            $"target_tile_pcl={input.TilePclForTest((int)GameTileManagerAPI.Instance.GetTileId(IslandX, IslandY))} " +
                            $"plan_target={archer->r_TargetTilePositionX2},{archer->r_TargetTilePositionY2} plan_flags={archer->r_PathPlanStateBitFlags} " +
                            $"plan_length={archer->r_PathPlanLength} selection={string.Join(",", GamePlayerManagerAPI.Instance.GetSelectedChimps().Select(s => s.UnitId))} " +
                            $"natural={BrokerResultObserver.Format(direct)} natural_changed={BrokerResultObserver.Format(directChanged)} " +
                            $"naval_transform_calls={navalDelta} witness_changed_so_far={System.Threading.Interlocked.Read(ref scopeCensus.WitnessChanged)}");
                        // Naval's transform is registered only in the two witness scopes, so the broker must not invoke it here.
                        Check(navalDelta == 0, $"The broker invoked Naval's transform {navalDelta} time(s) during a stock single-unit move outside every witness");
                        outsideCallerNatural = direct.Values.Sum();
                        outsideCallerChanged = directChanged.Values.Sum();
                        outsideMark = scopeCensus.OutsideSnapshot(false);
                        outsideChangedMark = scopeCensus.OutsideSnapshot(true);
                        stage = 46; next = now + 2;
                    }
                    else if (stage == 46)
                    {
                        // Whatever the move pipeline queried on the following ticks, then the same target through the real
                        // input path with the archer selected (the dispatcher's own region and cursor checks).
                        var later = BrokerResultObserver.NaturalDelta(outsideMark, scopeCensus.OutsideSnapshot(false));
                        var laterChanged = BrokerResultObserver.NaturalDelta(outsideChangedMark, scopeCensus.OutsideSnapshot(true));
                        Note($"OUTSIDE-CALLER-TICKS window=2s natural={BrokerResultObserver.Format(later)} natural_changed={BrokerResultObserver.Format(laterChanged)}");
                        outsideCallerNatural += later.Values.Sum();
                        outsideCallerChanged += laterChanged.Values.Sum();
                        GamePlayerManagerAPI.Instance.SetSelectedChimps(new System.Collections.Generic.List<int> { controlArcher });
                        outsideMark = scopeCensus.OutsideSnapshot(false);
                        outsideChangedMark = scopeCensus.OutsideSnapshot(true);
                        orderInput.Click(IslandX, IslandY);
                        stage = 47; next = now + 3;
                    }
                    else if (stage == 47)
                    {
                        var clicked = BrokerResultObserver.NaturalDelta(outsideMark, scopeCensus.OutsideSnapshot(false));
                        var clickedChanged = BrokerResultObserver.NaturalDelta(outsideChangedMark, scopeCensus.OutsideSnapshot(true));
                        GameUnit* archer = NativeUnit.Alive(controlArcher);
                        Note($"OUTSIDE-CALLER-INPUT unit=archer click={IslandX},{IslandY} natural={BrokerResultObserver.Format(clicked)} " +
                            $"natural_changed={BrokerResultObserver.Format(clickedChanged)} " +
                            $"archer_at={(archer == null ? "n/a" : archer->r_CurrentTilePositionX + "," + archer->r_CurrentTilePositionY)}");
                        outsideCallerNatural += clicked.Values.Sum();
                        outsideCallerChanged += clickedChanged.Values.Sum();
                        bool pathfinding = PathfindingLoaded;
                        Note($"OUTSIDE-CALLER-SUMMARY natural={outsideCallerNatural} natural_changed={outsideCallerChanged} " +
                            $"witness={System.Threading.Interlocked.Read(ref scopeCensus.WitnessQueries)} witness_changed={System.Threading.Interlocked.Read(ref scopeCensus.WitnessChanged)} " +
                            $"judged={(pathfinding ? "report-only for changes (Pathfinding_Serp loaded)" : "yes")}");
                        Check(outsideCallerNatural > 0, "No unrelated 0xE2610 caller was exercised by the stock move to another land component");
                        if (!pathfinding) Check(outsideCallerChanged == 0, "An unrelated 0xE2610 caller's result differed from native without SerpsMods Pathfinding");
                        observations += $"; unrelated 0xE2610 callers in the same session: {outsideCallerNatural} natural queries, {outsideCallerChanged} changed";
                        FinishVoyage();
                    }
                }
            }
            catch (Exception ex) { Finish(false, ex.ToString()); }
        }
        // The first valid ship order: speech (when observable) and the move stager's 0xE2610 input (when the
        // broker observer is bound) must both show acknowledgment. Each verdict is also a trace line.
        private void EvaluateShipOrder()
        {
            SpeechLedger.Counts ship = speech.Ledger.Count(shipOrderMark, ShipCatalog.CarrierChimp);
            string speechVerdict = !speechObservable && ship.Total == 0 ? "UNOBSERVED" : ship.Accepted > 0 && ship.Refused == 0 ? "PASS" : "FAIL";
            Note($"SPEECH-SHIP-ORDER type={ShipCatalog.CarrierChimp} {ship} all={speech.Ledger.Count(shipOrderMark, null)} hist={speech.Ledger.Histogram(shipOrderMark)} verdict={speechVerdict}");
            string brokerVerdict = broker == null ? "UNBOUND" : broker.Verdict();
            // The stager's 0xE2610 inputs come from the native PCL table: native returns `first` when both
            // components are equal and 0 when either is 0 (static read of 0xE2641..0xE265A).
            GameUnit* lead = NativeUnit.Alive(ids[0]);
            int targetTile = (int)GameTileManagerAPI.Instance.GetTileId(targetX, targetY);
            Note($"SHIP-ORDER-PCL ship_tile_pcl={(lead == null ? "n/a" : input.TilePclForTest((int)lead->r_CurrentPositionTileId).ToString())} " +
                $"target_tile_pcl={input.TilePclForTest(targetTile)} target={targetX},{targetY}");
            Note(broker == null ? $"BROKER-{MoveStagerReturnRva:X} bound=false reason={brokerRefusal} verdict=UNBOUND" : broker.Summary(brokerVerdict));
            observations += $"; ship order speech {speechVerdict} ({ship}); 0x{MoveStagerReturnRva:X} {brokerVerdict}";
            Require(speechVerdict != "FAIL", "Valid native move did not generate acceptance speech, or generated refusal (" + ship + ")");
            Require(brokerVerdict != "FAIL", "The move stager's 0xE2610 input at 0x195F4B was not 1 for a valid ship order");
        }
        // 0.2.9.7: the same speech and 0x195F4B judgment as the first order, on the reloaded world. Painted sea keeps
        // the land PCL until a load rebuilds the table, so this order is the fixture's natural-sea (PCL 0) case.
        private void EvaluatePostLoadOrder()
        {
            SpeechLedger.Counts ship = speech.Ledger.Count(postLoadMark, ShipCatalog.CarrierChimp);
            // Judged only when the post-load archer control reached the observer on this reloaded world.
            string speechVerdict = !postLoadSpeechObservable && ship.Total == 0 ? "UNOBSERVED" : ship.Accepted > 0 && ship.Refused == 0 ? "PASS" : "FAIL";
            string brokerVerdict = broker == null ? "UNBOUND" : broker.Verdict();
            GameUnit* mover = NativeUnit.Alive(collisionMover);
            int target = (int)GameTileManagerAPI.Instance.GetTileId(PostLoadX, PostLoadY);
            Note($"POSTLOAD-ORDER target={PostLoadX},{PostLoadY} speech={ship} hist={speech.Ledger.Histogram(postLoadMark)} speech_verdict={speechVerdict} " +
                $"b195F4B={(broker == null ? "unbound" : broker.Counts + $" args={broker.LastPlayer}/{broker.LastFirst}/{broker.LastSecond}/{broker.LastMode}")} " +
                $"b195F4B_verdict={brokerVerdict} ship_tile_pcl={(mover == null ? "n/a" : input.TilePclForTest((int)mover->r_CurrentPositionTileId).ToString())} " +
                $"target_tile_pcl={input.TilePclForTest(target)}");
            observations += $"; post-load order speech {speechVerdict} ({ship}); post-load 0x{MoveStagerReturnRva:X} {brokerVerdict}";
            // 0.2.11.3: under the DispatcherBoolean-only fallback (sea reachability FALLBACK warning) 0x195F4B stays native, so a
            // refusal and a 0 there are the documented cost (rig run-20261204-084619), reported, not failed.
            if (input.FallbackRoute)
            {
                if (speechVerdict == "FAIL") Note($"NOTE expected under fallback: post-load ship order speech {ship} (0x195F4B stays native without DispatcherCalleeBoolean)");
                if (brokerVerdict == "FAIL") Note("NOTE expected under fallback: post-load 0x195F4B result 0 (native, no callee scope)");
                observations += " (fallback route: expected)";
                return;
            }
            Check(speechVerdict != "FAIL", "Valid post-load ship move did not generate acceptance speech, or generated refusal (" + ship + ")");
            Check(brokerVerdict != "FAIL", "The move stager's 0xE2610 input at 0x195F4B was not 1 for the valid post-load ship order");
        }
        private string Positions() => string.Join(";", ids.Select(id => { GameUnit* u = NativeUnit.Alive(id); Require(u != null, "Ship vanished"); return $"{id}:{u->r_CurrentWorldPositionX},{u->r_CurrentWorldPositionY}"; }));
        private string postLoadLandPositions;
        private string Positions(int id) { GameUnit* u = NativeUnit.Alive(id); Require(u != null, "Ship vanished"); return $"{id}:{u->r_CurrentWorldPositionX},{u->r_CurrentWorldPositionY}"; }
        private void CheckHullSeparation()
        {
            var all = new System.Collections.Generic.HashSet<long>();
            foreach (int id in ids)
            {
                GameUnit* u = NativeUnit.Alive(id); Require(u != null, "Ship vanished during hull check");
                var hull = new System.Collections.Generic.HashSet<long>();
                ShipController.AddCurrentHull(hull, u);
                foreach (long cell in hull)
                {
                    Require(WaterMap.IsWater(unchecked((int)cell), (int)(cell >> 32)), "Swept hull touches non-sea");
                    Require(all.Add(cell), "Ship hull reservations overlap");
                }
            }
        }
        private void CheckCollisionPair()
        {
            var occupied = new System.Collections.Generic.HashSet<long>();
            ShipController.AddCurrentHull(occupied, NativeUnit.Alive(collisionAnchor));
            var moving = new System.Collections.Generic.HashSet<long>();
            ShipController.AddCurrentHull(moving, NativeUnit.Alive(collisionMover));
            Require(!occupied.Overlaps(moving), "Native collision challenge overlapped hulls");
            foreach (long key in moving) Require(WaterMap.IsWater(unchecked((int)key), (int)(key >> 32)), "Collision challenge left sea");
        }
        private void ClickMove(int x, int y)
        {
            expectedReleases++;
            orderInput.Click(x, y);
        }
        private void CheckMovementCursor(bool ships)
        {
            foreach (var target in new[] { (435, 412, ships), (380, 410, false), (387, 400, false) })
            {
                if (!ships)
                {
                    input.ProbeOriginalHoverForTest(target.Item1, target.Item2);
                    int baselineFile = input.LastCursorFile, baselineError = input.LastError;
                    int before = input.ConnectivityChecks;
                    input.ProbeHoverForTest(target.Item1, target.Item2);
                    Require(input.LastCursorFile == baselineFile && input.LastError == baselineError && input.ConnectivityChecks == before,
                        "Native stock/mixed cursor or connectivity was overridden");
                    Note($"NATIVE CURSOR control unchanged at {target.Item1},{target.Item2}: {baselineFile} error={baselineError}");
                    continue;
                }
                int checksBefore = input.ConnectivityChecks, groundBefore = input.GroundRouteChecks;
                cursorBroker?.Reset();
                hoverTrail?.Record(true);
                try { input.ProbeHoverForTest(target.Item1, target.Item2); }
                finally { hoverTrail?.Record(false); }
                bool agrees = target.Item3 ? input.LastError != -10 && input.LastCursorFile == 107 : input.LastCursorFile == 172;
                // A hover that made no reachability query never reached the move-cursor block: its cursor is the
                // dispatcher's default, not an answer. The releases judge the cursor instead (CheckReleaseCursor).
                bool evaluated = input.ConnectivityChecks > checksBefore || input.GroundRouteChecks > groundBefore ||
                    (hoverTrail != null && hoverTrail.Trail != "none");
                Note($"NATIVE CURSOR ships={ships} at {target.Item1},{target.Item2}: {input.LastCursorFile}/{input.LastCursorFrame} error={input.LastError}");
                Note($"CURSOR-SHIP at={target.Item1},{target.Item2} expect={(target.Item3 ? "valid" : "invalid")} " +
                    $"cursor={input.LastCursorFile}/{input.LastCursorFrame} error={input.LastError} " +
                    $"naval={input.ConnectivityChecks - checksBefore} answer={input.LastAnswer} ground={input.GroundRouteChecks - groundBefore} " +
                    $"b{CursorFlagReturnRva:X}={(cursorBroker == null ? "unbound" : cursorBroker.Counts)} " +
                    $"trail={(hoverTrail == null ? "unbound" : hoverTrail.Trail)} verdict={(!evaluated ? "HOVER-NOT-EVALUATED" : agrees ? "PASS" : "FAIL")} " +
                    $"reason={input.LastAnswerReason}");
                if (evaluated) Check(agrees, $"Native cursor validity disagrees with route availability at {target.Item1},{target.Item2}");
            }
        }
        // 0.2.9.9 (#202, Serpens66: "check the unrelated reachability callers discussed in #200"). Outside Naval's
        // witness sites no 0xE2610 result may differ from native when only Naval transforms (no SerpsMods
        // Pathfinding); with Pathfinding loaded its own transform may, so the census is reported only.
        // 0xDB650: Naval answers only the input-scope cursor destination and passes every other call to native.
        private void ReportCallerScope()
        {
            bool pathfinding = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("Pathfinding_Serp");
            if (scopeCensus != null)
            {
                // Positive control: three direct entry calls must each appear as one outside query, unchanged.
                long outsideBefore = System.Threading.Interlocked.Read(ref scopeCensus.OutsideQueries);
                long changedBefore = System.Threading.Interlocked.Read(ref scopeCensus.OutsideChanged);
                var results = new System.Collections.Generic.List<long>();
                for (int i = 0; i < 3; i++) results.Add(input.CallReachabilityEntryForTest(1));
                long seen = System.Threading.Interlocked.Read(ref scopeCensus.OutsideQueries) - outsideBefore;
                long changed = System.Threading.Interlocked.Read(ref scopeCensus.OutsideChanged) - changedBefore;
                Note($"E2610-OUTSIDE-CONTROL direct_calls=3 seen_outside={seen} changed={changed} results={string.Join(",", results)} " +
                    $"natural_outside={outsideBefore} natural_outside_changed={changedBefore}");
                Check(seen == 3 && results.All(r => r == 1), "The outside-scope census did not see the direct 0xE2610 control calls");
                if (!pathfinding) Check(changed == 0, "A direct 0xE2610 control call's result differed from native without SerpsMods Pathfinding");
                Note($"E2610-OUTSIDE-SCOPE {scopeCensus.Census} judged={(pathfinding ? "report-only (Pathfinding_Serp loaded)" : "yes")}");
                if (!pathfinding)
                    Check(System.Threading.Interlocked.Read(ref scopeCensus.OutsideChanged) == 0,
                        "A 0xE2610 result outside Naval's witness sites differed from native without SerpsMods Pathfinding");
            }
            else Note("E2610-OUTSIDE-SCOPE bound=false (legacy 0xE2610 route or no broker)");
            Note($"DB650-SCOPE answered={input.GroundRouteChecks} passed_in_input={input.GroundRoutePassInInput} passed_outside={input.GroundRoutePassOutside}");
        }
        // The cursor the native dispatcher left at the latest owned-ship release: 107 and no -10 error for a
        // reachable sea target, 172 with error -10 for land or river.
        // judged=false: a pre-reload land/river release while SerpsMods Pathfinding is loaded. Its 0xE2CA0 replacement
        // authorizes equal positive regions and the painted sea shares land's PCL 1 until a load rebuilds the table,
        // so that cursor reads valid on both Naval routes (rig runs 075307 and 080040). The post-reload release on
        // natural PCL 0 sea is the judged check (0.2.11.2).
        private void CheckReleaseCursor(int x, int y, bool reachable, bool judged = true)
        {
            bool same = input.LastReleaseX == x && input.LastReleaseY == y;
            bool agrees = same && (reachable ? input.LastReleaseCursorFile == 107 && input.LastReleaseError != -10
                : input.LastReleaseCursorFile == 172 && input.LastReleaseError == -10);
            string verdict = !judged ? "NOT-JUDGED (painted sea with Pathfinding_Serp; the post-reload release is judged)" : agrees ? "PASS" : "FAIL";
            Note($"CURSOR-RELEASE at={x},{y} expect={(reachable ? "valid" : "invalid")} release={input.LastReleaseX},{input.LastReleaseY} " +
                $"cursor={input.LastReleaseCursorFile}/{input.LastReleaseCursorFrame} error={input.LastReleaseError} releases={input.ReleaseCount} verdict={verdict}");
            if (judged) Check(agrees, $"Release cursor at {x},{y} was {input.LastReleaseCursorFile}/error {input.LastReleaseError} (release at {input.LastReleaseX},{input.LastReleaseY})");
        }
        private static bool PathfindingLoaded => BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("Pathfinding_Serp");
        private void FinishVoyage() =>
            Finish(true, "Dromon/Dhow/Cog: full modern and classic native clicks, " + observations + ", native GM107 destination markers, group berths, island detour, retarget, Stop, land/river/shore rejection, 69-cell swept-hull separation and obstacle-removal resume. Actual native save/load preserved a sailing order; pause and increased game speed passed. Shift-click queue visited both destinations in order. Stock and mixed-selection hover match unmodified native results; stock Catapult still requires 2 engineers and did not move. Hull checks=" + controller.HullChecks + ", waits=" + controller.HullWaits);
        private void Finish(bool passed, string details)
        {
            ReportCallerScope();
            if (checkFailures.Count > 0)
            {
                passed = false;
                details = $"CHECK-FAIL x{checkFailures.Count}: {string.Join("; ", checkFailures)} | {details}";
            }
            done = true; orderInput.Dispose(); speech.Dispose();
            if (!passed && observations.Length > 0) details += " [" + observations + "]";
            Note((passed ? "PASS " : "FAIL ") + details);
            File.WriteAllText(result, (passed ? "PASS" : "FAIL") + Environment.NewLine + details);
            // Under the self-test harness its driver reads this result, writes END and quits.
            if (harnessDriven) Note("Exit left to the self-test harness");
            else Application.Quit();
        }
    }
}
