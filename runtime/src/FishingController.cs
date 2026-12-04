using System;
using System.Linq;
using System.Runtime.InteropServices;
using CrusaderDE;
using RedBird.Abstractions.Hooks;
using RedBird.Abstractions.Hooks.Transaction;
using RedBird.Backends.NativeX64;
using RedBird.Core.Memory;
using RedBird.X64.Hooks;
using RedBird.X64.Hooks.Transaction;
using SHCDESE.API;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;

namespace ByzantineNaval
{
    // Single-player Fishing Wharf prototype. Native routines are pinned by
    // NativeBuildGuard; only tagged Hunter Huts enter this controller.
    internal sealed unsafe class FishingController : IDisposable
    {
        internal const string SaveKey="ByzantineNaval.Fisheries";
        internal const int CrewRequired=5, CatchSize=12, Range=24;
        private readonly FishingSaveState saveState;
        internal FishingStore Store=>saveState.Store;
        internal bool IsReady=>saveState.IsReady;
        private readonly ShipController ships;
        private readonly IntPtr units, current, currentBuilding, requiredWorkforce;
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Assign(IntPtr m,ushort type,int b,int owner,int slot);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void UnitOp(IntPtr m,int id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void HunterTick();
        private readonly Assign assign;
        private readonly UnitOp unlink,restore;
        private readonly HunterTick hunterCallback;
        private readonly HunterTick buildingCallback;
        private readonly UnitOp workforceCallback;
        private readonly DetourHandle<HunterTick> hunter=new DetourHandle<HunterTick>();
        private readonly DetourHandle<HunterTick> hut=new DetourHandle<HunterTick>();
        private readonly DetourHandle<UnitOp> workforce=new DetourHandle<UnitOp>();
        private readonly HookTransaction hooks;
        private readonly ScanRegion region;
        private int lastTick,activeTicks;
        private long saveEpoch;
        internal int FishingTicks=480;
        internal FishingController(ShipController controller,IntPtr module,FishingSaveState state)
        {
            saveState=state??throw new ArgumentNullException(nameof(state));
            saveEpoch=state.Epoch;
            ships=controller;units=IntPtr.Add(module,0x67E8400);current=IntPtr.Add(module,0x9302C4);
            currentBuilding=IntPtr.Add(module,0x8F9BE4);requiredWorkforce=IntPtr.Add(module,0x379AE38);
            assign=Marshal.GetDelegateForFunctionPointer<Assign>(IntPtr.Add(module,0x190B30));
            unlink=Marshal.GetDelegateForFunctionPointer<UnitOp>(IntPtr.Add(module,0x186AD0));
            restore=Marshal.GetDelegateForFunctionPointer<UnitOp>(IntPtr.Add(module,0x196FD0));
            region=ScanRegion.FromModule(module,"CrusaderDE.dll (fishing worker prototype)");
            hooks=new HookTransaction(region,null,new HookTransactionOptions { FailureMode=TransactionFailureMode.RollbackAndThrow,
                Backend=new NativeDetourBackend(new NativeDetourOptions{SuspendThreadsDuringPatch=false}),OwnsHooks=true});
            hunterCallback=Hunter;hooks.AddDetour(hunter,HookTarget.FromRva(0x12FC70),hunterCallback);
            buildingCallback=Hut;hooks.AddDetour(hut,HookTarget.FromRva(0xAE570),buildingCallback);
            workforceCallback=Workforce;hooks.AddDetour(workforce,HookTarget.FromRva(0xC98A0),workforceCallback);
            if(!hooks.Commit().IsCompleteSuccess)throw new InvalidOperationException("Fishing worker hook failed");
            GameTimeManagerAPI.Instance.OnTick+=Tick;
        }
        public void Dispose(){GameTimeManagerAPI.Instance.OnTick-=Tick;hooks.Dispose();region.Dispose();}

        internal static GameBuilding* Building(int global,out int id)
        {
            var span=GameBuildingManagerAPI.Instance.GetBuildingsAsSpan();
            for(int i=0;i<span.Length;i++) if(span[i].r_GlobalId==(uint)global &&
                (span[i].r_AliveState==AliveState.IsAlive || span[i].r_AliveState==AliveState.NeedsInit) &&
                GameBuildingManagerAPI.Instance.TryGetBuildingById(i+1,out GameBuilding* b)){id=i+1;return b;}
            id=0;return null;
        }
        internal FishingDock TagDock(int id,FishingSite site)
        {
            lock(ByzantineSdk.GameSimulationAPI.SyncRoot)
            {
            if(!IsReady)return null;
            if(!GameBuildingManagerAPI.Instance.TryGetBuildingById(id,out GameBuilding* b) || b->r_BuildingType!=eStructs.STRUCT_HUNTERS_HUT || b->r_PlayerIdOwner<1) return null;
            if(Store.Docks.Any(d=>d.Global==(int)b->r_GlobalId))return null;
            var d=new FishingDock {Global=(int)b->r_GlobalId,Owner=b->r_PlayerIdOwner,Site=site,RandomState=b->r_GlobalId^0xA5D3F719u};
            b->r_TotalWorkersRequired=CrewRequired;Store.Docks.Add(d);Note(d,"tagged Hunter's Hut placeholder, five real worker slots");return d;
            }
        }
        private void Hunter()
        {
            try
            {
                int id=Marshal.ReadInt32(current);GameUnit* u=NativeUnit.Alive(id);
                if(u!=null && Store.Docks.Any(d=>d.Global==(int)u->r_LinkedProductionBuildingGlobalId && d.Owner==NativeUnit.Owner(u)))return;
            }
            catch(Exception ex){NavalLog.Once("fish-hunter",ex.ToString(),true);}
            hunter.Original();
        }
        private FishingDock DockFor(int buildingId)
        {
            if(Store.Docks.Count==0 || buildingId<=0)return null;
            if(!GameBuildingManagerAPI.Instance.TryGetBuildingById(buildingId,out GameBuilding* b) || b==null)return null;
            return Store.Docks.FirstOrDefault(d=>d.Global==(int)b->r_GlobalId && d.Owner==b->r_PlayerIdOwner);
        }
        private void Hut()
        {
            // The native hut spawns another entity into worker slot 1 and reuses
            // adjacent fields for meat processing. None of that belongs to a dock.
            if(DockFor(Marshal.ReadInt32(currentBuilding))!=null)return;
            hut.Original();
        }
        private static GameUnit* Present(int global,out int id)
        {
            id=GameUnitManagerAPI.Instance.GetByGlobalId(global);
            if(id<=0 || !GameUnitManagerAPI.Instance.TryGetUnitById(id,out GameUnit* u) || u==null || u->r_GlobalId!=(uint)global)return null;
            return u->r_AliveState==AliveState.IsAlive || u->r_AliveState==AliveState.NeedsInit ? u : null;
        }
        private void Workforce(IntPtr manager,int id)
        {
            var d=DockFor(id);if(d==null){workforce.Original(manager,id);return;}
            GameBuildingManagerAPI.Instance.TryGetBuildingById(id,out GameBuilding* b);
            int count=d.Crew.Count(g=>Present(g,out _)!=null);
            b->r_TotalWorkersRequired=CrewRequired;b->r_TotalCurrentWorkers=(ushort)count;b->r_TotalMissingWorkers=(ushort)(CrewRequired-count);
            // Scoped counterpart of 0xC98A0's player shortage accumulation.
            // Crew identities live in mod save data: the native structure has only
            // FOUR real global-ID slots; a fifth would overwrite production state.
            if(*((byte*)b+0x296)==0)
            {
                IntPtr shortage=IntPtr.Add(requiredWorkforce,d.Owner*0x583C);
                Marshal.WriteInt32(shortage,Marshal.ReadInt32(shortage)+CrewRequired-count);
            }
        }
        private void Tick(int tick)
        {
            if(!IsReady)return;
            lock(ByzantineSdk.GameSimulationAPI.SyncRoot)
            {
            if(!IsReady)return;
            long epoch=saveState.Epoch;
            if(saveEpoch!=epoch){saveEpoch=epoch;lastTick=activeTicks=0;}
            if(GameNetworkAPI.IsMultiplayerGame())return;
            int elapsed=lastTick==0?1:Math.Max(0,Math.Min(64,tick-lastTick));lastTick=tick;
            if(GameData.Instance?.app_mode==16 && GameData.Instance.lastGameState!=null)
                activeTicks=Math.Min(128,activeTicks+elapsed);
            if((tick&63)==0 && activeTicks>=64)
                try
                {
                    Store.Reconcile(global=>
                    {
                        GameBuilding* g=Building(global,out _);
                        return g!=null && g->r_AliveState==AliveState.IsAlive &&
                            g->r_BuildingType==eStructs.STRUCT_GRANARY ? g->r_PlayerIdOwner : 0;
                    });
                }
                catch(Exception ex){NavalLog.Once("fish-reconcile","Fish stock reconciliation deferred: "+ex,true);}
            foreach(var d in Store.Docks.ToArray())
                try{Update(d,tick,elapsed);}catch(Exception ex){d.Phase=FishingPhase.Blocked;NavalLog.Once("fish-"+d.Global,"Fishery safely stopped: "+ex,true);}
            }
        }
        private void Update(FishingDock d,int tick,int elapsed)
        {
            GameBuilding* b=Building(d.Global,out int bid);
            if(b==null || b->r_PlayerIdOwner!=d.Owner){Retire(d);return;}
            if(b->r_AliveState==AliveState.NeedsInit)return;
            if(d.Phase==FishingPhase.Blocked)return;
            foreach(int g in d.Aboard)
            {
                GameUnit* boarded=Present(g,out int boardedId);if(boarded==null)continue;
                NativeUnit.WriteU16(boarded,NativeUnit.UnavailableOffset,1);
                if(!GameUnitManagerAPI.Instance.IsVisualHidden(boardedId))GameUnitManagerAPI.Instance.SetVisualHidden(boardedId,true);
                GameUnitManagerAPI.Instance.SetSelectable(boardedId,false);
            }
            if(d.Phase!=FishingPhase.Staffing && d.Crew.Any(g=>NativeUnit.AliveByGlobal(g,out _)==null))
            {ResetTrip(d,"crew member lost; returning surviving crew to the wharf");return;}
            if(d.Phase==FishingPhase.Staffing)
            {
                b->r_TotalWorkersRequired=CrewRequired;
                if((tick&15)!=0)return;
                for(int slot=0;slot<CrewRequired;slot++)
                {
                    int id=0;GameUnit* u=slot<d.Crew.Count?Present(d.Crew[slot],out id):null;
                    if(u==null)
                    {
                        // All crew use the same valid land entrance, not a fifth
                        // invented access/worker array entry.
                        id=assign(units,6,bid,d.Owner,0);
                        if(id==0)continue;
                        u=NativeUnit.Alive(id);
                        if(u==null)continue;
                        NativeUnit.WriteU16(u,0x392,(ushort)slot);NativeUnit.WriteU16(u,0x394,(ushort)bid);
                        int reserved=NativeUnit.Global(u);
                        if(slot<d.Crew.Count)d.Crew[slot]=reserved;else d.Crew.Add(reserved);
                        Note(d,"assigned existing peasant "+id+" to crew slot "+slot);
                    }
                    if(u->r_AliveState!=AliveState.IsAlive || (int)u->r_UnitChimp!=6)continue;
                    int g=NativeUnit.Global(u);
                    if(!d.Aboard.Contains(g))EnsureWalkingVisible(d,u,id,g,b);
                    if((int)u->r_UnitChimp==6 && !d.Aboard.Contains(g) && !NativeUnit.IsMoving(u))
                    {
                        if(Near(u,b->r_TileAccessPositionX,b->r_TileAccessPositionY,0))Board(d,g);
                        else GameUnitManagerAPI.Instance.MoveToTile(id,b->r_TileAccessPositionX,b->r_TileAccessPositionY);
                    }
                }
                if(d.Crew.Count!=CrewRequired || d.Aboard.Count!=CrewRequired)return;
                if(d.Boat==0)
                {
                    if(!ships.CanPlaceFishingBoat(d.Site.BerthX,d.Site.BerthY))return;
                    int id=(int)GameUnitManagerAPI.Instance.CreateUnitWorld(d.Owner,d.Owner,d.Site.BerthX*8,d.Site.BerthY*8,8,eChimps.CHIMP_TYPE_CATAPULT);
                    var s=ships.TagShip(id,ShipCatalog.Kinds[3],"crewed fishery");if(s==null)return;d.Boat=s.GlobalId;
                    Note(d,"boat created only after full crew boarded");return;
                }
                if(d.Remaining>0){d.Remaining=Math.Max(0,d.Remaining-elapsed);return;}
                BeginTrip(d);return;
            }
            GameUnit* boat=NativeUnit.AliveByGlobal(d.Boat,out _);
            if(boat==null){ResetTrip(d,"boat lost; preparing replacement voyage");return;}
            if((tick&63)==0)GameUnitManagerAPI.Instance.SetSelectable(GameUnitManagerAPI.Instance.GetByGlobalId(d.Boat),false);
            if(d.Phase==FishingPhase.Outbound)
            {
                if(Arrived(boat,d.TargetX,d.TargetY))
                {
                    d.Phase=FishingPhase.Fishing;d.Remaining=d.CastTicks(FishingTicks);
                    Note(d,"casting net at stop "+(d.CastsCompleted+1)+"/"+d.CastsPlanned+" at "+d.TargetX+","+d.TargetY);
                }
            }
            else if(d.Phase==FishingPhase.Fishing)
            {
                d.Remaining=Math.Max(0,d.Remaining-elapsed);
                if(d.Remaining==0)
                {
                    d.Phase=FishingPhase.Hauling;d.Remaining=d.HaulTicks(FishingTicks);
                    Note(d,"hauling net at stop "+(d.CastsCompleted+1)+"/"+d.CastsPlanned);
                }
            }
            else if(d.Phase==FishingPhase.Hauling)
            {
                d.Remaining=Math.Max(0,d.Remaining-elapsed);
                if(d.Remaining!=0)return;
                d.FinishHaul(CatchSize);
                Note(d,"net aboard; accumulated Fish="+d.Cargo+" after "+d.CastsCompleted+" stops");
                if(d.CastsCompleted<d.CastsPlanned && TrySailToFishingSpot(d))return;
                d.Phase=FishingPhase.ReturnPending;
            }
            if(d.Phase==FishingPhase.ReturnPending)
            {
                // Retry a blocked berth without awarding the same catch twice.
                if(d.Remaining>0){d.Remaining=Math.Max(0,d.Remaining-elapsed);return;}
                if(ships.SailAutomatic(d.Boat,d.Site.BerthX,d.Site.BerthY))
                {d.Phase=FishingPhase.Returning;Note(d,"catch aboard; returning to home berth");}
                else d.Remaining=64;
            }
            else if(d.Phase==FishingPhase.Returning)
            {
                if(!Arrived(boat,d.Site.BerthX,d.Site.BerthY))return;
                if(!FindGranary(d,out GameBuilding* granary))return;
                Unboard(d,d.Crew[0]);GameUnit* u=NativeUnit.AliveByGlobal(d.Crew[0],out int id);
                u->r_CarryOverGoodsAmount=(ushort)d.Cargo;
                GameUnitManagerAPI.Instance.MoveToTile(id,granary->r_TileAccessPositionX,granary->r_TileAccessPositionY);
                d.Phase=FishingPhase.Delivery;Note(d,"carrier disembarked; walking catch to granary "+d.Granary);
            }
            else if(d.Phase==FishingPhase.Delivery)
            {
                GameBuilding* g=Building(d.Granary,out _);GameUnit* u=NativeUnit.AliveByGlobal(d.Crew[0],out int id);
                if(g==null || g->r_PlayerIdOwner!=d.Owner){d.Phase=FishingPhase.Returning;return;}
                if(!Arrived(u,g->r_TileAccessPositionX,g->r_TileAccessPositionY))return;
                int stored=Store.StockFor(d.Granary,d.Owner);
                if(stored>=100)
                {
                    int previous=d.Granary;
                    if(FindGranary(d,out GameBuilding* alternate) && d.Granary!=previous)
                        GameUnitManagerAPI.Instance.MoveToTile(id,alternate->r_TileAccessPositionX,alternate->r_TileAccessPositionY);
                    return;
                }
                // Prototype ledger capacity, separate from native food. Full consumption/HUD
                // integration is intentionally not advertised by this experimental adapter.
                int accepted=Store.Deposit(d.Granary,d.Owner,d.Cargo,Math.Max(0,100-stored));
                d.Cargo-=accepted;d.Delivered+=accepted;u->r_CarryOverGoodsAmount=(ushort)d.Cargo;
                if(d.Cargo!=0)return; // Full granary keeps catch in the carrier's hands.
                GameUnitManagerAPI.Instance.MoveToTile(id,b->r_TileAccessPositionX,b->r_TileAccessPositionY);
                d.Phase=FishingPhase.ReturnCarrier;d.Trips++;Note(d,"delivered Fish="+accepted+"; native meat unchanged");
            }
            else if(d.Phase==FishingPhase.ReturnCarrier)
            {
                GameUnit* u=NativeUnit.AliveByGlobal(d.Crew[0],out _);
                if(Arrived(u,b->r_TileAccessPositionX,b->r_TileAccessPositionY)){Board(d,d.Crew[0]);BeginTrip(d);}
            }
        }
        private static void EnsureWalkingVisible(FishingDock d,GameUnit* u,int id,int global,GameBuilding* home)
        {
            var api=GameUnitManagerAPI.Instance;
            bool hidden=api.IsVisualHidden(id),invisible=u->r_IsInvisible!=0;
            if(hidden)api.SetVisualHidden(id,false);
            if(invisible)api.SetIsInvisible(id,false);
            NavalLog.Once("fish-walk-"+global,
                "FISHERY #"+d.Global+" worker "+id+" initialized for land walk from "+
                NativeUnit.TileX(u)+","+NativeUnit.TileY(u)+" to "+
                home->r_TileAccessPositionX+","+home->r_TileAccessPositionY+
                "; visualHidden="+hidden+" nativeInvisible="+invisible+
                "; restoredVisible="+(hidden || invisible));
        }
        private void BeginTrip(FishingDock d)
        {
            if(NativeUnit.AliveByGlobal(d.Boat,out _)==null)return;
            d.PlanVoyage();
            if(!TrySailToFishingSpot(d))d.Remaining=64;
        }
        private bool TrySailToFishingSpot(FishingDock d)
        {
            for(int attempt=0;attempt<32;attempt++)
            {
                int dx=d.Next(Range*2+1)-Range,dy=d.Next(Range*2+1)-Range;
                if(dx*dx+dy*dy>Range*Range || dx*dx+dy*dy<64)continue;
                int x=d.Site.BerthX+dx,y=d.Site.BerthY+dy;
                if(d.CastsCompleted>0 && NativeUnit.Chebyshev(x,y,d.TargetX,d.TargetY)<8)continue;
                if(!ShipFootprint.Fits(x,y,WaterMap.IsWater))continue;
                if(!ships.SailAutomatic(d.Boat,x,y))continue;
                d.TargetX=x;d.TargetY=y;d.Remaining=0;d.Phase=FishingPhase.Outbound;
                Note(d,"departing to fishing water "+x+","+y+" for stop "+(d.CastsCompleted+1)+"/"+d.CastsPlanned);
                return true;
            }
            return false;
        }
        internal void Board(FishingDock d,int global)
        {
            if(d.Aboard.Contains(global))return;
            GameUnit* u=NativeUnit.AliveByGlobal(global,out int id);if(u==null || NativeUnit.IsMoving(u))return;
            // Correct linked-list removal, including a non-head occupant. No tile-head clearing.
            unlink(units,id);NativeUnit.WriteU16(u,0x354,1);
            NativeUnit.WriteU16(u,NativeUnit.FrozenOffset,1);
            NativeUnit.WriteU16(u,NativeUnit.UnavailableOffset,1);
            GameUnitManagerAPI.Instance.SetVisualHidden(id,true);
            GameUnitManagerAPI.Instance.SetIsInvisible(id,true);GameUnitManagerAPI.Instance.SetSelectable(id,false);
            d.Aboard.Add(global);Note(d,"boarded worker "+id);
        }
        internal void Unboard(FishingDock d,int global)
        {
            if(!d.Aboard.Remove(global))return;
            GameUnit* u=NativeUnit.AliveByGlobal(global,out int id);if(u==null)return;
            NativeUnit.WriteU16(u,NativeUnit.FrozenOffset,0);restore(units,id);
            NativeUnit.WriteU16(u,NativeUnit.UnavailableOffset,0);GameUnitManagerAPI.Instance.SetVisualHidden(id,false);
            GameUnitManagerAPI.Instance.SetIsInvisible(id,false);GameUnitManagerAPI.Instance.SetSelectable(id,true);
        }
        private bool FindGranary(FishingDock d,out GameBuilding* found)
        {
            found=null;int best=int.MaxValue;
            var all=GameBuildingManagerAPI.Instance.GetBuildingsAsSpan();
            for(int i=0;i<all.Length;i++)
            {
                ref GameBuilding b=ref all[i];
                if(b.r_AliveState!=AliveState.IsAlive || b.r_PlayerIdOwner!=d.Owner || b.r_BuildingType!=eStructs.STRUCT_GRANARY)continue;
                if(Store.StockFor((int)b.r_GlobalId,d.Owner)>=100)continue;
                int dist=NativeUnit.Chebyshev(d.Site.X,d.Site.Y,b.r_TileAccessPositionX,b.r_TileAccessPositionY);
                if(dist>=best)continue;
                if(!GameBuildingManagerAPI.Instance.TryGetBuildingById(i+1,out found))continue;
                best=dist;d.Granary=(int)b.r_GlobalId;
            }
            return found!=null;
        }
        private void Retire(FishingDock d)
        {
            foreach(int g in d.Crew)Unboard(d,g);
            int boatId=GameUnitManagerAPI.Instance.GetByGlobalId(d.Boat);
            if(boatId>0)GameUnitManagerAPI.Instance.DeleteUnitSafe(boatId);
            Store.Docks.Remove(d);Note(d,"workplace removed; crew restored for native job reassignment");
        }
        private void ResetTrip(FishingDock d,string reason)
        {
            foreach(int g in d.Aboard.ToArray())Unboard(d,g);
            GameBuilding* home=Building(d.Global,out _);
            foreach(int g in d.Crew)
            {
                GameUnit* u=NativeUnit.AliveByGlobal(g,out int id);
                if(u==null)continue;
                u->r_CarryOverGoodsAmount=0;
                if(home!=null && !NativeUnit.IsMoving(u) &&
                   !Near(u,home->r_TileAccessPositionX,home->r_TileAccessPositionY,0))
                    GameUnitManagerAPI.Instance.MoveToTile(id,home->r_TileAccessPositionX,home->r_TileAccessPositionY);
            }
            int boatId=GameUnitManagerAPI.Instance.GetByGlobalId(d.Boat);
            if(boatId>0)GameUnitManagerAPI.Instance.DeleteUnitSafe(boatId);
            d.Crew.RemoveAll(g=>NativeUnit.AliveByGlobal(g,out _)==null);
            d.Boat=d.Cargo=d.Granary=d.Remaining=d.CastsPlanned=d.CastsCompleted=0;
            d.Phase=FishingPhase.Staffing;
            Note(d,reason);
        }
        private static bool Near(GameUnit* u,int x,int y,int range) => u!=null && NativeUnit.Chebyshev(NativeUnit.TileX(u),NativeUnit.TileY(u),x,y)<=range;
        private static bool Arrived(GameUnit* u,int x,int y)=>Near(u,x,y,0) && !NativeUnit.IsMoving(u);
        private static void Note(FishingDock d,string s)=>NavalLog.Info("FISHERY #"+d.Global+" "+d.Phase+": "+s);
    }
}
