using SHCDESE.API;
using SHCDESE.Interop;
using System.Collections.Concurrent;
using System.Threading;

namespace ByzantineNaval
{
    internal enum ShipCommandKind { Sail, Stop, Snapshot }

    internal sealed unsafe partial class ShipController
    {
        private struct ShipCommand
        {
            internal ShipCommandKind Kind;
            internal int GlobalId, Owner, X, Y, Session;
        }

        private readonly ConcurrentQueue<ShipCommand> commands = new ConcurrentQueue<ShipCommand>();
        private int session;

        private void ResetCommands()
        {
            Interlocked.Increment(ref session);
            while (commands.TryDequeue(out _)) { }
        }

        // Caller holds the engine lock. Only capture IDs here; native mutations run on OnTick.
        internal bool QueueSelectedCommand(ShipCommandKind kind)
        {
            if (GameNetworkAPI.IsMultiplayerGame()) return false;
            int owner = GamePlayerManagerAPI.Instance.GetLocalPlayerId();
            if (owner < 1 || owner > 8) return false;
            if (kind == ShipCommandKind.Sail && !GamePlayerManagerAPI.Instance.IsCursorInGame()) return false;
            var mouse = GamePlayerManagerAPI.Instance.GetMousePosition();
            int queued = 0;
            foreach (var selected in GamePlayerManagerAPI.Instance.GetSelectedChimps())
            {
                GameUnit* unit = NativeUnit.Alive(selected.UnitId);
                if (!TryGetShip(unit, out ShipRecord ship) || NativeUnit.Owner(unit) != owner) continue;
                if (commands.Count >= 128) { NavalLog.Warn("ship command queue full; remaining selections not queued"); break; }
                commands.Enqueue(new ShipCommand { Kind = kind, GlobalId = ship.GlobalId, Owner = owner,
                    X = (int)mouse.X, Y = (int)mouse.Y, Session = session });
                queued++;
            }
            NavalLog.Info($"diagnostic {kind}: queued {queued} owned ship(s) for {mouse.X},{mouse.Y}; runs when simulation advances");
            return queued > 0;
        }

        private void DrainCommands()
        {
            int budget = 16;
            while (budget-- > 0 && commands.TryDequeue(out ShipCommand command))
            {
                if (command.Session != session || !registry.TryGet(command.GlobalId, out ShipRecord ship)) continue;
                GameUnit* unit = NativeUnit.AliveByGlobal(command.GlobalId, out int id);
                if (unit == null || !NativeUnit.IsCarrier(unit) || NativeUnit.Owner(unit) != command.Owner) continue;
                if (command.Kind == ShipCommandKind.Sail)
                    Sail(ship, unit, id, command.X, command.Y, false, 0, 0, ++orderSerial, "direct diagnostic command");
                else if (command.Kind == ShipCommandKind.Stop) StopShip(ship, unit, id, "direct Stop command");
                else LogState(ship, unit, id, "requested snapshot", true);
            }
        }

        private void StopShip(ShipRecord ship, GameUnit* unit, int id, string reason)
        {
            // Native Stop (0x193B80) replaces the moving state with 5 before our Post hook.
            // Preserve the in-flight tile so trimming does not strand world coordinates halfway
            // between tile centres. The executor will finish it with an empty remaining plan.
            if (unit->r_PathPlanStateBitFlags == 5 && unit->r_MovementSubstep < 8)
                unit->r_PathPlanStateBitFlags = 2;
            ship.HasOrder = false;
            ship.HullWaiting = false;
            ship.UnloadOnArrival = false;
            ShipMovementState.TrimAfterCurrentTransition(unit);
            NavalLog.Info($"stop: {ship.Kind.Key}#{ship.GlobalId} unit {id}: {reason}");
        }

        private static bool ObserveProgress(ShipRecord ship, GameUnit* unit, int tick) =>
            ship.Progress.Observe(tick, unit->r_CurrentTilePositionX, unit->r_CurrentTilePositionY,
                unit->r_CurrentWorldPositionX, unit->r_CurrentWorldPositionY,
                unit->r_CurrentPathPlanIndex, unit->r_MovementSubstep);

        private static void LogState(ShipRecord ship, GameUnit* unit, int id, string reason, bool force = false)
        {
            if (!force && !NavalConfig.MovementDiagnostics) return;
            int x = NativeUnit.TileX(unit), y = NativeUnit.TileY(unit);
            string flags = WaterMap.TryTileId(x, y, out int tile) ?
                GameTileManagerAPI.Instance.GetTilePropertyFlag(tile).ToString() : "outside map";
            NavalLog.Info($"state #{ship.OrderSerial}: {ship.Kind.Key}#{ship.GlobalId} unit {id} {reason}; " +
                $"tile={x},{y} world={unit->r_CurrentWorldPositionX},{unit->r_CurrentWorldPositionY} next={unit->r_NextTilePositionX2},{unit->r_NextTilePositionY2} " +
                $"flags={flags} owner={NativeUnit.Owner(unit)} alive={unit->r_AliveState} ai={unit->r_AIState} " +
                $"path={unit->r_PathPlanStateBitFlags} index={unit->r_CurrentPathPlanIndex}/{unit->r_PathPlanLength} substep={unit->r_MovementSubstep} " +
                $"mode={NativeUnit.ReadU16(unit, NativeUnit.MovementModeOffset)} frozen={NativeUnit.ReadU16(unit, NativeUnit.FrozenOffset)} unavailable={NativeUnit.ReadU16(unit, NativeUnit.UnavailableOffset)} " +
                $"speed={NativeUnit.ReadU16(unit, NativeUnit.BaseSpeedOffset)}/{NativeUnit.ReadU16(unit, NativeUnit.LiveSpeedOffset)} wait={NativeUnit.ReadU16(unit, NativeUnit.BlockedWaitOffset)} " +
                $"crew={unit->r_AssignedEngineer1},{unit->r_AssignedEngineer2},{unit->r_AssignedEngineer3},{unit->r_AssignedEngineer4}");
        }
    }
}
