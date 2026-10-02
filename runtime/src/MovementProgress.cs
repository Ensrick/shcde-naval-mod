namespace ByzantineNaval
{
    // A path-state flag does not mean a ship is advancing. Track fine position as well as
    // tile and cursor, so a slow interpolation is not mistaken for a blocked ship.
    internal sealed class MovementProgress
    {
        private bool initialized;
        private int tileX, tileY, worldX, worldY, index, substep, lastProgressTick;

        internal bool Observe(int tick, int x, int y, int wx, int wy, int cursor, int step)
        {
            if (!initialized || tick < lastProgressTick || x != tileX || y != tileY ||
                wx != worldX || wy != worldY || cursor != index || step != substep)
            {
                initialized = true;
                tileX = x; tileY = y; worldX = wx; worldY = wy; index = cursor; substep = step;
                lastProgressTick = tick;
            }
            return (long)tick - lastProgressTick >= 512;
        }
    }
}
