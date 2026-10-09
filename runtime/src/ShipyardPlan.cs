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
        internal const int LandScale = 7;
        internal const int PierDepth = 3;
        internal const int OffshoreDistance = ShipFootprint.Radius + PierDepth + 1;

        internal static string ShipKeyForLord(int nativeLordType, bool exactByzantineLord)
        {
            if (nativeLordType < 0 || nativeLordType > 7) return null;
            if (nativeLordType == 1 || nativeLordType == 2 ||
                nativeLordType == 6 || nativeLordType == 7) return "dhow";
            return exactByzantineLord ? "dromon" : "cog";
        }

        /// <summary>
        /// Site geometry for a 7x7 all-land building. Native placement still
        /// owns its full verdict; this adds a reachable entrance, coast and a
        /// 69-cell berth beyond the visual slipway. Coordinates are top-left.
        /// Directions: 0 north, 1 east, 2 south, 3 west.
        /// </summary>
        internal static bool TrySite(int x, int y, int direction,
            Func<int, int, bool> buildableLand, Func<int, int, bool> clearSea,
            Func<int, int, bool> accessibleEntrance, out int berthX, out int berthY)
        {
            berthX = berthY = 0;
            if (direction < 0 || direction > 3) return false;
            for (int row = 0; row < LandScale; row++)
                for (int col = 0; col < LandScale; col++)
                    if (!buildableLand(x + col, y + row)) return false;
            int dx = direction == 1 ? 1 : direction == 3 ? -1 : 0;
            int dy = direction == 2 ? 1 : direction == 0 ? -1 : 0;
            int middle = LandScale / 2;
            int cx = x + middle, cy = y + middle;
            int seaX = cx + dx * (middle + 1), seaY = cy + dy * (middle + 1);
            int doorX = cx - dx * (middle + 1), doorY = cy - dy * (middle + 1);
            if (!accessibleEntrance(doorX, doorY)) return false;
            // The width of the sea mouth must admit the visual three-tile slip,
            // independently of the 69-cell berth farther offshore.
            for (int along = 0; along < PierDepth; along++)
                for (int across = -1; across <= 1; across++)
                {
                    int wx = seaX + dx * along + (dy != 0 ? across : 0);
                    int wy = seaY + dy * along + (dx != 0 ? across : 0);
                    if (!clearSea(wx, wy)) return false;
                }
            for (int along = PierDepth; along <= OffshoreDistance; along++)
                if (!clearSea(seaX + dx * along, seaY + dy * along)) return false;
            int bx = seaX + dx * OffshoreDistance;
            int by = seaY + dy * OffshoreDistance;
            if (!ShipFootprint.Fits(bx, by, clearSea)) return false;
            berthX = bx; berthY = by;
            return true;
        }
    }
}
