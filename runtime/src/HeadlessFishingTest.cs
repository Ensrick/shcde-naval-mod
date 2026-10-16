using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SHCDESE.API;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;
using UnityEngine;
using CrusaderDE;

namespace ByzantineNaval
{
    internal sealed unsafe class HeadlessFishingTest
    {
        private readonly ShipController ships;
        private readonly FishingController fishing;
        private readonly FishingPlacementAction placement;
        private readonly string result;
        private readonly Queue<(int x,int y)> paint=new Queue<(int,int)>();
        private FishingDock dock;
        private int stage,granary,ordinaryHunter,woodBefore,woodCost,woodAttempts,storageId,storageGlobal;
        private uint originalMeat;
        private float next,deadline;
        private bool done;
        private System.Type counterType;
        internal static bool IsRequested()=>Environment.GetCommandLineArgs().Contains("-naval-fishing-test");
        internal static HeadlessFishingTest Create(ShipController ships,FishingController fishing,FishingPlacementAction placement)
        {
            var args=Environment.GetCommandLineArgs();if(!args.Contains("-naval-fishing-test"))return null;
            int index=Array.IndexOf(args,"-naval-test-result");
            if(!Application.isBatchMode || index<0 || index+1>=args.Length)throw new InvalidOperationException("Fishing test requires batch mode and result path");
            if(fishing==null || placement==null)throw new InvalidOperationException("Fishing controller/placement was not installed for the test");
            return new HeadlessFishingTest(ships,fishing,placement,args[index+1]);
        }
        private HeadlessFishingTest(ShipController s,FishingController controller,FishingPlacementAction build,string path)
        {
            ships=s;fishing=controller;placement=build;fishing.FishingTicks=64;result=Path.GetFullPath(path);deadline=Time.realtimeSinceStartup+300;Note("START fishing prototype native test");
        }
        private void Note(string s){NavalLog.Info("FISH_TEST "+s);File.AppendAllText(result+".trace",s+Environment.NewLine);}
        private static void Require(bool ok,string s){if(!ok)throw new InvalidOperationException(s);}
        internal void Tick()
        {
            if(done)return;
            try
            {
                float now=Time.realtimeSinceStartup;if(now<next)return;next=now+.25f;
                if(counterType==null)counterType=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("CodeStage.AdvancedFPSCounter.AFPSCounter",false)).FirstOrDefault(t=>t!=null);
                if(counterType!=null)foreach(UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(counterType))if(o is Behaviour b)b.enabled=false;
                Require(now<deadline,"Timeout stage "+stage+" dock="+(dock==null?"none":dock.Phase+" crew="+dock.Crew.Count+" aboard="+dock.Aboard.Count));
                var vm=MainViewModel.Instance;
                if(stage==6)
                {
                    string save=Path.Combine(Path.GetDirectoryName(result),"fishing-trip.sav");
                    Require(EngineInterface.SaveSaveGame(save,400,400,400,400),"Native fishing save failed");
                    lock(ships.EngineLock)EngineInterface.LoadSaveFile(save);
                    Director.instance.ClearWaitCursor();stage=7;next=now+2;deadline=now+240;
                    Note("Saved and loaded actual native fishing session");return;
                }
                if(stage==0)
                {
                    if(vm==null || !MainViewModel.viewModelLoaded || vm.HUDmain==null || vm.IngameUI==null || Director.instance==null || EditorDirector.instance==null || GameMap.instance==null || spriteLoader.instance==null || !spriteLoader.instance.spritesLoaded)return;
                    Require(!Director.instance.SimRunning,"Refusing running map");Director.instance.SetWaitCursor();vm.InitNewScene(Enums.SceneIDS.MapEditor);
                    EditorDirector.instance.createNewMap(160,Enums.GameModes.BUILD,false,false);stage=1;next=now+2;return;
                }
                lock(ships.EngineLock)
                {
                    if(stage==1)
                    {
                        if(!vm.IsMapEditorMode || !Director.instance.SimRunning)return;
                        for(int y=385;y<=435;y++)for(int x=405;x<=450;x++)if(WaterMap.InBounds(x,y))paint.Enqueue((x,y));
                        stage=2;return;
                    }
                    if(stage==2)
                    {
                        int sea=(int)Enum.Parse(typeof(Enums.eMappers),"MAPPER_SEA");
                        for(int n=0;n<32 && paint.Count>0;n++){var p=paint.Dequeue();EngineInterface.StartMapperItem(sea);EngineInterface.PlaceMapperItem(sea,p.x,p.y,1,1,false,false,1);}
                        if(paint.Count>0)return;MainControls.instance.StopAllPlacement();stage=3;next=now+2;return;
                    }
                    if(stage==3)
                    {
                        // Discover the exact coast produced by the genuine editor painter.
                        FishingSite site=null;
                        for(int x=397;x<=405 && site==null;x++)FishingSite.TryFind(x,403,WaterMap.IsWalkableLand,WaterMap.IsWater,out site);
                        Require(site!=null,"No coast berth on native sea painter fixture");
                        Require(!FishingSite.TryFind(375,403,WaterMap.IsWalkableLand,WaterMap.IsWater,out _),"Inland dock allowed");
                        int keepType=(int)eStructs.STRUCT_KEEP_ONE;
                        Require(Prefab((int)eMappers.MAPPER_KEEP1,378,384,7,keepType)>0,"Native keep fixture failed");
                        // The map-editor fixture has no ordinary skirmish stockpile
                        // placement state. Bypass applies ONLY to the test storage
                        // building; the Fishing Wharf itself uses full native rules.
                        long stockpile=GameBuildingManagerAPI.Instance.CreatePrefab(1,365,398,eMappers.MAPPER_STORES,5,0,true,true);
                        Note("Fixture stockpile result="+stockpile);
                        if(stockpile==0)
                        {
                            // Some map-editor maps only accept the Stores mapper
                            // through the editor cursor, unlike normal structures.
                            EngineInterface.StartMapperItem((int)eMappers.MAPPER_STORES);
                            EngineInterface.PlaceMapperItem((int)eMappers.MAPPER_STORES,365,398,1,1,false,false,1);
                            MainControls.instance.StopAllPlacement();
                        }
                        bool hasStorage=false;
                        var existingBuildings=GameBuildingManagerAPI.Instance.GetBuildingsAsSpan();
                        for(int i=0;i<existingBuildings.Length;i++)if(existingBuildings[i].r_BuildingType==eStructs.STRUCT_GOODS_YARD &&
                            existingBuildings[i].r_PlayerIdOwner==1 &&
                            (existingBuildings[i].r_AliveState==AliveState.IsAlive || existingBuildings[i].r_AliveState==AliveState.NeedsInit))
                            {hasStorage=true;storageId=i+1;storageGlobal=(int)existingBuildings[i].r_GlobalId;break;}
                        Require(hasStorage,"Native stockpile fixture failed (prefab and editor mapper)");
                        stage=30;next=now+2;return;
                    }
                    if(stage==30)
                    {
                        FishingSite site=null;
                        for(int x=397;x<=405 && site==null;x++)FishingSite.TryFind(x,403,WaterMap.IsWalkableLand,WaterMap.IsWater,out site);
                        Require(site!=null,"Coast disappeared while stockpile initialized");
                        woodCost=GameBuildingManagerAPI.Instance.GetWoodCost(eStructs.STRUCT_HUNTERS_HUT);
                        bool added=GamePlayerManagerAPI.Instance.TryAddGood(1,eGoods.STORED_WOOD_PLANKS,50);
                        if(!added && woodAttempts==0)
                            added=GameBuildingManagerAPI.Instance.AddGoodToGoodsyard(storageId,storageGlobal,eGoods.STORED_WOOD_PLANKS,50,100,true);
                        woodBefore=GamePlayerManagerAPI.Instance.GetGoodAmount(1,eGoods.STORED_WOOD_PLANKS);
                        if(!added && woodBefore<woodCost)
                        {
                            Require(++woodAttempts<12,"Could not stockpile fixture wood after storage initialized");
                            next=now+1;return;
                        }
                        Require(woodBefore>=woodCost,"Fixture could not afford Fishing Wharf");
                        Require(!placement.RequestPaidFromCursorForAudit(375,403,1),"Inland paid placement queued");
                        int[] dx={0,1,0,-1},dy={-1,0,1,0};
                        int waterX=site.X+1+dx[site.Direction]*2,waterY=site.Y+1+dy[site.Direction]*2;
                        Require(WaterMap.IsWater(waterX,waterY),"Fishing Wharf test click is not sea");
                        Require(placement.RequestPaidFromCursorForAudit(waterX,waterY,1),"Water-side paid placement did not queue");
                        int gm=(int)eMappers.MAPPER_GRANARY;
                        int gid=Prefab(gm,380,399,4,(int)eStructs.STRUCT_GRANARY);Require(gid>0,"Native granary prefab failed");
                        GameBuildingManagerAPI.Instance.TryGetBuildingById(gid,out GameBuilding* g);granary=(int)g->r_GlobalId;originalMeat=g->r_MeatAmount;
                        Note($"Native granary capacity probe: maxStack={g->r_MaxGoodStackAmount}, bread={g->r_BreadAmount}, cheese={g->r_CheeseAmount}, meat={g->r_MeatAmount}, fruit={g->r_FruitAmount}; no Fish capacity override applied");
                        ordinaryHunter=Prefab(78,377,410,3,7);Require(ordinaryHunter>0,"Ordinary hunter control failed");
                        for(int i=0;i<7;i++)
                        {
                            int worker=(int)GameUnitManagerAPI.Instance.CreateUnitWorld(1,1,(390+i)*8,408*8,8,eChimps.CHIMP_TYPE_PEASANT);
                            Require(worker>0,"Peasant fixture failed");Note("Fixture peasant unit="+worker);
                        }
                        Note($"Paid Fishing Wharf queued from sea {waterX},{waterY} to shore {site.X},{site.Y}, berth {site.BerthX},{site.BerthY}; wood {woodBefore} cost {woodCost}; granary {gid}; seven native idle peasants");
                        stage=4;deadline=now+300;return;
                    }
                    if(stage==4)
                    {
                        if(dock==null)
                        {
                            dock=fishing.Store.Docks.FirstOrDefault();
                            if(dock==null)return;
                            int woodAfter=GamePlayerManagerAPI.Instance.GetGoodAmount(1,eGoods.STORED_WOOD_PLANKS);
                            Require(woodAfter==woodBefore-woodCost,"Paid Fishing Wharf wood debit mismatch: before="+woodBefore+" cost="+woodCost+" after="+woodAfter);
                            Note("Paid coast-only native placement and wood debit verified; tagged dock "+dock.Global);
                        }
                        if(dock.Boat==0)return;
                        Require(dock.Crew.Count==5 && dock.Aboard.Count==5,"Boat departed under-crewed");
                        foreach(int global in dock.Crew)
                        {
                            GameUnit* u=NativeUnit.AliveByGlobal(global,out int id);Require(u!=null,"Crew vanished");
                            int tile=(int)u->r_CurrentPositionTileId;int occupant=GameTileManagerAPI.Instance.GetTileUnitId(tile);int bound=0;
                            while(occupant>0 && bound++<100){Require(occupant!=id,"Aboard worker remains in spatial list");GameUnit* o=NativeUnit.Alive(occupant);Require(o!=null,"Invalid tile list");occupant=NativeUnit.ReadU16(o,0x29E);}
                            Require(bound<100,"Tile occupant list cycle");
                        }
                        int military=(int)GameUnitManagerAPI.Instance.CreateUnitWorld(1,1,dock.Site.BerthX*8,dock.Site.BerthY*8,8,eChimps.CHIMP_TYPE_CATAPULT);
                        var m=ships.TagShip(military,ShipCatalog.Kinds[0],"fishing collision control");
                        var f=ships.OccupiedHullCells(dock.Boat);var militaryCells=ships.OccupiedHullCells(m.GlobalId);
                        long center=WaterMap.Key(dock.Site.BerthX,dock.Site.BerthY);
                        Require(!f.Contains(center) && !militaryCells.Contains(center),"Civilian/military collision was not symmetric");
                        Require(!ships.CanPlaceShip(dock.Site.BerthX,dock.Site.BerthY),"Military/military placement collision lost");
                        Note("Five assigned peasants safely removed from occupancy; civilian/military ignore verified in both directions; military collision preserved");
                        stage=5;return;
                    }
                    if(stage==5)
                    {
                        if(dock.Trips<1)return;
                        Require(dock.Delivered==12 && dock.Cargo==0,"Catch accounting mismatch");
                        Require(dock.CastsTotal>=2,"First voyage returned without multiple net casts");
                        Require(fishing.Store.StockFor(granary,1)==12,"Fish not delivered to correct owned granary");
                        GameBuilding* g=FishingController.Building(granary,out _);Require(g!=null && g->r_MeatAmount==originalMeat,"Native meat changed");
                        GameBuildingManagerAPI.Instance.TryGetBuildingById(ordinaryHunter,out GameBuilding* h);Require(h!=null && h->r_TotalWorkersRequired==1,"Ordinary hunter staffing changed");
                        var save=fishing.Store.Save();var loaded=new FishingStore();loaded.Load(save);Require(loaded.Fish[granary]==12 && loaded.Docks[0].Aboard.Count==4,"Fish save roundtrip mismatch");
                        Note("Native crew gathered/boarded, boat visited "+dock.CastsTotal+
                             " fishing spots with cast/haul phases, carrier walked to granary, twelve Fish deposited, native meat unchanged");
                        stage=6;return;
                    }
                    if(stage==7)
                    {
                        Require(fishing.Store.Docks.Count==1,"Saved dock missing");dock=fishing.Store.Docks[0];
                        Require(dock.Delivered>=12 && fishing.Store.Fish[granary]>=12,"Saved Fish stock lost");
                        if(dock.Trips<2)return;
                        Require(dock.Delivered==24 && fishing.Store.Fish[granary]==24,"Post-load catch duplicated or lost");
                        Require(dock.CastsTotal>=4,"Two voyages did not include repeated net casts");
                        Finish(true,"Paid coastal wharf, two multi-stop Fish deliveries and native save/load; visible deck work and granary HUD await manual review; Fish consumption not implemented");
                    }
                }
            }
            catch(Exception ex){Finish(false,ex.ToString());}
        }
        private int Prefab(int mapper,int x,int y,int size,int type)
        {
            var api=GameBuildingManagerAPI.Instance;long resultCode=api.CreatePrefab(1,x,y,(eMappers)mapper,size,0,true);
            Note($"Prefab mapper={mapper} result={resultCode} at {x},{y}");
            var all=api.GetBuildingsAsSpan();
            for(int i=0;i<all.Length;i++)if((int)all[i].r_BuildingType==type && all[i].r_TilePositionXBegin==x && all[i].r_TilePositionYBegin==y)return i+1;
            return 0;
        }
        private void Finish(bool pass,string s){done=true;Note((pass?"PASS ":"FAIL ")+s);File.WriteAllText(result,(pass?"PASS":"FAIL")+Environment.NewLine+s);Application.Quit();}
    }
}
