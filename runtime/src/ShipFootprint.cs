using System;
using System.Collections.Generic;

namespace ByzantineNaval
{
    // A disk of radius four tiles rasterized conservatively: include every tile whose
    // interior intersects the disk. 69 cells in a 9x9 box, independent of heading.
    // Covers the current 3x6 art envelope even during a turn (half diagonal < 4).
    internal static class ShipFootprint
    {
        internal const int Radius = 4;
        internal static readonly (int x, int y)[] Cells = MakeCells();

        private static (int x, int y)[] MakeCells()
        {
            var cells = new List<(int, int)>();
            for (int y = -Radius; y <= Radius; y++)
                for (int x = -Radius; x <= Radius; x++)
                {
                    double dx = Math.Max(0, Math.Abs(x) - 0.5), dy = Math.Max(0, Math.Abs(y) - 0.5);
                    if (dx * dx + dy * dy < Radius * Radius) cells.Add((x, y));
                }
            return cells.ToArray();
        }

        internal static bool Fits(int x, int y, Func<int, int, bool> free)
        {
            foreach (var c in Cells) if (!free(x + c.x, y + c.y)) return false;
            return true;
        }

        internal static void Add(HashSet<long> occupied, int x, int y)
        {
            foreach (var c in Cells) occupied.Add(WaterMap.Key(x + c.x, y + c.y));
        }

        // Include both orthogonal anchors for a diagonal. Their union conservatively
        // covers every fractional position during native interpolation, not just endpoints.
        internal static void AddSweep(HashSet<long> occupied, int x, int y, int nx, int ny)
        {
            Add(occupied, x, y); Add(occupied, nx, ny);
            if (x != nx && y != ny) { Add(occupied, nx, y); Add(occupied, x, ny); }
        }
    }

    // One snapshot per order/check; never cache terrain across ticks or map loads.
    internal sealed class ShipClearance
    {
        private readonly HashSet<long> occupied;
        private readonly Dictionary<long, bool> terrain = new Dictionary<long, bool>();
        private readonly Dictionary<long, bool> centres = new Dictionary<long, bool>();
        internal ShipClearance(HashSet<long> blocked) { occupied = blocked; }
        internal bool Cell(int x, int y)
        {
            long key = WaterMap.Key(x, y);
            if (occupied.Contains(key)) return false;
            if (!terrain.TryGetValue(key, out bool free)) terrain[key] = free = WaterMap.IsWater(x, y);
            return free;
        }
        internal bool Fits(int x, int y)
        {
            long key = WaterMap.Key(x, y);
            if (!centres.TryGetValue(key, out bool free)) centres[key] = free = ShipFootprint.Fits(x, y, Cell);
            return free;
        }
    }
}
