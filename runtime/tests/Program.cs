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
        FishingTests.Run(Check);
        ShipyardTests.Run(Check);
        ShipyardModelTests.Run(Check);
        ShipSpawnOwnerTests.Run(Check);
        ShipRegistryTests.Run(Check);
        ShipArrowGuardTests.Run(Check);
        PclBrokerRouteTests.Run(Check);
        HeadlessObserverBindingTests.Run(Check);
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
        // A clearance failure after expansion starts must propagate unchanged and
        // leave the shared production search buffers usable by the next order.
        Map.Reset(8,8,TilePropertyFlag.Sea);
        var clearanceFailure = new InvalidOperationException("injected sea-path clearance failure");
        Exception observedFailure = null;
        int clearanceCalls = 0;
        try
        {
            WaterMap.TryFindPath(0,0,7,7,60000,out _,out _, (x,y) =>
            {
                if (++clearanceCalls == 3) throw clearanceFailure;
                return true;
            });
        }
        catch (Exception error) { observedFailure = error; }
        Check(ReferenceEquals(observedFailure,clearanceFailure), "clearance failure identity changed or was swallowed");
        Check(Path(0,0,7,7,out route), "exceptional search polluted next search");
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
        TestHulls();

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
    static void TestHulls()
    {
        Check(ShipFootprint.Cells.Length == 69, "unexpected round footprint size");
        var mask = new HashSet<(int,int)>(ShipFootprint.Cells);
        foreach (var c in ShipFootprint.Cells)
            Check(mask.Contains((-c.x,c.y)) && mask.Contains((c.y,c.x)), "footprint changes under reflection/rotation");
        Check(!mask.Contains((4,4)) && mask.Contains((4,0)), "footprint should trim square corners");
        Check(WaterMap.Key(-1,0) != WaterMap.Key(-1,1), "negative coordinate hash aliases");
        Map.Reset(60,60,TilePropertyFlag.Sea);
        var blocked = new HashSet<long>();
        var free = new ShipClearance(blocked);
        Check(free.Fits(4,4) && !free.Fits(3,4), "full hull must respect map boundary");
        ShipFootprint.Add(blocked,30,30);
        free = new ShipClearance(blocked);
        Check(!free.Fits(38,30) && free.Fits(39,30), "adjacent hulls overlap or leave unintended extra tile gap");
        Check(WaterMap.TryFindPath(10,30,50,30,60000,out var route,out _,free.Fits), "no detour around anchored ship");
        ValidateHullRoute(route,10,30,50,30,blocked);
        for(int y=0;y<60;y++) if(y<26 || y>32) Set(30,y,TilePropertyFlag.IsLand);
        Check(Path(10,29,50,29,out _), "point control should fit seven-tile channel");
        free = new ShipClearance(new HashSet<long>());
        Check(!WaterMap.TryFindPath(10,29,50,29,60000,out _,out _,free.Fits), "large hull squeezed through seven-tile channel");
        Set(30,25,TilePropertyFlag.Sea); Set(30,33,TilePropertyFlag.Sea);
        free = new ShipClearance(new HashSet<long>());
        Check(WaterMap.TryFindPath(10,29,50,29,60000,out route,out _,free.Fits), "nine-tile channel should admit round hull");
        ValidateHullRoute(route,10,29,50,29,new HashSet<long>());
        Map.Structures[Map.GetTileId(30,25)]=42;
        free = new ShipClearance(new HashSet<long>());
        Check(!WaterMap.TryFindPath(10,29,50,29,60000,out _,out _,free.Fits), "hull edge passed through structure");
        // Independent continuous disk/cell-intersection check at fractional positions.
        for(int d=0;d<8;d++)
        {
            var swept = new HashSet<long>();
            ShipFootprint.AddSweep(swept,20,20,20+WaterMap.Dx[d],20+WaterMap.Dy[d]);
            for(int f=0;f<=32;f++) for(int y=14;y<=26;y++) for(int x=14;x<=26;x++)
            {
                double cx=20+WaterMap.Dx[d]*f/32.0,cy=20+WaterMap.Dy[d]*f/32.0;
                double dx=Math.Max(0,Math.Abs(x-cx)-0.5),dy=Math.Max(0,Math.Abs(y-cy)-0.5);
                if(dx*dx+dy*dy<16) Check(swept.Contains(WaterMap.Key(x,y)), "sweep missed fractional hull area");
            }
        }
        Console.WriteLine("PASS: 69-cell round hull, all facings, occupied berths, ship detour, narrow channel, map/structure clearance, fractional swept coverage");
    }
    static void ValidateHullRoute(List<PackedPathDirection> route,int x,int y,int gx,int gy,HashSet<long> blocked)
    {
        foreach(var direction in route)
        {
            int d=(int)direction,nx=x+WaterMap.Dx[d],ny=y+WaterMap.Dy[d];
            var sweep=new HashSet<long>(); ShipFootprint.AddSweep(sweep,x,y,nx,ny);
            foreach(long key in sweep)
                Check(WaterMap.IsWater(unchecked((int)key),(int)(key>>32)) && !blocked.Contains(key), "planned swept hull hits obstacle");
            x=nx;y=ny;
        }
        Check(x==gx&&y==gy,"wrong hull destination");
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
