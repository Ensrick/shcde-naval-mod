using System;
using System.Collections.Generic;
using ByzantineNaval;
using SHCDESE.API;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;

static unsafe class Program
{
    static int checks;
    static readonly GameTileManagerAPI Map = GameTileManagerAPI.Instance;
    static void Check(bool result, string message)
    {
        checks++;
        if (!result) throw new Exception(message);
    }
    static bool Path(int sx, int sy, int gx, int gy, out List<PackedPathDirection> path, int budget = 60000) =>
        WaterMap.TryFindPath(sx, sy, gx, gy, budget, out path, out _);
    static void Set(int x, int y, TilePropertyFlag flag) => Map.Logic[Map.GetTileId(x,y)] = (int)flag;
    static void Main()
    {
        Check(WaterMap.IsWaterFlags(TilePropertyFlag.Sea), "clear sea rejected");
        foreach (var bad in new[] { TilePropertyFlag.River, TilePropertyFlag.Ford, TilePropertyFlag.IsLand,
            TilePropertyFlag.IsMoat, TilePropertyFlag.IsSwamp, TilePropertyFlag.IsBuilding, TilePropertyFlag.IsWall,
            TilePropertyFlag.IsElevated, TilePropertyFlag.MapBorder, TilePropertyFlag.RealityEdge, TilePropertyFlag.ImpassableEdge })
        {
            Check(!WaterMap.IsWaterFlags(bad), "non-sea accepted: " + bad);
            Check(!WaterMap.IsWaterFlags(TilePropertyFlag.Sea | bad), "blocked sea accepted: " + bad);
        }
        Map.Reset(20,20,TilePropertyFlag.Sea);
        Check(Path(2,2,17,17,out var route), "open sea route missing");
        Check(Validate(route,2,2,17,17) == 15*14, "diagonal route not optimal");
        Check(Path(2,2,2,2,out route) && route.Count == 0, "zero-length route");
        Set(2,2,TilePropertyFlag.IsLand);
        Check(!Path(2,2,17,17,out _), "land start allowed");
        Check(!Path(2,2,2,2,out _), "same invalid start and goal allowed");
        Check(!Path(17,17,2,2,out _), "land destination allowed");
        Check(!Path(-1,2,17,17,out _), "out of bounds start allowed");
        Map.Reset(3,3,TilePropertyFlag.IsLand);
        Set(0,0,TilePropertyFlag.Sea); Set(1,1,TilePropertyFlag.Sea);
        Check(!Path(0,0,1,1,out _), "cut a diagonal land corner");
        Map.Reset(12,7,TilePropertyFlag.Sea);
        for(int y=0;y<7;y++) Set(5,y,TilePropertyFlag.River);
        Check(!Path(2,3,9,3,out _), "crossed a river bridge between sea regions");
        Set(5,5,TilePropertyFlag.Sea);
        Check(Path(2,3,9,3,out route), "headland detour missing after failed search");
        Validate(route,2,3,9,3);
        Map.Structures[Map.GetTileId(5,5)]=42;
        Check(!Path(2,3,9,3,out _), "sailed through structure whose sea flag remained set");
        Map.Reset(100,100,TilePropertyFlag.Sea);
        Check(!WaterMap.TryFindPath(0,0,99,99,10,out _,out int expanded) && expanded <= 10, "node budget exceeded");
        Check(Path(0,0,99,99,out route), "limited search polluted next search");
        Validate(route,0,0,99,99);
        Map.Reset(700,7,TilePropertyFlag.IsLand);
        for(int x=0;x<700;x++) foreach(int y in new[]{1,3,5}) Set(x,y,TilePropertyFlag.Sea);
        Set(699,2,TilePropertyFlag.Sea); Set(0,4,TilePropertyFlag.Sea);
        Check(!Path(0,1,699,5,out _), "over-2000 transition route accepted");
        Console.WriteLine("PASS: sea policy, bounds, corners, structures, detours, budgets, path-length limit");

        // Independently solve randomized maps with Dijkstra. A* must return a legal optimal path
        // or the same unreachable result, including consecutive searches sharing internal buffers.
        var random = new Random(12026);
        for(int trial=0;trial<150;trial++)
        {
            Map.Reset(24,24,TilePropertyFlag.Sea);
            for(int i=0;i<Map.Logic.Length;i++) if(random.NextDouble()<0.29) Map.Logic[i]=(int)TilePropertyFlag.IsLand;
            Set(0,0,TilePropertyFlag.Sea); Set(23,23,TilePropertyFlag.Sea);
            int expected = Dijkstra(0,0,23,23);
            bool found = Path(0,0,23,23,out route);
            Check(found == (expected>=0), "reachability disagreement on map " + trial);
            if(found)
            {
                Check(Validate(route,0,0,23,23)==expected, "suboptimal route on map " + trial);
                string first=string.Join(",",route);
                Check(Path(0,0,23,23,out route) && first==string.Join(",",route), "non-deterministic route");
            }
        }
        Console.WriteLine("PASS: 150 randomized maps against an independent Dijkstra solver; repeatability");

        GameUnit unit = new GameUnit { r_CurrentTilePositionX=20, r_CurrentTilePositionY=20,
            r_CurrentPositionTileId=420, r_NextTilePositionX2=500, r_NextTilePositionY2=500 };
        ShipMovementState.PlanningStart(&unit,out int px,out int py);
        Check(px==20 && py==20,"idle used stale next tile");
        ShipMovementState.BeginPlan(&unit,3);
        Check(unit.r_PathPlanStateBitFlags==2 && unit.r_MovementSubstep==8 && unit.r_NextPositionTileId2==420,"idle start did not prime direction read");
        unit.r_MovementSubstep=2; unit.r_NextTilePositionX2=21; unit.r_NextTilePositionY2=20;
        ShipMovementState.PlanningStart(&unit,out px,out py);
        Check(px==21 && py==20,"mid-step retarget started at wrong tile");
        ShipMovementState.BeginPlan(&unit,0);
        Check(unit.r_MovementSubstep==2 && unit.r_PathPlanStateBitFlags==2,"zero route interrupted in-flight interpolation");
        unit.r_CurrentPathPlanIndex=4; unit.r_PathPlanLength=20;
        ShipMovementState.TrimAfterCurrentTransition(&unit);
        Check(unit.r_PathPlanLength==4 && unit.r_MovementSubstep==2 && unit.r_PathPlanStateBitFlags==2,"stop broke interpolation");
        unit.r_MovementSubstep=8;
        ShipMovementState.TrimAfterCurrentTransition(&unit);
        Check(unit.r_PathPlanStateBitFlags==0,"stop on tile boundary retained movement");
        var progress = new MovementProgress();
        Check(!progress.Observe(100,1,1,8,8,0,8),"first observation stalled");
        Check(!progress.Observe(611,1,1,8,8,0,8),"stalled too early");
        Check(progress.Observe(612,1,1,8,8,0,8),"no stall detected");
        Check(!progress.Observe(613,1,1,9,8,0,1),"fine-position movement ignored");
        Check(!progress.Observe(10,1,1,9,8,0,1),"tick reset not handled");
        Console.WriteLine("PASS: idle start, mid-step retarget, stop, empty route, slow movement and stall detection");
        Console.WriteLine($"PASS: {checks} assertions. OFFLINE ONLY: native execution and UI remain unverified.");
    }
    static int Validate(List<PackedPathDirection> route,int x,int y,int gx,int gy)
    {
        int cost=0;
        foreach(var direction in route)
        {
            int d=(int)direction;
            Check(d>=0 && d<8,"invalid packed direction");
            int nx=x+WaterMap.Dx[d],ny=y+WaterMap.Dy[d];
            Check(WaterMap.IsWater(nx,ny),"path entered non-sea");
            if((d&1)!=0) Check(WaterMap.IsWater(nx,y)&&WaterMap.IsWater(x,ny),"path cut corner");
            cost+=(d&1)==0?10:14; x=nx; y=ny;
        }
        Check(x==gx && y==gy,"wrong destination");
        return cost;
    }
    static int Dijkstra(int sx,int sy,int gx,int gy)
    {
        var queue=new PriorityQueue<(int x,int y),int>();
        var distances=new Dictionary<(int,int),int>();
        distances[(sx,sy)]=0; queue.Enqueue((sx,sy),0);
        while(queue.TryDequeue(out var p,out int cost))
        {
            if(distances[p]!=cost) continue;
            if(p.x==gx && p.y==gy) return cost;
            for(int dx=-1;dx<=1;dx++) for(int dy=-1;dy<=1;dy++)
            {
                if(dx==0 && dy==0) continue;
                int x=p.x+dx,y=p.y+dy;
                bool Sea(int a,int b) => Map.IsTileInsideMapBounds(a,b) && Map.Logic[Map.GetTileId(a,b)]==(int)TilePropertyFlag.Sea;
                if(!Sea(x,y) || (dx!=0 && dy!=0 && (!Sea(x,p.y)||!Sea(p.x,y)))) continue;
                int next=cost+(dx!=0 && dy!=0?14:10);
                if(distances.TryGetValue((x,y),out int old) && old<=next) continue;
                distances[(x,y)]=next; queue.Enqueue((x,y),next);
            }
        }
        return -1;
    }
}
