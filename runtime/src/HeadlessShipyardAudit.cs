using System;
using System.IO;
using System.Linq;
using CrusaderDE;
using SHCDESE.API;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;
using UnityEngine;

namespace ByzantineNaval
{
    /// <summary>
    /// Explicit batch-mode native Dock probe. It does not run in ordinary games,
    /// save a map, or install a shipyard UI. The result is evidence for or against
    /// using the dormant Dock as an owned mixed-domain carrier.
    /// </summary>
    internal sealed unsafe class HeadlessShipyardAudit
    {
        private readonly ShipController ships;
        private readonly string map, result;
        private readonly float deadline;
        private int stage, mapperIndex, scanX = 1, scanY = 1, candidateCount, nativeRejects;
        private bool done;
        private static readonly eMappers[] Mappers = {
            eMappers.MAPPER_DOCK, eMappers.MAPPER_DOCK2,
            eMappers.MAPPER_DOCK3, eMappers.MAPPER_DOCK4
        };

        internal static HeadlessShipyardAudit Create(ShipController ships)
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!args.Contains("-naval-shipyard-audit-test")) return null;
            int mapIndex = Array.IndexOf(args, "-naval-audit-map");
            int outIndex = Array.IndexOf(args, "-naval-test-result");
            if (!Application.isBatchMode || mapIndex < 0 || mapIndex + 1 >= args.Length ||
                outIndex < 0 || outIndex + 1 >= args.Length)
                throw new InvalidOperationException("Shipyard audit requires batch mode, map and result paths");
            return new HeadlessShipyardAudit(ships, args[mapIndex + 1], args[outIndex + 1]);
        }

        private HeadlessShipyardAudit(ShipController controller, string mapPath, string resultPath)
        {
            ships = controller;
            map = Path.GetFullPath(mapPath);
            result = Path.GetFullPath(resultPath);
            deadline = Time.realtimeSinceStartup + 240;
        }

        internal void Tick()
        {
            if (done) return;
            try
            {
                if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("Shipyard audit stage " + stage);
                MainViewModel vm = MainViewModel.Instance;
                if (stage == 0)
                {
                    if (vm == null || !MainViewModel.viewModelLoaded || vm.HUDmain == null ||
                        EditorDirector.instance == null || Director.instance == null ||
                        GameMap.instance == null || spriteLoader.instance == null || !spriteLoader.instance.spritesLoaded)
                        return;
                    if (!File.Exists(map)) throw new FileNotFoundException("Shipyard audit map", map);
                    if (Director.instance.SimRunning) throw new InvalidOperationException("Refusing a running map");
                    vm.InitNewScene(Enums.SceneIDS.MapEditor);
                    try
                    {
                        if (!EditorDirector.instance.loadMapIntoEditor(map, Path.GetFileNameWithoutExtension(map)))
                            throw new InvalidOperationException("Could not load shipyard audit map");
                    }
                    catch (ArgumentNullException ex) when (ex.ParamName == "s" && Director.instance.SimRunning)
                    {
                        EngineInterface.SetUTF8MissionText("");
                    }
                    stage = 1;
                    return;
                }
                if (!Director.instance.SimRunning) return;
                lock (ships.EngineLock) RunProbe();
            }
            catch (Exception ex) { Finish(false, ex.ToString()); }
        }

        private void RunProbe()
        {
            int size = GameTileManagerAPI.Instance.GetCurrentMapSize();
            // The native mapper setup assigns facings 0,2,4,6, which follow
            // the game's N,E,S,W direction table. Match that coast explicitly.
            // Bound the work per simulation frame so a large map stays responsive.
            for (int budget = 0; budget < 8192 && !done; budget++)
            {
                if (mapperIndex >= Mappers.Length)
                {
                    Finish(true, "Four Dock mappers created owned buildings with land access on mixed shores; " +
                        candidateCount + " geometric candidates, " + nativeRejects + " native rejections. " +
                        "Selection, save/load, demolition and UI remain untested.");
                    return;
                }
                if (scanY >= size - ShipyardPlan.Scale - 1)
                {
                    Finish(false, "Mapper " + Mappers[mapperIndex] + " found no native-valid mixed shore; " +
                        candidateCount + " geometric candidates, " + nativeRejects + " native rejections");
                    return;
                }
                int x = scanX, y = scanY;
                if (++scanX >= size - ShipyardPlan.Scale - 1) { scanX = 1; scanY++; }
                if (!ShipyardPlan.TrySite(x, y, mapperIndex, WaterMap.IsWalkableLand,
                        WaterMap.IsWater, WaterMap.IsWalkableLand, out int berthX, out int berthY)) continue;
                candidateCount++;
                long resultCode = GameBuildingManagerAPI.Instance.CreatePrefab(1, x, y,
                    Mappers[mapperIndex], ShipyardPlan.Scale, 0, true, false);
                if (resultCode == 0) { nativeRejects++; continue; }
                int id = FindDock(x, y);
                if (id <= 0) { Finish(false, "Native Dock returned success but no building at " + x + "," + y); return; }
                var api = GameBuildingManagerAPI.Instance;
                api.TryGetBuildingById(id, out GameBuilding* dock);
                int ownerBefore = dock->r_PlayerIdOwner;
                api.SetOwner(id, 1);
                int ownerAfter = dock->r_PlayerIdOwner;
                bool accessOnLand = WaterMap.IsWalkableLand(dock->r_TileAccessPositionX,
                    dock->r_TileAccessPositionY);
                int landCells = 0, waterCells = 0;
                for (int row = 0; row < ShipyardPlan.Scale; row++)
                    for (int col = 0; col < ShipyardPlan.Scale; col++)
                    {
                        int tx = x + col, ty = y + row;
                        if (!WaterMap.TryTileId(tx, ty, out int tile)) continue;
                        if (GameTileManagerAPI.Instance.GetStructureLayer()[tile] == 0) continue;
                        int seaward = mapperIndex == 0 ? 3 - row : mapperIndex == 1 ? col - 3 :
                                      mapperIndex == 2 ? row - 3 : 3 - col;
                        if (seaward >= 1) waterCells++; else landCells++;
                    }
                int dx = mapperIndex == 1 ? 1 : mapperIndex == 3 ? -1 : 0;
                int dy = mapperIndex == 2 ? 1 : mapperIndex == 0 ? -1 : 0;
                bool berthClear = ShipFootprint.Fits(berthX, berthY, WaterMap.IsWater);
                bool firstStepClear = ShipFootprint.Fits(berthX + dx, berthY + dy, WaterMap.IsWater);
                NavalLog.Info("SHIPYARD_AUDIT mapper=" + Mappers[mapperIndex] + " site=" + x + "," + y +
                    " coast=" + mapperIndex + " berth=" + berthX + "," + berthY +
                    " nativeResult=" + resultCode + " id=" + id + " global=" + dock->r_GlobalId +
                    " owner=" + ownerBefore + "->" + ownerAfter + " access=" +
                    dock->r_TileAccessPositionX + "," + dock->r_TileAccessPositionY +
                    " land=" + accessOnLand + " occupiedLand=" + landCells + " occupiedSea=" + waterCells +
                    " berthClear=" + berthClear + " firstStepClear=" + firstStepClear);
                if (dock->r_GlobalId == 0 || ownerAfter != 1 || !accessOnLand ||
                    landCells == 0 || waterCells == 0 || !berthClear || !firstStepClear)
                {
                    Finish(false, "Dock was created but stable identity, ownership, land/sea occupancy, " +
                        "land access or full launch clearance failed; see SHIPYARD_AUDIT log");
                    return;
                }
                mapperIndex++;
                scanX = scanY = 1;
            }
        }

        private static int FindDock(int x, int y)
        {
            var buildings = GameBuildingManagerAPI.Instance.GetBuildingsAsSpan();
            for (int i = 0; i < buildings.Length; i++)
                if (buildings[i].r_BuildingType == eStructs.STRUCT_DOCK &&
                    buildings[i].r_TilePositionXBegin == x && buildings[i].r_TilePositionYBegin == y &&
                    buildings[i].r_AliveState == AliveState.IsAlive)
                    return i + 1;
            return 0;
        }

        private void Finish(bool pass, string message)
        {
            if (done) return;
            done = true;
            NavalLog.Info("SHIPYARD_AUDIT " + (pass ? "PASS " : "FAIL ") + message);
            File.WriteAllText(result, (pass ? "PASS" : "FAIL") + Environment.NewLine + message);
            Application.Quit();
        }
    }
}
