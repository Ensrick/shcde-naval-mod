using System;
using ByzantineNaval;

// U-37: the ship spawn must never place a ship for a player the local client is not.
// ShipPlacement.TrySpawn passes the requested owner (hotkey: the local id; editor click: the
// native mapper's player) and the local id read when the requested one is not a player.
internal static class ShipSpawnOwnerTests
{
    internal static void Run(Action<bool,string> check)
    {
        for(int p=1;p<=8;p++)
        {
            check(ShipSpawnOwner.IsPlayer(p),"player "+p+" rejected");
            check(ShipSpawnOwner.TryResolve(p,p,out int owner) && owner==p,"hotkey owner "+p+" changed");
            check(ShipSpawnOwner.TryResolve(p,-1,out owner) && owner==p,"valid requested owner "+p+" lost to the local id");
            check(ShipSpawnOwner.TryResolve(0,p,out owner) && owner==p,"editor click without a mapper player did not take local "+p);
            check(ShipSpawnOwner.TryResolve(-1,p,out owner) && owner==p,"requested -1 did not take local "+p);
        }
        foreach(int bad in new[]{-1,0,9,int.MinValue,int.MaxValue,255,65535})
        {
            check(!ShipSpawnOwner.IsPlayer(bad),"non-player "+bad+" accepted");
            // The 0.2.8 defect: Math.Max(1, -1) placed the ship for player 1.
            check(!ShipSpawnOwner.TryResolve(bad,bad,out int owner) && owner==0,"local id "+bad+" placed a ship for player "+owner);
            foreach(int other in new[]{-1,0,9})
                check(!ShipSpawnOwner.TryResolve(bad,other,out owner) && owner==0,"owner "+bad+"/local "+other+" placed a ship for player "+owner);
        }
        check(ShipSpawnOwner.FirstPlayer==1 && ShipSpawnOwner.LastPlayer==8,"player range is not SE's 1..MAX_PLAYERS (8)");
    }
}
