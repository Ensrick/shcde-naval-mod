using System;
using ByzantineNaval;

internal static class ShipyardTests
{
    internal static void Run(Action<bool, string> check)
    {
        foreach (int lordType in new[] { 1, 2, 6, 7 })
            check(ShipyardPlan.ShipKeyForLord(lordType, false) == "dhow",
                "Arabic/Bedouin Lord lost the Arabic warship: " + lordType);
        foreach (int lordType in new[] { 0, 3, 4, 5 })
            check(ShipyardPlan.ShipKeyForLord(lordType, false) == "cog",
                "Crusader Lord lost the European warship: " + lordType);
        check(ShipyardPlan.ShipKeyForLord(0, true) == "dromon",
            "Exact Byzantine Lord did not get the Dromon");
        check(ShipyardPlan.ShipKeyForLord(-1, false) == null &&
              ShipyardPlan.ShipKeyForLord(8, false) == null,
            "Unknown Lord identity picked a warship");

        for (int direction = 0; direction < 4; direction++)
        {
            int d = direction;
            bool Sea(int x, int y) => d == 0 ? y < 0 : d == 1 ? x >= 7 :
                                      d == 2 ? y >= 7 : x < 0;
            bool Land(int x, int y) => x >= 0 && x < 7 && y >= 0 && y < 7;
            bool Entrance(int x, int y) => !Sea(x, y);
            check(ShipyardPlan.TrySite(0, 0, d, Land, Sea, Entrance,
                out int bx, out int by), "7x7 shipyard rejected a clear coast " + d);
            check(ShipFootprint.Fits(bx, by, Sea),
                "Shipyard berth crosses land " + d);
            bool BlockedSea(int x, int y) => Sea(x, y) && !(x == bx && y == by);
            check(!ShipyardPlan.TrySite(0, 0, d, Land, BlockedSea, Entrance,
                out _, out _), "Shipyard accepted a blocked berth " + d);
            check(!ShipyardPlan.TrySite(0, 0, d, Land, Sea, (_, _) => false,
                out _, out _), "Shipyard accepted no Keep access " + d);
        }
        check(!ShipyardPlan.TrySite(0, 0, 0, (_, _) => true, (_, _) => false,
            (_, _) => true, out _, out _), "Inland shipyard accepted");
    }
}
