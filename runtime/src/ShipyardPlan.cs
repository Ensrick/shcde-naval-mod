using System;

namespace ByzantineNaval
{
    /// <summary>
    /// Recruitment policy for a one-slot shipyard. The separate Byzantine
    /// identity must come from the exact Lord-appearance owner; native type 0
    /// alone means Crusader as well as Byzantine.
    /// </summary>
    internal static class ShipyardPlan
    {
        internal const int Scale = 7;
        internal const int PierDepth = 3;
        // From the outermost water row of the building. This leaves one free
        // sea row before the near edge of the 69-cell hull.
        internal const int OffshoreDistance = ShipFootprint.Radius + 1;

        internal static string ShipKeyForLord(int nativeLordType, bool exactByzantineLord)
        {
            if (nativeLordType < 0 || nativeLordType > 7) return null;
            if (nativeLordType == 1 || nativeLordType == 2 ||
                nativeLordType == 6 || nativeLordType == 7) return "dhow";
            return exactByzantineLord ? "dromon" : "cog";
        }

        /// <summary>
        /// Site geometry for a 7x7 coastal building: four rows of land and
        /// three rows of water, rotated toward the sea. Native placement still
        /// owns its full verdict; this only adds the mixed-domain contract,
        /// a reachable land entrance and a 69-cell sea berth. Coordinates are
        /// top-left.
        /// Directions: 0 north, 1 east, 2 south, 3 west.
        /// </summary>
        internal static bool TrySite(int x, int y, int direction,
            Func<int, int, bool> buildableLand, Func<int, int, bool> clearSea,
            Func<int, int, bool> accessibleEntrance, out int berthX, out int berthY)
        {
            berthX = berthY = 0;
            if (direction < 0 || direction > 3) return false;
            int dx = direction == 1 ? 1 : direction == 3 ? -1 : 0;
            int dy = direction == 2 ? 1 : direction == 0 ? -1 : 0;
            int middle = Scale / 2;
            for (int row = 0; row < Scale; row++)
                for (int col = 0; col < Scale; col++)
                {
                    // Signed distance of this cell toward the seaward edge.
                    int seaward = dx * (col - middle) + dy * (row - middle);
                    bool waterHalf = seaward >= middle - PierDepth + 1;
                    if (waterHalf ? !clearSea(x + col, y + row)
                                  : !buildableLand(x + col, y + row)) return false;
                }
            int cx = x + middle, cy = y + middle;
            int seaX = cx + dx * (middle + 1), seaY = cy + dy * (middle + 1);
            int doorX = cx - dx * (middle + 1), doorY = cy - dy * (middle + 1);
            if (!accessibleEntrance(doorX, doorY)) return false;
            // A three-cell-wide mouth stays open all the way from the water
            // edge to the berth. The full hull check handles the wider berth.
            for (int along = 0; along <= OffshoreDistance; along++)
                for (int across = -1; across <= 1; across++)
                {
                    int wx = seaX + dx * along + (dy != 0 ? across : 0);
                    int wy = seaY + dy * along + (dx != 0 ? across : 0);
                    if (!clearSea(wx, wy)) return false;
                }
            int bx = seaX + dx * OffshoreDistance;
            int by = seaY + dy * OffshoreDistance;
            if (!ShipFootprint.Fits(bx, by, clearSea)) return false;
            // A launch is useless if the first full-hull sea step is blocked.
            if (!ShipFootprint.Fits(bx + dx, by + dy, clearSea)) return false;
            berthX = bx; berthY = by;
            return true;
        }
    }
}
