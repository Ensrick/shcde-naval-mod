using System;
using System.Collections.Generic;
using System.IO;

namespace ByzantineNaval
{
    // Existing numeric values are saved in v1/v2 Fish data. Append new phases.
    internal enum FishingPhase { Staffing, Outbound, Fishing, Returning, Delivery, ReturnCarrier, Blocked, Hauling, ReturnPending }

    internal sealed class FishingSite
    {
        internal int X, Y, Direction, BerthX, BerthY;
        // The native worker carrier occupies 3x3 land tiles. The logical wharf
        // continues from its sea-facing edge to a full clear-water berth.
        internal static bool TryFind(int x, int y, Func<int,int,bool> land, Func<int,int,bool> sea, out FishingSite site)
            => TryFind(x,y,land,sea,land,out site);
        internal static bool TryFind(int x, int y, Func<int,int,bool> land, Func<int,int,bool> sea,
            Func<int,int,bool> accessibleFromKeep, out FishingSite site)
        {
            site = null;
            for (int j=0;j<3;j++) for(int i=0;i<3;i++) if(!land(x+i,y+j)) return false;
            for(int d=0;d<4;d++)
            {
                if(TryFacing(x,y,d,land,sea,accessibleFromKeep,out site))return true;
            }
            return false;
        }
        internal static bool TryFindFacing(int x,int y,int direction,Func<int,int,bool> land,Func<int,int,bool> sea,out FishingSite site)
            => TryFindFacing(x,y,direction,land,sea,land,out site);
        internal static bool TryFindFacing(int x,int y,int direction,Func<int,int,bool> land,Func<int,int,bool> sea,
            Func<int,int,bool> accessibleFromKeep,out FishingSite site)
        {
            site=null;
            if(direction<0 || direction>3)return false;
            for(int j=0;j<3;j++)for(int i=0;i<3;i++)if(!land(x+i,y+j))return false;
            return TryFacing(x,y,direction,land,sea,accessibleFromKeep,out site);
        }
        // A player points at the shoreline or shallow water, while the native
        // Hunter carrier must be anchored on land. Resolve the closest usable
        // shoreline site rather than treating the water click as a land corner.
        internal static bool TryFindNear(int cursorX,int cursorY,Func<int,int,bool> land,Func<int,int,bool> sea,out FishingSite site)
            => TryFindNear(cursorX,cursorY,land,sea,land,out site);
        internal static bool TryFindNear(int cursorX,int cursorY,Func<int,int,bool> land,Func<int,int,bool> sea,
            Func<int,int,bool> accessibleFromKeep,out FishingSite site)
        {
            site=null;
            bool onSea=sea(cursorX,cursorY);
            if(!onSea && !land(cursorX,cursorY))return false;
            int best=int.MaxValue;
            int[] dx={0,1,0,-1},dy={-1,0,1,0};
            for(int y=cursorY-5;y<=cursorY+3;y++)for(int x=cursorX-5;x<=cursorX+3;x++)
            {
                bool footprint=true;
                for(int j=0;j<3 && footprint;j++)for(int i=0;i<3;i++)if(!land(x+i,y+j)){footprint=false;break;}
                if(!footprint)continue;
                for(int d=0;d<4;d++)
                {
                    int distanceToSea=d==2?3:2; // south-facing Hunter needs a land tile for its native entrance
                    int edgeX=x+1+dx[d]*distanceToSea,edgeY=y+1+dy[d]*distanceToSea;
                    int along=(cursorX-edgeX)*dx[d]+(cursorY-edgeY)*dy[d];
                    if(onSea && along<0)continue;
                    int distance=Math.Abs(cursorX-edgeX)+Math.Abs(cursorY-edgeY);
                    if(distance>4 || distance>=best)continue;
                    if(!TryFacing(x,y,d,land,sea,accessibleFromKeep,out FishingSite candidate))continue;
                    site=candidate;best=distance;
                }
            }
            return site!=null;
        }
        private static bool TryFacing(int x,int y,int d,Func<int,int,bool> land,Func<int,int,bool> sea,
            Func<int,int,bool> accessibleFromKeep,out FishingSite site)
        {
            site=null;
            int[] dx={0,1,0,-1},dy={-1,0,1,0};
            // The native, unrotated Hunter entrance is south of its 3x3
            // footprint (x+1,y+3). A south-facing berth therefore needs one
            // land tile between the carrier and water; otherwise workers see
            // "no access to keep" despite a clear offshore berth.
            if(!land(x+1,y+3))return false;
            int distanceToSea=d==2?3:2;
            int edgeX=x+1+dx[d]*distanceToSea,edgeY=y+1+dy[d]*distanceToSea;
            if(!sea(edgeX,edgeY) || !land(x+1-dx[d]*2,y+1-dy[d]*2))return false;
            // Follow open water a little farther offshore when the coast is
            // uneven. Never shrink the 69-cell vessel clearance footprint.
            for(int extra=0;extra<=5;extra++)
            {
                int distance=ShipFootprint.Radius+extra;
                int bx=edgeX+dx[d]*distance,by=edgeY+dy[d]*distance;
                bool channel=true;
                for(int step=1;step<distance;step++)if(!sea(edgeX+dx[d]*step,edgeY+dy[d]*step)){channel=false;break;}
                if(!channel)break;
                if(!ShipFootprint.Fits(bx,by,sea))continue;
                // Native macro-path queries can be costly during mouse preview;
                // invoke them only after the complete land/sea geometry passes.
                if(!accessibleFromKeep(x+1,y+3))return false;
                site=new FishingSite {X=x,Y=y,Direction=d,BerthX=bx,BerthY=by};return true;
            }
            return false;
        }
    }

    internal sealed class FishingDock
    {
        internal int Global, Owner, Boat, Cargo, Granary, TargetX, TargetY, Remaining;
        internal int CastsPlanned, CastsCompleted, CastsTotal;
        internal FishingSite Site;
        internal FishingPhase Phase;
        internal uint RandomState;
        internal int Trips, Delivered;
        internal readonly List<int> Crew = new List<int>();
        internal readonly HashSet<int> Aboard = new HashSet<int>();
        internal int Next(int bound)
        {
            if(bound<=0) throw new ArgumentOutOfRangeException(nameof(bound));
            uint x=RandomState==0 ? 0x9E3779B9u : RandomState;
            x^=x<<13;x^=x>>17;x^=x<<5;RandomState=x;
            return (int)(x%(uint)bound);
        }
        internal void PlanVoyage()
        {
            // Two or three stops per voyage, while the total catch stays at
            // the existing twelve Fish. A saved RNG makes the choice stable.
            CastsPlanned=2+Next(2);CastsCompleted=0;Cargo=Remaining=0;
        }
        internal int CastTicks(int voyageTicks)
        {
            int perStop=Math.Max(2,(voyageTicks+Math.Max(1,CastsPlanned)-1)/Math.Max(1,CastsPlanned));
            return Math.Max(1,perStop*2/3);
        }
        internal int HaulTicks(int voyageTicks)
        {
            int perStop=Math.Max(2,(voyageTicks+Math.Max(1,CastsPlanned)-1)/Math.Max(1,CastsPlanned));
            return perStop-CastTicks(voyageTicks);
        }
        internal void FinishHaul(int voyageCatch)
        {
            if(CastsPlanned<1 || CastsCompleted>=CastsPlanned || voyageCatch<0)
                throw new InvalidOperationException("Invalid Fish haul state");
            int share=voyageCatch/CastsPlanned+(CastsCompleted<voyageCatch%CastsPlanned?1:0);
            Cargo=checked(Cargo+share);CastsCompleted++;CastsTotal=checked(CastsTotal+1);
        }
    }

    internal sealed class FishingStore
    {
        internal readonly struct GranarySpace
        {
            internal readonly int Global, Owner, Capacity;
            internal GranarySpace(int global,int owner,int capacity){Global=global;Owner=owner;Capacity=capacity;}
        }
        internal readonly List<FishingDock> Docks = new List<FishingDock>();
        // Distinct Fish stock by stable GRANARY identity, never native meat.
        internal readonly Dictionary<int,int> Fish = new Dictionary<int,int>();
        // Owner 0 means stock read from a pre-v2 save; the first live-world
        // reconciliation adopts the actual granary owner before it can be used.
        internal readonly Dictionary<int,int> FishOwner = new Dictionary<int,int>();
        internal int StockFor(int granary,int owner) => owner>=1 && owner<=8 &&
            FishOwner.TryGetValue(granary,out int savedOwner) && (savedOwner==0 || savedOwner==owner) &&
            Fish.TryGetValue(granary,out int amount) ? amount : 0;
        internal int Total(int owner)
        {
            if(owner<1 || owner>8)return 0;
            int total=0;
            foreach(var row in Fish)
                if(FishOwner.TryGetValue(row.Key,out int savedOwner) && savedOwner==owner)
                    total=checked(total+row.Value);
            return total;
        }
        internal int Deposit(int granary, int owner, int cargo, int freeCapacity)
        {
            if(granary<=0 || owner<1 || owner>8 || cargo<0 || freeCapacity<0) throw new ArgumentOutOfRangeException();
            if(FishOwner.TryGetValue(granary,out int previousOwner) && previousOwner!=0 && previousOwner!=owner)
                throw new InvalidOperationException("Fish granary ownership changed before reconciliation");
            int amount=Math.Min(cargo,freeCapacity);
            if(amount==0)return 0;
            Fish.TryGetValue(granary,out int stock); Fish[granary]=checked(stock+amount);
            FishOwner[granary]=owner;return amount;
        }
        // Virtual Fish never receives a native goods ID. Plan the whole lot
        // against live, owner-verified Granaries before changing stock or gold.
        internal bool Trade(int owner,bool buy,int quantity,int price,ref int gold,IList<GranarySpace> granaries,out string message)
        {
            message="";
            if(owner<1 || owner>8 || quantity<1 || quantity>100 || price<1 || price>10000 || gold<0)
            {message="Invalid Fish trade.";return false;}
            long value=(long)quantity*price;
            if(buy && gold<value){message="Not enough gold.";return false;}
            if(!buy && gold+value>int.MaxValue){message="Gold limit reached.";return false;}
            var plan=new List<KeyValuePair<int,int>>();var seen=new HashSet<int>();
            int remaining=quantity;
            foreach(var g in granaries)
            {
                if(g.Global<=0 || g.Owner!=owner || g.Capacity<0 || !seen.Add(g.Global) ||
                   FishOwner.TryGetValue(g.Global,out int stockOwner) && stockOwner!=0 && stockOwner!=owner)continue;
                int stock=StockFor(g.Global,owner);
                int available=buy?Math.Max(0,g.Capacity-stock):stock;
                int take=Math.Min(remaining,available);
                if(take>0){plan.Add(new KeyValuePair<int,int>(g.Global,take));remaining-=take;}
                if(remaining==0)break;
            }
            if(remaining!=0){message=buy?"Not enough Granary space.":"Not enough Fish.";return false;}
            foreach(var part in plan)
            {
                int next=StockFor(part.Key,owner)+(buy?part.Value:-part.Value);
                if(next==0){Fish.Remove(part.Key);FishOwner.Remove(part.Key);}
                else{Fish[part.Key]=next;FishOwner[part.Key]=owner;}
            }
            gold=(int)(buy?gold-value:gold+value);
            message=(buy?"Bought ":"Sold ")+quantity+" Fish.";
            return true;
        }
        // Called only against the fully loaded native world. A deleted or
        // captured granary must never pass its Fish to a new owner or save.
        internal void Reconcile(Func<int,int> liveOwner)
        {
            var observed=new Dictionary<int,int>();
            foreach(int global in Fish.Keys)observed.Add(global,liveOwner(global));
            foreach(var row in observed)
            {
                int global=row.Key,owner=row.Value;
                if(owner<1 || owner>8 || FishOwner.TryGetValue(global,out int previous) && previous!=0 && previous!=owner)
                {Fish.Remove(global);FishOwner.Remove(global);continue;}
                FishOwner[global]=owner;
            }
        }
        internal byte[] Save()
        {
            using(var m=new MemoryStream()) using(var w=new BinaryWriter(m))
            {
                w.Write(0x46495348);w.Write(3);w.Write(Docks.Count);
                foreach(var d in Docks)
                {
                    foreach(int v in new[]{d.Global,d.Owner,d.Boat,d.Cargo,d.Granary,d.TargetX,d.TargetY,d.Remaining,(int)d.Phase,d.Trips,d.Delivered,
                        d.Site.X,d.Site.Y,d.Site.Direction,d.Site.BerthX,d.Site.BerthY}) w.Write(v);
                    w.Write(d.RandomState);
                    w.Write(d.CastsPlanned);w.Write(d.CastsCompleted);w.Write(d.CastsTotal);
                    w.Write(d.Crew.Count);
                    foreach(int g in d.Crew){w.Write(g);w.Write(d.Aboard.Contains(g));}
                }
                w.Write(Fish.Count);foreach(var f in Fish){w.Write(f.Key);w.Write(f.Value);w.Write(FishOwner.TryGetValue(f.Key,out int owner)?owner:0);}return m.ToArray();
            }
        }
        internal void Load(byte[] bytes)
        {
            var loaded=new FishingStore();var identities=new HashSet<int>();var crew=new HashSet<int>();
            using(var m=new MemoryStream(bytes,false)) using(var r=new BinaryReader(m))
            {
                if(r.ReadInt32()!=0x46495348) throw new InvalidDataException("Unknown Fish data");
                int version=r.ReadInt32();if(version!=1 && version!=2 && version!=3)throw new InvalidDataException("Unknown Fish version");
                int count=Count(r,256);
                for(int i=0;i<count;i++)
                {
                    var d=new FishingDock {Global=r.ReadInt32(),Owner=r.ReadInt32(),Boat=r.ReadInt32(),Cargo=r.ReadInt32(),Granary=r.ReadInt32(),
                        TargetX=r.ReadInt32(),TargetY=r.ReadInt32(),Remaining=r.ReadInt32(),Phase=(FishingPhase)r.ReadInt32(),Trips=r.ReadInt32(),Delivered=r.ReadInt32(),
                        Site=new FishingSite {X=r.ReadInt32(),Y=r.ReadInt32(),Direction=r.ReadInt32(),BerthX=r.ReadInt32(),BerthY=r.ReadInt32()},RandomState=r.ReadUInt32()};
                    if(version==3)
                    {
                        d.CastsPlanned=r.ReadInt32();d.CastsCompleted=r.ReadInt32();d.CastsTotal=r.ReadInt32();
                    }
                    else
                    {
                        // Old voyages had exactly one timer and one twelve-Fish
                        // catch. Preserve their remaining phase/yield on load.
                        d.CastsPlanned=d.Phase==FishingPhase.Staffing || d.Phase==FishingPhase.Blocked?0:1;
                        d.CastsCompleted=d.Phase==FishingPhase.Returning || d.Phase==FishingPhase.Delivery ||
                            d.Phase==FishingPhase.ReturnCarrier?1:0;
                        d.CastsTotal=d.Trips+d.CastsCompleted;
                    }
                    if(d.Global<=0 || !identities.Add(d.Global) || d.Owner<1 || d.Owner>8 || d.Cargo<0 || d.Cargo>12 || d.Remaining<0 || d.Remaining>100000 ||
                        d.CastsPlanned<0 || d.CastsPlanned>3 || d.CastsCompleted<0 || d.CastsCompleted>d.CastsPlanned || d.CastsTotal<0 ||
                        !Enum.IsDefined(typeof(FishingPhase),d.Phase) || d.Site.Direction<0 || d.Site.Direction>3) throw new InvalidDataException("Invalid fishing dock");
                    if((d.Phase==FishingPhase.Outbound || d.Phase==FishingPhase.Fishing || d.Phase==FishingPhase.Hauling) &&
                        (d.CastsPlanned==0 || d.CastsCompleted==d.CastsPlanned))
                        throw new InvalidDataException("Active fishing stop has no remaining cast");
                    int n=Count(r,5);
                    for(int j=0;j<n;j++){int g=r.ReadInt32();bool aboard=r.ReadBoolean();if(g<=0 || !crew.Add(g)) throw new InvalidDataException("Duplicate/invalid crew");d.Crew.Add(g);if(aboard)d.Aboard.Add(g);}
                    loaded.Docks.Add(d);
                }
                count=Count(r,2000);
                for(int i=0;i<count;i++)
                {
                    int g=r.ReadInt32(),stock=r.ReadInt32(),owner=version>=2?r.ReadInt32():0;
                    if(g<=0 || stock<0 || stock>100000 || owner<0 || owner>8 || loaded.Fish.ContainsKey(g))throw new InvalidDataException("Invalid Fish stock");
                    loaded.Fish.Add(g,stock);loaded.FishOwner.Add(g,owner);
                }
                if(m.Position!=m.Length)throw new InvalidDataException("Trailing Fish data");
            }
            Docks.Clear();Docks.AddRange(loaded.Docks);Fish.Clear();FishOwner.Clear();
            foreach(var f in loaded.Fish){Fish.Add(f.Key,f.Value);FishOwner.Add(f.Key,loaded.FishOwner[f.Key]);}
        }
        private static int Count(BinaryReader r,int max){int n=r.ReadInt32();if(n<0||n>max)throw new InvalidDataException("Invalid count");return n;}
    }
}
