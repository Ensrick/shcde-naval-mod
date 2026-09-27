using SHCDESE.API;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;
using System;
using System.Collections.Generic;

namespace ByzantineNaval
{
    /// <summary>
    /// Water tiles and the ship path planner. The game keeps sea tiles out of its shared edge grid
    /// (docs/NAVAL_FEASIBILITY.md 1.2), so ships get their own A* over the tile flags. Coordinates
    /// are the game's tile X/Y (the same grid the step executor moves on: direction d moves by
    /// Dx[d], Dy[d], the table at RVA 0x2D2E50). Simulation thread; every span is fetched per call
    /// and never retained across a map.
    /// </summary>
    internal static class WaterMap
    {
        // PackedPathDirection order: N, NE, E, SE, S, SW, W, NW.
        internal static readonly int[] Dx = { 0, 1, 1, 1, 0, -1, -1, -1 };
        internal static readonly int[] Dy = { -1, -1, 0, 1, 1, 1, 0, -1 };

        internal static bool UseRivers = true;

        private const int Capacity = 320800; // GameTileManagerView.NativePackedTileCapacity
        private static int[] gScore, cameFrom;
        private static byte[] cameDir, closed;
        private static int[] heap;
        private static int[] heapPos;

        internal static bool IsWaterFlags(TilePropertyFlag flags)
        {
            if ((flags & TilePropertyFlag.Sea) != 0) return true;
            if (!UseRivers) return false;
            return (flags & TilePropertyFlag.River) != 0 && (flags & TilePropertyFlag.Ford) == 0;
        }

        internal static bool InBounds(int x, int y) => GameTileManagerAPI.Instance.IsTileInsideMapBounds(x, y);

        internal static bool TryTileId(int x, int y, out int tileId)
        {
            tileId = -1;
            GameTileManagerAPI tiles = GameTileManagerAPI.Instance;
            if (!tiles.IsTileInsideMapBounds(x, y)) return false;
            int id = tiles.GetTileId(x, y);
            if (!tiles.IsValidTileId(id)) return false;
            tileId = id;
            return true;
        }

        internal static bool IsWater(int x, int y)
        {
            if (!TryTileId(x, y, out int tileId)) return false;
            return IsWaterFlags(GameTileManagerAPI.Instance.GetTilePropertyFlag(tileId));
        }

        /// <summary>Land a troop can stand on: walkable, no building, no unit registered on the tile.</summary>
        internal static bool IsFreeLand(int x, int y)
        {
            if (!TryTileId(x, y, out int tileId)) return false;
            GameTileManagerAPI tiles = GameTileManagerAPI.Instance;
            return tiles.IsTileWalkableAndUnoccupied(tileId) && tiles.GetTileUnitId(tileId) == 0;
        }

        internal static bool IsWalkableLand(int x, int y)
        {
            return TryTileId(x, y, out int tileId) && GameTileManagerAPI.Instance.IsTileWalkableAndUnoccupied(tileId);
        }

        internal static bool TouchesWater(int x, int y)
        {
            for (int d = 0; d < 8; d++) if (IsWater(x + Dx[d], y + Dy[d])) return true;
            return false;
        }

        internal static bool TouchesLand(int x, int y)
        {
            for (int d = 0; d < 8; d++) if (IsWalkableLand(x + Dx[d], y + Dy[d])) return true;
            return false;
        }

        /// <summary>The nearest tile within radius that satisfies the predicate, scanning rings outward.</summary>
        internal static bool Nearest(int x, int y, int radius, Func<int, int, bool> accept, out int outX, out int outY)
        {
            outX = x; outY = y;
            if (accept(x, y)) return true;
            for (int r = 1; r <= radius; r++)
            {
                for (int i = -r; i <= r; i++)
                {
                    if (accept(x + i, y - r)) { outX = x + i; outY = y - r; return true; }
                    if (accept(x + i, y + r)) { outX = x + i; outY = y + r; return true; }
                }
                for (int i = -r + 1; i < r; i++)
                {
                    if (accept(x - r, y + i)) { outX = x - r; outY = y + i; return true; }
                    if (accept(x + r, y + i)) { outX = x + r; outY = y + i; return true; }
                }
            }
            return false;
        }

        internal static bool NearestWater(int x, int y, int radius, out int outX, out int outY) =>
            Nearest(x, y, radius, IsWater, out outX, out outY);

        /// <summary>The nearest free land tile that is not in the exclusion set (tiles already given out).</summary>
        internal static bool NearestFreeLand(int x, int y, int radius, HashSet<long> exclude, out int outX, out int outY) =>
            Nearest(x, y, radius, (tx, ty) => IsFreeLand(tx, ty) && (exclude == null || !exclude.Contains(Key(tx, ty))), out outX, out outY);

        internal static long Key(int x, int y) => ((long)y << 20) | (uint)x;

        /// <summary>
        /// A* over water tiles from (sx, sy) to (gx, gy) with 8-way moves; a diagonal step needs both
        /// orthogonal neighbours to be water so the ship never cuts a land corner. Deterministic:
        /// ties break on the lower tile ID. Returns the direction list the executor consumes.
        /// </summary>
        internal static bool TryFindPath(int sx, int sy, int gx, int gy, int maxNodes, out List<PackedPathDirection> path, out int expanded)
        {
            path = null;
            expanded = 0;
            if (!TryTileId(sx, sy, out int start) || !TryTileId(gx, gy, out int goal)) return false;
            if (!IsWater(gx, gy)) return false;
            if (start == goal) { path = new List<PackedPathDirection>(); return true; }
            EnsureBuffers();
            GameTileManagerAPI tiles = GameTileManagerAPI.Instance;
            Span<int> logic = tiles.GetLogicLayer();
            var touched = new List<int>(1024);
            int heapCount = 0;
            gScore[start] = 0; cameFrom[start] = -1; touched.Add(start);
            HeapPush(ref heapCount, start, Heuristic(sx, sy, gx, gy));
            int limit = Math.Max(1000, maxNodes);
            while (heapCount > 0)
            {
                int current = HeapPop(ref heapCount);
                if (closed[current] != 0) continue;
                closed[current] = 1;
                if (current == goal) break;
                if (++expanded > limit) break;
                UnmanagedVector2<ushort> pos = tiles.GetTileVectorFromId(current);
                int cx = pos.X, cy = pos.Y;
                int g = gScore[current];
                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + Dx[d], ny = cy + Dy[d];
                    if (!tiles.IsTileInsideMapBounds(nx, ny)) continue;
                    int n = tiles.GetTileId(nx, ny);
                    if (!tiles.IsValidTileId(n) || closed[n] != 0) continue;
                    if (!IsWaterFlags((TilePropertyFlag)logic[n])) continue;
                    if ((d & 1) != 0)
                    {
                        // Diagonal: both orthogonal neighbours must be water.
                        if (!WaterAt(tiles, logic, cx + Dx[d], cy) || !WaterAt(tiles, logic, cx, cy + Dy[d])) continue;
                    }
                    int tentative = g + ((d & 1) != 0 ? 14 : 10);
                    if (cameFrom[n] == 0 && gScore[n] == 0 && n != start) { touched.Add(n); gScore[n] = int.MaxValue; }
                    if (tentative >= gScore[n]) continue;
                    gScore[n] = tentative;
                    cameFrom[n] = current;
                    cameDir[n] = (byte)d;
                    HeapPush(ref heapCount, n, tentative + Heuristic(nx, ny, gx, gy));
                }
            }
            bool found = closed[goal] != 0;
            if (found)
            {
                var reversed = new List<PackedPathDirection>();
                int node = goal;
                while (node != start && node >= 0)
                {
                    reversed.Add((PackedPathDirection)cameDir[node]);
                    node = cameFrom[node];
                    if (reversed.Count > 2000) { found = false; break; }
                }
                if (found)
                {
                    reversed.Reverse();
                    path = reversed;
                }
            }
            // Reset only what was touched; the buffers are shared by every search.
            foreach (int t in touched) { gScore[t] = 0; cameFrom[t] = 0; cameDir[t] = 0; closed[t] = 0; heapPos[t] = 0; }
            for (int i = 0; i < heapCount; i++) heapPos[heap[i] & 0xFFFFF] = 0;
            return found;
        }

        private static bool WaterAt(GameTileManagerAPI tiles, Span<int> logic, int x, int y)
        {
            if (!tiles.IsTileInsideMapBounds(x, y)) return false;
            int id = tiles.GetTileId(x, y);
            return tiles.IsValidTileId(id) && IsWaterFlags((TilePropertyFlag)logic[id]);
        }

        private static int Heuristic(int x, int y, int gx, int gy)
        {
            int dx = Math.Abs(x - gx), dy = Math.Abs(y - gy);
            return 10 * Math.Max(dx, dy) + 4 * Math.Min(dx, dy);
        }

        private static void EnsureBuffers()
        {
            if (gScore != null) return;
            gScore = new int[Capacity];
            cameFrom = new int[Capacity];
            cameDir = new byte[Capacity];
            closed = new byte[Capacity];
            heap = new int[Capacity];
            heapPos = new int[Capacity];
        }

        // Binary min-heap of (f, tileId) packed as long-ish pairs kept in two parallel arrays via
        // encoding: heap[i] = (f << 20) | tileId (tileId < 2^20 = 1,048,576 > 320,800; f < 2^11 bits
        // is not enough, so keep f separately).
        private static int[] heapF;

        private static void HeapPush(ref int count, int tileId, int f)
        {
            if (heapF == null) heapF = new int[Capacity];
            if (count >= Capacity) return;
            int i = count++;
            heap[i] = tileId;
            heapF[i] = f;
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (Less(i, parent)) { Swap(i, parent); i = parent; }
                else break;
            }
        }

        private static int HeapPop(ref int count)
        {
            int top = heap[0];
            count--;
            if (count > 0)
            {
                heap[0] = heap[count];
                heapF[0] = heapF[count];
                int i = 0;
                while (true)
                {
                    int left = 2 * i + 1, right = left + 1, smallest = i;
                    if (left < count && Less(left, smallest)) smallest = left;
                    if (right < count && Less(right, smallest)) smallest = right;
                    if (smallest == i) break;
                    Swap(i, smallest);
                    i = smallest;
                }
            }
            return top;
        }

        private static bool Less(int a, int b) => heapF[a] < heapF[b] || (heapF[a] == heapF[b] && heap[a] < heap[b]);

        private static void Swap(int a, int b)
        {
            int t = heap[a]; heap[a] = heap[b]; heap[b] = t;
            int f = heapF[a]; heapF[a] = heapF[b]; heapF[b] = f;
        }
    }
}
