using System;
using ByzantineNaval;

// N-15: an ordinary arrow (SE ProjectileType.ArcherArrow = 1) deals no damage to a registered ship;
// every other projectile and every non-ship keeps its native damage.
internal static class ShipArrowGuardTests
{
    internal static void Run(Action<bool,string> check)
    {
        check(ShipArrowGuard.ArcherArrow == 1, "ArcherArrow is not SE ProjectileType 0x1");
        foreach (int damage in new[] { 1, 50, 1000, 30000, int.MaxValue })
        {
            check(ShipArrowGuard.Blocks(true, 1, damage), "arrow damage " + damage + " reached a ship");
            check(!ShipArrowGuard.Blocks(false, 1, damage), "arrow damage " + damage + " blocked on a non-ship");
        }
        // Crossbow bolt 7, ballista bolt 0x14, catapult/trebuchet/mangonel rocks 2..4, engineer lava 8,
        // static fire 9, cow 0x17, disease 0x16, none 0: native damage on ships too.
        foreach (int type in new[] { 0, 2, 3, 4, 5, 7, 8, 9, 0x14, 0x16, 0x17, 0x1A, -1, 65535 })
            check(!ShipArrowGuard.Blocks(true, type, 500), "projectile type " + type + " blocked on a ship");
        foreach (int damage in new[] { 0, -1, int.MinValue })
            check(!ShipArrowGuard.Blocks(true, 1, damage), "non-positive damage " + damage + " treated as a hit");
    }
}
