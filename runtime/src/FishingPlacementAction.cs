using System;
using System.Collections.Generic;
using ByzantineSdk;
using R3;
using SHCDESE.API;
using SHCDESE.EventAPI;
using SHCDESE.EventAPI.Buildings;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;

namespace ByzantineNaval
{
    // A scoped Hunter Hut variant. The ordinary Hunter button and all ordinary
    // Hunter Huts continue through the unmodified native placement path.
    internal sealed unsafe class FishingPlacementAction : IDisposable
    {
        private const int Scale=3;
        private const eMappers Mapper=eMappers.MAPPER_HUNTER;
        private const eStructs Type=eStructs.STRUCT_HUNTERS_HUT;
        private static readonly eGoods[] ChargedGoods={eGoods.STORED_WOOD_PLANKS,eGoods.STORED_STONE_BLOCKS,
            eGoods.STORED_IRON_INGOTS,eGoods.STORED_PITCH_RAW};
        private readonly FishingController fishing;
        private readonly List<IDisposable> subscriptions=new List<IDisposable>();
        private readonly Queue<Request> pending=new Queue<Request>();
        private bool arming,armed,creating,disposed;
        private int epoch;
        private sealed class Request { internal int X,Y,Direction,Owner,Epoch,MapSize; }

        internal FishingPlacementAction(FishingController controller)
        {
            fishing=controller;
            subscriptions.Add(GameMapperAPI.OnStarted.Observable.Subscribe(Started));
            subscriptions.Add(GameMapperAPI.OnPlacement.Observable.Subscribe(Placement));
            subscriptions.Add(BuildingR3EventHooks.OnPlacementValidation.Observable.Subscribe(Validation));
            subscriptions.Add(MapLoaderR3EventHooks.OnUnloadMap.Observable.Subscribe(_=>Reset()));
            subscriptions.Add(MapLoaderR3EventHooks.OnLoadMap.Observable.Subscribe(_=>Reset()));
            subscriptions.Add(MapLoaderR3EventHooks.OnLoadSave.Observable.Subscribe(_=>Reset()));
            GameTimeManagerAPI.Instance.OnTick+=Tick;
        }
        internal bool CanAfford(int owner)
        {
            if(disposed || !fishing.IsReady || owner<1 || owner>8 || GameNetworkAPI.IsMultiplayerGame())return false;
            var p=GamePlayerManagerAPI.Instance;var b=GameBuildingManagerAPI.Instance;
            return p.GetGoodAmount(owner,eGoods.STORED_WOOD_PLANKS)>=b.GetWoodCost(Type) &&
                p.GetGoodAmount(owner,eGoods.STORED_STONE_BLOCKS)>=b.GetStoneCost(Type) &&
                p.GetGoodAmount(owner,eGoods.STORED_IRON_INGOTS)>=b.GetIronIngotCost(Type) &&
                p.GetGoodAmount(owner,eGoods.STORED_PITCH_RAW)>=b.GetRawPitchCost(Type) &&
                p.GetPlayerGold(owner)>=b.GetGoldCost(Type);
        }
        internal bool Begin()
        {
            int owner=GamePlayerManagerAPI.Instance.GetLocalPlayerId();
            if(disposed || !GameMapperAPI.IsAvailable || !CanAfford(owner) || MainControls.instance==null)return false;
            arming=true;
            try{return GameMapperAPI.BeginPlacement(Mapper) && armed;}
            finally{arming=false;}
        }
        private void Started(MapperStartedEventArgs e)
        {
            // A later ordinary Hunter placement must never inherit our variant.
            armed=arming && e.Mapper==(int)Mapper && e.Result>=0;
        }
        private void Validation(BuildingPlacementValidationEventArgs e)
        {
            if(e.Phase!=EventHookPhase.Pre || (!armed && !creating) || e.Mappers!=Mapper ||
               e.PlayerId!=GamePlayerManagerAPI.Instance.GetLocalPlayerId())return;
            if(creating)
            {
                // The actual Hunter carrier is still made on land, with the
                // native validator fully in charge of its footprint.
                if(!Site(e.TileX,e.TileY,e.PlayerId,out _))
                {e.CustomValidationRules=true;e.ForceBlockPlacementState=true;}
                return;
            }
            // Native Hunter preview treats a water click as blocked. Our
            // shoreline resolver instead previews the land anchor plus berth.
            bool valid=CanAfford(e.PlayerId) && CursorSite(e.TileX,e.TileY,e.PlayerId,out _);
            e.CustomValidationRules=true;e.ForceBlockPlacementState=!valid;
        }
        private void Placement(MapperPlacementEventArgs e)
        {
            if(e.Phase!=EventHookPhase.Pre || !armed || e.Mapper!=(int)Mapper || !e.IsCommittedClick || e.SkipOriginal ||
               e.PlayerId!=GamePlayerManagerAPI.Instance.GetLocalPlayerId())return;
            e.SkipOriginal=true;
            int cx=e.CursorTileX,cy=e.CursorTileY;
            if(!e.InGame || !QueueFromCursor(cx,cy,e.PlayerId,out FishingSite site))
            {NavalLog.Info("Fishing Wharf shoreline click rejected at "+cx+","+cy+
                "; affordable="+CanAfford(e.PlayerId)+"; sea="+WaterMap.IsWater(cx,cy)+
                "; keep="+GamePlayerManagerAPI.Instance.GetPlayerKeepId(e.PlayerId));return;}
            NavalLog.Info("Fishing Wharf paid build queued from "+cx+","+cy+" to land "+site.X+","+site.Y+
                " and water berth "+site.BerthX+","+site.BerthY);
        }
        internal bool RequestPaidForAudit(int topLeftX,int topLeftY,int owner)=>QueuePaid(topLeftX,topLeftY,owner);
        internal bool RequestPaidFromCursorForAudit(int cursorX,int cursorY,int owner)=>QueueFromCursor(cursorX,cursorY,owner,out _);
        private bool QueueFromCursor(int cx,int cy,int owner,out FishingSite site)
        {
            site=null;
            if(!CanAfford(owner) || !CursorSite(cx,cy,owner,out site))return false;
            return QueueSite(site,owner);
        }
        private bool QueuePaid(int x,int y,int owner)
        {
            if(!CanAfford(owner) || !Site(x,y,owner,out FishingSite site))return false;
            return QueueSite(site,owner);
        }
        private bool QueueSite(FishingSite site,int owner)
        {
            if(!fishing.IsReady || pending.Count>=64)return false;
            pending.Enqueue(new Request{X=site.X,Y=site.Y,Direction=site.Direction,Owner=owner,
                Epoch=epoch,MapSize=GameTileManagerAPI.Instance.GetCurrentMapSize()});
            return true;
        }
        private static bool Site(int x,int y,int owner,out FishingSite site)=>FishingSite.TryFind(x,y,
            WaterMap.IsWalkableLand,WaterMap.IsWater,(ax,ay)=>AccessFromKeep(owner,ax,ay),out site);
        private static bool CursorSite(int x,int y,int owner,out FishingSite site)=>FishingSite.TryFindNear(x,y,
            WaterMap.IsWalkableLand,WaterMap.IsWater,(ax,ay)=>AccessFromKeep(owner,ax,ay),out site);
        private static bool AccessFromKeep(int owner,int x,int y)
        {
            if(!WaterMap.IsWalkableLand(x,y) || GamePlayerManagerAPI.Instance.GetPlayerKeepId(owner)<=0)return false;
            var door=GamePlayerManagerAPI.Instance.GetPlayerKeepDoorPosition(owner);
            var paths=GamePathingManagerAPI.Instance;
            int entrance=paths.GetPathComponentId(x,y),keep=paths.GetPathComponentId(door.X,door.Y);
            return entrance>0 && keep>0 && paths.ArePathComponentsConnected(owner,entrance,keep);
        }
        private void Tick(int tick)
        {
            if(disposed || !fishing.IsReady || pending.Count==0)return;
            lock(GameSimulationAPI.SyncRoot)
            {
            if(disposed || !fishing.IsReady || pending.Count==0)return;
            if(GameNetworkAPI.IsMultiplayerGame()){pending.Clear();return;}
            for(int n=0;n<8 && pending.Count>0;n++)
            {
                var q=pending.Dequeue();
                if(q.Epoch!=epoch || q.MapSize!=GameTileManagerAPI.Instance.GetCurrentMapSize() ||
                   !CanAfford(q.Owner) || !FishingSite.TryFindFacing(q.X,q.Y,q.Direction,
                       WaterMap.IsWalkableLand,WaterMap.IsWater,(ax,ay)=>AccessFromKeep(q.Owner,ax,ay),out FishingSite site))continue;
                try
                {
                    int[] before=new int[ChargedGoods.Length];
                    var players=GamePlayerManagerAPI.Instance;
                    for(int i=0;i<before.Length;i++)before[i]=players.GetGoodAmount(q.Owner,ChargedGoods[i]);
                    int beforeGold=players.GetPlayerGold(q.Owner);
                    creating=true;
                    long result=GameBuildingManagerAPI.Instance.CreatePrefab(q.Owner,q.X,q.Y,Mapper,Scale,0,false);
                    if(result==0){RestoreDebits(q.Owner,before,beforeGold);NavalLog.Warn("Fishing Wharf native placement rejected at "+q.X+","+q.Y);continue;}
                    int id=Find(q);
                    if(id>0 && !HasExpectedNativeAccess(id,q.X+1,q.Y+3))
                    {
                        bool removed=RemoveAndRefund(id,q.Owner,before,beforeGold);
                        NavalLog.Error("Fishing Wharf native entrance differed from the verified land approach; deletionQueued="+removed+
                            " at "+q.X+","+q.Y);
                        continue;
                    }
                    if(id>0 && !ReconcileCost(q.Owner,before,beforeGold))
                    {
                        bool removed=RemoveAndRefund(id,q.Owner,before,beforeGold);
                        NavalLog.Error("Fishing Wharf failed to debit native Hunter cost; untagged building deletionQueued="+removed);
                        continue;
                    }
                    if(id==0)
                    {
                        // The native call reports success, but no building ID was
                        // found. Do not refund an unidentified live Hunter Hut.
                        NavalLog.Error("Fishing Wharf native build returned success but no building ID at "+q.X+","+q.Y+
                            "; site left untagged; inspect the game before another placement");
                        continue;
                    }
                    if(fishing.TagDock(id,site)==null)
                    {
                        bool removed=RemoveAndRefund(id,q.Owner,before,beforeGold);
                        NavalLog.Error("Fishing Wharf built but could not be tagged; building="+id+
                            " deletionQueued="+removed+" at "+q.X+","+q.Y);continue;
                    }
                    NavalLog.Info("Fishing Wharf built and tagged at "+q.X+","+q.Y+"; native Hunter cost paid");
                }
                catch(Exception ex){NavalLog.Error("Fishing Wharf placement failed: "+ex);}
                finally{creating=false;}
            }
            }
        }
        private static bool HasExpectedNativeAccess(int id,int x,int y)
        {
            return GameBuildingManagerAPI.Instance.TryGetBuildingById(id,out GameBuilding* b) && b!=null &&
                b->r_TileAccessPositionX==x && b->r_TileAccessPositionY==y && !WaterMap.IsWater(x,y);
        }
        private static bool RemoveAndRefund(int id,int owner,int[] before,int beforeGold)
        {
            if(!GameBuildingManagerAPI.Instance.DeleteBuildingSafe(id))
            {
                NavalLog.Error("Fishing Wharf could not remove building "+id+"; resources retained to avoid a free live structure");
                return false;
            }
            RestoreDebits(owner,before,beforeGold);
            return true;
        }
        private static void RestoreDebits(int owner,int[] before,int beforeGold)
        {
            var p=GamePlayerManagerAPI.Instance;
            for(int i=0;i<ChargedGoods.Length;i++)
            {
                int removed=before[i]-p.GetGoodAmount(owner,ChargedGoods[i]);
                if(removed>0 && !p.TryAddGood(owner,ChargedGoods[i],removed))
                    NavalLog.Error("Fishing Wharf rollback could not restore "+ChargedGoods[i]+" x"+removed);
            }
            if(p.GetPlayerGold(owner)<beforeGold && !p.SetPlayerGold(owner,beforeGold))
                NavalLog.Error("Fishing Wharf rollback could not restore gold");
        }
        private static bool ReconcileCost(int owner,int[] before,int beforeGold)
        {
            var p=GamePlayerManagerAPI.Instance;var buildings=GameBuildingManagerAPI.Instance;
            int[] costs={buildings.GetWoodCost(Type),buildings.GetStoneCost(Type),
                buildings.GetIronIngotCost(Type),buildings.GetRawPitchCost(Type)};
            for(int i=0;i<costs.Length;i++)
            {
                int after=p.GetGoodAmount(owner,ChargedGoods[i]);
                int missing=Math.Max(0,costs[i]-(before[i]-after));
                if(missing>0)p.RemoveGood(owner,ChargedGoods[i],missing);
                if(p.GetGoodAmount(owner,ChargedGoods[i])>before[i]-costs[i])return false;
            }
            int goldCost=buildings.GetGoldCost(Type);
            int currentGold=p.GetPlayerGold(owner);
            int remainingGold=Math.Max(0,goldCost-(beforeGold-currentGold));
            if(remainingGold>0 && !p.SetPlayerGold(owner,currentGold-remainingGold))return false;
            return p.GetPlayerGold(owner)<=beforeGold-goldCost;
        }
        private int Find(Request q)
        {
            var span=GameBuildingManagerAPI.Instance.GetBuildingsAsSpan();
            for(int i=0;i<span.Length;i++)
            {
                int global=(int)span[i].r_GlobalId;
                if(span[i].r_BuildingType==Type && span[i].r_PlayerIdOwner==q.Owner &&
                    span[i].r_TilePositionXBegin==q.X && span[i].r_TilePositionYBegin==q.Y &&
                    !fishing.Store.Docks.Exists(d=>d.Global==global))return i+1;
            }
            return 0;
        }
        internal void Update(){if(armed && (MainControls.instance==null || MainControls.instance.CurrentAction!=5))armed=false;}
        private void Reset(){epoch++;pending.Clear();armed=arming=creating=false;}
        public void Dispose()
        {
            if(disposed)return;disposed=true;GameTimeManagerAPI.Instance.OnTick-=Tick;
            foreach(var s in subscriptions)s.Dispose();subscriptions.Clear();pending.Clear();
        }
    }
}
