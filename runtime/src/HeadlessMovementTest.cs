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
    // Explicit opt-in, disposable in-memory map, no saves, no interactive input.
    internal sealed unsafe class HeadlessMovementTest
    {
        private readonly ShipController controller;
        private readonly ShipInput input;
        private readonly ShipCrewRequirement crewRequirement;
        private int controlId;
        private readonly string result;
        private int stage, tribe;
        private int targetX = 430, targetY = 412, pass;
        private string stoppedPositions;
        private readonly int[] ids = new int[3];
        private float next, deadline;
        private bool done;
        private Type counterType;
        internal static HeadlessMovementTest Create(ShipController controller, ShipInput input, ShipCrewRequirement crew)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-naval-test-result");
            if (!args.Contains("-naval-movement-test")) return null;
            if (!Application.isBatchMode || index < 0 || index + 1 >= args.Length)
                throw new InvalidOperationException("Naval test requires batch mode and an explicit result path.");
            return new HeadlessMovementTest(controller, input, crew, args[index + 1]);
        }
        private HeadlessMovementTest(ShipController ships, ShipInput mouseInput, ShipCrewRequirement crew, string path)
        {
            controller = ships; input = mouseInput; crewRequirement = crew; result = Path.GetFullPath(path); deadline = Time.realtimeSinceStartup + 200;
            Note("START batch-mode native integration test");
        }
        private void Note(string text) { NavalLog.Info("NATIVE_TEST " + text); File.AppendAllText(result + ".trace", text + Environment.NewLine); }
        private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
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
                lock (controller.EngineLock)
                {
                    if (stage == 1)
                    {
                        if (!vm.IsMapEditorMode || !Director.instance.SimRunning) return;
                        // Use the real editor's sea painter, keeping its native navigation layers consistent.
                        int sea = (int)Enum.Parse(typeof(Enums.eMappers), "MAPPER_SEA");
                        EngineInterface.StartMapperItem(sea);
                        for (int y = 390; y <= 440; y += 3) for (int x = 390; x <= 440; x += 3)
                            EngineInterface.PlaceMapperItem(sea, x, y, 5, 1, false, false, 3);
                        MainControls.instance.StopAllPlacement();
                        stage = 10; next = now + 2; return;
                    }
                    if (stage == 10)
                    {
                        Note("painted sea flags=" + GameTileManagerAPI.Instance.GetTilePropertyFlag(GameTileManagerAPI.Instance.GetTileId(405, 405)));
                        // A deterministic sea fixture also exercises the native blocked-land grid:
                        // only terrain flags are changed here; native edges remain blocked to stock troops.
                        for (int y = 395; y <= 440; y++) for (int x = 395; x <= 440; x++)
                            GameTileManagerAPI.Instance.SetTilePropertyFlag(GameTileManagerAPI.Instance.GetTileId(x, y), TilePropertyFlag.Sea);
                        tribe = (int)GameTribeManagerAPI.Instance.Create(1);
                        Require(tribe > 0, "No native tribe");
                        for (int i = 0; i < ids.Length; i++)
                        {
                            int x = 405, y = 405 + i * 7;
                            Require(WaterMap.IsWater(x, y) && WaterMap.IsWater(430, y), "Sea painter did not create clear sea");
                            ids[i] = (int)GameUnitManagerAPI.Instance.CreateUnitWorld(1, 1, x * 8, y * 8, 8, eChimps.CHIMP_TYPE_CATAPULT);
                            Require(controller.TagShip(ids[i], ShipCatalog.Kinds[i], "native test") != null, "Tag failed");
                            Require(GameTribeManagerAPI.Instance.AssignUnit(tribe, ids[i]), "Tribe assignment failed");
                        }
                        GamePlayerManagerAPI.Instance.SetSelectedChimps(ids.ToList());
                        controlId = (int)GameUnitManagerAPI.Instance.CreateUnitWorld(1, 1, 380 * 8, 410 * 8, 8, eChimps.CHIMP_TYPE_CATAPULT);
                        stage = 2; next = now + 2; Note("Spawned three real native ship carriers, tribe=" + tribe); return;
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
                        ClickMove(targetX, targetY);
                        stage = 3; deadline = now + 40; Note("Issued real managed mouse-order call to 430,412; current tribe=" + tribe);
                    }
                    if (stage == 3)
                    {
                        bool reached = true;
                        for (int i = 0; i < ids.Length; i++)
                        {
                            GameUnit* u = NativeUnit.Alive(ids[i]); Require(u != null, "Ship died");
                            Require(u->r_AssignedEngineer1 == 0 && u->r_AssignedEngineer2 == 0, "Unexpected crew");
                            Require(WaterMap.IsWater(u->r_CurrentTilePositionX, u->r_CurrentTilePositionY), "Ship left sea");
                            Note($"ship={ids[i]} tick={Director.instance.getSimTickCount()} tile={u->r_CurrentTilePositionX},{u->r_CurrentTilePositionY} world={u->r_CurrentWorldPositionX},{u->r_CurrentWorldPositionY} path={u->r_PathPlanStateBitFlags} sub={u->r_MovementSubstep} index={u->r_CurrentPathPlanIndex}/{u->r_PathPlanLength} ai={u->r_AIState} frozen={NativeUnit.ReadU16(u, NativeUnit.FrozenOffset)} unavailable={NativeUnit.ReadU16(u, NativeUnit.UnavailableOffset)}");
                            reached &= u->r_CurrentTilePositionX == targetX && u->r_CurrentTilePositionY == targetY && u->r_PathPlanStateBitFlags == 0;
                        }
                        if (reached)
                        {
                            int occupant = GameTileManagerAPI.Instance.GetTileUnitId(GameTileManagerAPI.Instance.GetTileId(targetX, targetY));
                            var occupants = new System.Collections.Generic.HashSet<int>();
                            while (occupant != 0 && occupants.Add(occupant) && occupants.Count < 20)
                            {
                                GameUnit* other = NativeUnit.Alive(occupant); Require(other != null, "Broken native tile occupant chain");
                                occupant = NativeUnit.ReadU16(other, 0x29E);
                            }
                            Require(occupant == 0 && ids.All(occupants.Contains), "Native tile occupant chain lost a ship");
                            Note("ARRIVED leg=" + pass + " all three ships at " + targetX + "," + targetY);
                            if (pass++ == 0)
                            {
                                targetX = 401; targetY = 401;
                                Require(GameTribeManagerAPI.Instance.IssueMoveHereCommand(tribe, targetX, targetY), "Native tribe move rejected");
                                deadline = now + 40;
                            }
                            else
                            {
                                ClickMove(432, 430);
                                stage = 4; next = now + 2; deadline = now + 25;
                            }
                        }
                    }
                    else if (stage == 4)
                    {
                        Require(ids.All(id => NativeUnit.IsMoving(NativeUnit.Alive(id))), "Ships did not start the stop-test voyage");
                        ClickMove(430, 405); // Retarget during native interpolation.
                        stage = 5; next = now + 2; Note("Retargeted all three ships while moving");
                    }
                    else if (stage == 5)
                    {
                        Require(GameTribeManagerAPI.Instance.Stop(NativeUnit.Alive(ids[0])->r_TribeId), "Native Stop failed");
                        stage = 6; next = now + 2;
                    }
                    else if (stage == 6)
                    {
                        Require(ids.All(id => !NativeUnit.IsMoving(NativeUnit.Alive(id))), "Ships did not stop");
                        foreach (int id in ids)
                        {
                            GameUnit* u = NativeUnit.Alive(id);
                            Require(u->r_MovementSubstep == 8 && u->r_CurrentWorldPositionX == u->r_CurrentTilePositionX * 8 + 4 &&
                                u->r_CurrentWorldPositionY == u->r_CurrentTilePositionY * 8 + 4, "Stop left an incomplete native interpolation");
                        }
                        stoppedPositions = Positions();
                        ClickMove(380, 410); // Land control tile.
                        stage = 7; next = now + 2; Note("Stopped; testing land rejection at " + stoppedPositions);
                    }
                    else if (stage == 7)
                    {
                        Require(stoppedPositions == Positions(), "Ship moved after land order");
                        GameTileManagerAPI.Instance.SetTilePropertyFlag(GameTileManagerAPI.Instance.GetTileId(430, 401), TilePropertyFlag.Sea | TilePropertyFlag.River);
                        ClickMove(430, 401);
                        stage = 8; next = now + 2;
                    }
                    else if (stage == 8)
                    {
                        Require(stoppedPositions == Positions(), "Ship moved after river order");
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
                        Finish(true, "Dromon/Dhow/Cog: native selection, mouse-order sailing, arrival, native tribe return order, mid-route retarget, native Stop, land/river rejection, zero real engineers, zero required engineers, ship status. Ship cursor uses native move art on sea, blocked art on land/river; stock/mixed selection, UI, placement, attack and non-cursor sprites preserved. Stock Catapult still needs 2 engineers and did not move.");
                    }
                }
            }
            catch (Exception ex) { Finish(false, ex.ToString()); }
        }
        private string Positions() => string.Join(";", ids.Select(id => { GameUnit* u = NativeUnit.Alive(id); Require(u != null, "Ship vanished"); return $"{id}:{u->r_CurrentWorldPositionX},{u->r_CurrentWorldPositionY}"; }));
        private void ClickMove(int x, int y)
        {
            int before = input.AcceptedMouseOrders;
            WithMouseAt(x, y, () => EngineInterface.TroopSelection(0, true, false, Array.Empty<int>(), false, false, Array.Empty<int>(), 100, 100, false, Array.Empty<int>()));
            Require(input.AcceptedMouseOrders == before + 1, "Actual managed mouse-order hook failed to accept selection");
        }
        private void CheckMovementCursor(bool ships)
        {
            GameObject cursor = (GameObject)typeof(GameMap).GetField("mouseCursorGO", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(GameMap.instance);
            Require(cursor != null, "No native map cursor renderer");
            SpriteRenderer renderer = cursor.GetComponent<SpriteRenderer>();
            int oldAction = MainControls.instance.CurrentAction;
            Sprite oldSprite = renderer.sprite;
            var control = new GameObject("NavalCursorTestControl");
            SpriteRenderer unrelated = control.AddComponent<SpriteRenderer>();
            Action<SpriteRenderer, int, int, int, int> check = (target, file, image, expectedFile, expectedImage) =>
            {
                Sprite expected = spriteLoader.instance.GetGMSprite((Enums.GM)expectedFile, expectedImage - 1, false);
                Require(expected != null, "Missing native cursor art");
                SpriteMapping.SetBodySprite(target, file, image, 0, false, 0, 0);
                Require(ReferenceEquals(target.sprite, expected), $"Cursor mismatch ships={ships}: {file}/{image} expected {expectedFile}/{expectedImage}");
            };
            try
            {
                MainControls.instance.CurrentAction = 0;
                WithMouseAt(430, 412, () =>
                {
                    for (int f = 65; f <= 80; f++) check(renderer, 172, f, ships ? 107 : 172, ships ? f - 64 : f);
                    check(unrelated, 172, 65, 172, 65);
                    check(renderer, 107, 33, 107, 33); // Native attack frame.
                    MainControls.instance.overGUI = true;
                    check(renderer, 172, 65, 172, 65);
                    MainControls.instance.overGUI = false;
                    MainControls.instance.CurrentAction = 7;
                    check(renderer, 172, 65, 172, 65);
                    MainControls.instance.CurrentAction = 9;
                    check(renderer, 172, 65, 172, 65);
                    MainControls.instance.CurrentAction = 0;
                });
                WithMouseAt(380, 410, () => check(renderer, 107, 1, ships ? 172 : 107, ships ? 65 : 1));
                int river = GameTileManagerAPI.Instance.GetTileId(430, 401);
                TilePropertyFlag oldFlags = GameTileManagerAPI.Instance.GetTilePropertyFlag(river);
                try
                {
                    GameTileManagerAPI.Instance.SetTilePropertyFlag(river, TilePropertyFlag.Sea | TilePropertyFlag.River);
                    WithMouseAt(430, 401, () => check(renderer, 107, 16, ships ? 172 : 107, ships ? 80 : 16));
                }
                finally { GameTileManagerAPI.Instance.SetTilePropertyFlag(river, oldFlags); }
                Note("CURSOR PASS ships=" + ships + ": real SpriteMapping hook and native sprite identity; 16 sea frames, land, river, UI, placement, attack, unrelated renderer");
            }
            finally
            {
                MainControls.instance.CurrentAction = oldAction;
                renderer.sprite = oldSprite;
                UnityEngine.Object.Destroy(control);
            }
        }
        private void WithMouseAt(int x, int y, Action action)
        {
            int localX = -1, localY = -1;
            for (int ty = 0; ty < 800 && localX < 0; ty++) for (int tx = 0; tx < 800; tx++)
            {
                GameMapTile candidate = GameMap.instance.getMapTile(tx, ty);
                if (candidate != null && candidate.gameMapX == x && candidate.gameMapY == y) { localX = tx; localY = ty; break; }
            }
            Require(localX >= 0, "No displayed map tile for mouse-order test target");
            FieldInfo mouse = typeof(MainControls).GetField("mouseTileMapVector", BindingFlags.NonPublic | BindingFlags.Instance);
            object prior = mouse.GetValue(MainControls.instance);
            bool oldGui = MainControls.instance.overGUI;
            try
            {
                mouse.SetValue(MainControls.instance, new Vector3Int(localX, localY, 0));
                MainControls.instance.overGUI = false;
                action();
            }
            finally { mouse.SetValue(MainControls.instance, prior); MainControls.instance.overGUI = oldGui; }
        }
        private void Finish(bool passed, string details)
        {
            done = true; Note((passed ? "PASS " : "FAIL ") + details);
            File.WriteAllText(result, (passed ? "PASS" : "FAIL") + Environment.NewLine + details);
            Application.Quit();
        }
    }
}
