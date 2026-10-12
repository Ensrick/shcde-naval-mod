namespace ByzantineNaval
{
    // Owner of a placed ship (U-37). No engine calls here so the offline suite can link it.
    internal static class ShipSpawnOwner
    {
        // SE v2.14.1 GamePlayerManagerAPI.cs:103 MAX_PLAYERS = 8; IsPlayerIdValid (:1176-1178) accepts 1..8.
        // GetLocalPlayerId returns the native slot unchecked (:1600-1604), and the SE network variant
        // returns -1 when no slot is known (GameNetworkAPI.cs:1278-1299).
        internal const int FirstPlayer = 1, LastPlayer = 8;

        internal static bool IsPlayer(int id) => id >= FirstPlayer && id <= LastPlayer;

        // The requested owner wins when it is a player; otherwise the local player, only when that is
        // a player too. 0.2.8 clamped with Math.Max(1, local), so -1 placed a ship for player 1.
        internal static bool TryResolve(int requested, int local, out int owner)
        {
            owner = IsPlayer(requested) ? requested : IsPlayer(local) ? local : 0;
            return owner != 0;
        }
    }
}
