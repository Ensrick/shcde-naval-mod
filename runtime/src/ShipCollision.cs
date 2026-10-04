using System;
using System.Collections.Generic;
using SHCDESE.API;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;

namespace ByzantineNaval
{
    internal sealed unsafe partial class ShipController
    {
        internal int HullChecks, HullWaits;

        // Native units have only ONE next-occupant pointer (+0x29E). These extra cells
        // are exclusively mod-owned: never insert a carrier into several native tile lists.
        internal HashSet<long> OccupiedHullCells(int exceptGlobal = 0, bool destinations = false, bool civilian = false)
        {
            if (registry.TryGet(exceptGlobal, out ShipRecord moving)) civilian = moving.Kind.Civilian;
            var occupied = new HashSet<long>();
            foreach (ShipRecord other in registry.Snapshot())
            {
                if (other.GlobalId == exceptGlobal) continue;
                if (!ShipTraffic.Blocks(civilian, other.Kind.Civilian)) continue;
                int id = GameUnitManagerAPI.Instance.GetByGlobalId(other.GlobalId);
                if (id <= 0 || !GameUnitManagerAPI.Instance.TryGetUnitById(id, out GameUnit* u) || u == null ||
                    NativeUnit.Global(u) != other.GlobalId || !NativeUnit.IsCarrier(u) ||
                    (u->r_AliveState != AliveState.IsAlive && u->r_AliveState != AliveState.NeedsInit)) continue;
                AddCurrentHull(occupied, u);
                if (destinations && other.HasOrder) ShipFootprint.Add(occupied, other.TargetX, other.TargetY);
            }
            return occupied;
        }

        internal static void AddCurrentHull(HashSet<long> occupied, GameUnit* u)
        {
            if (ShipMovementState.InTransition(u))
            {
                int nx = u->r_NextTilePositionX2, ny = u->r_NextTilePositionY2;
                // Substep 7 is already at the destination centre: eight world-unit advances.
                if (u->r_MovementSubstep == 7) ShipFootprint.Add(occupied, nx, ny);
                else
                {
                    int d = NativeUnit.ReadU16(u, 0x2B0) & 7; // map-relative, NOT drawing facing
                    ShipFootprint.AddSweep(occupied, nx - WaterMap.Dx[d], ny - WaterMap.Dy[d], nx, ny);
                }
            }
            else ShipFootprint.Add(occupied, NativeUnit.TileX(u), NativeUnit.TileY(u));
        }

        internal bool CanPlaceShip(int x, int y) => new ShipClearance(OccupiedHullCells()).Fits(x, y);
        internal bool CanPlaceFishingBoat(int x, int y) => new ShipClearance(OccupiedHullCells(0, false, true)).Fits(x, y);

        private ShipClearance NavigationClearance(int global) => new ShipClearance(OccupiedHullCells(global, true));

        // Runs before RVA 0x1855A0, inside the simulation lock. OnUnitMovement is
        // actually registration at 0x180230 and would be too late to prevent a collision.
        internal bool AllowNativeShipStep(GameUnit* u, int id, int extraSteps)
        {
            if (!TryGetShip(u, out ShipRecord ship) || !NativeUnit.IsMoving(u)) return true;
            HullChecks++;
            int steps = extraSteps + (short)NativeUnit.ReadU16(u, 0x3CE) + 1;
            if (steps <= 0) return true;
            if (steps > 64) { NavalLog.Once("step-budget", "Ship movement budget exceeds audited limit; held safely", true); return false; }
            var swept = new HashSet<long>();
            AddCurrentHull(swept, u);
            ShipMovementState.PlanningStart(u, out int x, out int y);
            int sub = u->r_MovementSubstep, index = u->r_CurrentPathPlanIndex;
            for (int i = 0; i < steps; i++)
            {
                if (++sub < 8) continue;
                sub = 0;
                if (index >= u->r_PathPlanLength) break;
                if (!GamePathingManagerAPI.Instance.TryGetPackedPathDirection(id, index++, out PackedPathDirection direction)) return false;
                int d = (int)direction;
                if (d < 0 || d > 7) return false;
                int nx = x + WaterMap.Dx[d], ny = y + WaterMap.Dy[d];
                ShipFootprint.AddSweep(swept, x, y, nx, ny);
                x = nx; y = ny;
            }
            var clearance = new ShipClearance(OccupiedHullCells(ship.GlobalId));
            foreach (long key in swept)
            {
                if (clearance.Cell(unchecked((int)key), (int)(key >> 32))) continue;
                HullWaits++;
                if (!ship.HullWaiting)
                {
                    ship.HullWaiting = true; ship.HullWaitStart = NavalLog.Tick; ship.HullRetryTick = NavalLog.Tick;
                    NavalLog.Info($"hull wait: {ship.Kind.Key}#{ship.GlobalId} at {NativeUnit.TileX(u)},{NativeUnit.TileY(u)}; next sweep is occupied or not clear sea");
                }
                return false;
            }
            ship.HullWaiting = false;
            return true;
        }

        private void RetryHullWait(ShipRecord ship, GameUnit* u, int id, int tick)
        {
            if (!ship.HullWaiting || !ship.HasOrder || tick - ship.HullRetryTick < 32) return;
            ship.HullRetryTick = tick;
            // Never rewrite world/tile coordinates to resolve congestion. Re-route only
            // at a tile centre; in-flight reservations keep both ends until it is safe.
            if (u->r_MovementSubstep < 7 || tick - ship.HullWaitStart >= 480) return;
            ShipMovementState.PlanningStart(u, out int sx, out int sy);
            ShipClearance free = NavigationClearance(ship.GlobalId);
            if (WaterMap.TryFindPath(sx, sy, ship.TargetX, ship.TargetY, Math.Min(NavalConfig.MaxPathNodes, 4000),
                out List<PackedPathDirection> path, out _, free.Fits) && WritePlan(u, id, path, ship.TargetX, ship.TargetY))
                NavalLog.Info($"hull replan: {ship.Kind.Key}#{ship.GlobalId}, {path.Count} steps");
        }
    }
}
