using R3;
using SHCDESE.API;
using SHCDESE.EventAPI;
using SHCDESE.EventAPI.Tribes;
using SHCDESE.EventAPI.Units;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace ByzantineNaval
{
    /// <summary>
    /// The ship logic on the simulation thread: tagging carriers, sailing orders, the water planner
    /// writing into the native path plan, boarding and unloading, save/load and the session events.
    /// Mechanism and offsets: docs/NAVAL_FEASIBILITY.md sections 1.4, 3.2 and 6 (hooks H3-H8).
    /// </summary>
    internal sealed unsafe partial class ShipController : IDisposable
    {
        /// <summary>A right-click on a water tile this close to a ship's anchor tile is a board order (the hull spans 3 x 6 tiles).</summary>
        internal const int BoardClickRadius = 3;
        /// <summary>Troops board from any walkable tile this close to the ship's anchor tile.</summary>
        internal const int BoardReachTiles = 2;

        private readonly ShipRegistry registry = new ShipRegistry();
        private readonly object engineLock;
        private readonly List<IDisposable> subscriptions = new List<IDisposable>();
        private readonly Dictionary<int, int> deleting = new Dictionary<int, int>();
        private readonly List<int> members = new List<int>(64);
        private readonly List<(int unitId, ShipRecord ship)> shipMembers = new List<(int, ShipRecord)>();
        private readonly List<int> otherMembers = new List<int>(64);
        private readonly HashSet<long> landedTiles = new HashSet<long>();
        private Action<int> tickHandler;
        private bool saveRegistered, tickSubscribed;
        private int orderSerial;

        internal ShipController()
        {
            engineLock = typeof(global::EngineInterface).GetField("threadLock", BindingFlags.Static | BindingFlags.NonPublic)
                ?.GetValue(null) ?? throw new MissingFieldException("EngineInterface.threadLock");
        }

        internal object EngineLock => engineLock;
        internal ShipRegistry Registry => registry;

        internal void Install()
        {
            if (saveRegistered) throw new InvalidOperationException("The ship controller is already installed.");
            if (!ModSaveDataAPI.Instance.RegisterModDataHandler(ShipCatalog.SaveKey,
                context => registry.Save(),
                (bytes, context) =>
                {
                    try
                    {
                        registry.Load(bytes);
                        NavalLog.Info($"save data loaded: {registry.Count} ship(s): {registry.Summary()}");
                    }
                    catch (Exception ex)
                    {
                        registry.Clear();
                        NavalLog.Error("ship save data in this file was rejected; every ship becomes an ordinary Catapult. " + ex.Message);
                    }
                },
                () =>
                {
                    ResetCommands();
                    // The unload event can come from a native detour off the Unity thread: only drop state.
                    registry.Clear();
                    lock (deleting) deleting.Clear();
                    NavalLog.Tick = 0;
                }))
                throw new InvalidOperationException($"Save handler identifier {ShipCatalog.SaveKey} is already registered.");
            saveRegistered = true;
            NavalLog.Info("hook installed: ModSaveDataAPI handler " + ShipCatalog.SaveKey);
            try
            {
                subscriptions.Add(TribeR3EventHooks.OnTribeIssueOrderMoveHere.Observable.Subscribe(args =>
                {
                    try { OnTribeMoveHere(args); }
                    catch (Exception ex) { NavalLog.Once("fail:tribe", "tribe order handling failed: " + ex, true); }
                }));
                NavalLog.Info("hook installed: TribeR3EventHooks.OnTribeIssueOrderMoveHere (Pre)");
                subscriptions.Add(TribeR3EventHooks.OnTribeIssueOrderWithTarget.Observable.Subscribe(args =>
                {
                    if (args.Phase != EventHookPhase.Post || args.AICommand != TribeAICommand.UnitStop ||
                        GameNetworkAPI.IsMultiplayerGame()) return;
                    try
                    {
                        var stopped = new List<int>();
                        if (!GameTribeManagerAPI.Instance.GetUnits(args.TribeId, stopped)) return;
                        foreach (int id in stopped)
                        {
                            GameUnit* unit = NativeUnit.Alive(id);
                            if (TryGetShip(unit, out ShipRecord ship)) StopShip(ship, unit, id, "native Stop order");
                        }
                    }
                    catch (Exception ex) { NavalLog.Once("fail:stop", "ship stop handling failed: " + ex, true); }
                }));
                subscriptions.Add(UnitR3EventHooks.OnUnitMoveHere.Observable.Subscribe(args =>
                {
                    try { OnUnitMoveHere(args); }
                    catch (Exception ex) { NavalLog.Once("fail:unitmove", "unit move handling failed: " + ex, true); }
                }));
                NavalLog.Info("hook installed: UnitR3EventHooks.OnUnitMoveHere (Pre)");
                subscriptions.Add(UnitR3EventHooks.OnUnitDelete.Observable.Subscribe(args =>
                {
                    try { OnUnitDelete(args); }
                    catch (Exception ex) { NavalLog.Once("fail:delete", "unit delete handling failed: " + ex, true); }
                }));
                subscriptions.Add(UnitR3EventHooks.OnUnitKilledByMelee.Observable.Subscribe(args =>
                {
                    if (args.Phase != EventHookPhase.Post) return;
                    try { OnShipKilled(args.AttackedUnitId, "melee"); }
                    catch (Exception ex) { NavalLog.Once("fail:killed", "kill handling failed: " + ex, true); }
                }));
                subscriptions.Add(UnitR3EventHooks.OnUnitKilledByProjectile.Observable.Subscribe(args =>
                {
                    if (args.Phase != EventHookPhase.Post) return;
                    try { OnShipKilled((int)args.AttackedUnitId, "projectile"); }
                    catch (Exception ex) { NavalLog.Once("fail:killed", "kill handling failed: " + ex, true); }
                }));
                NavalLog.Info("hook installed: UnitR3EventHooks.OnUnitDelete, OnUnitKilledByMelee, OnUnitKilledByProjectile");
                subscriptions.Add(UnitR3EventHooks.OnUnitTakeProjectileDamageEx.Observable.Subscribe(args =>
                {
                    try { OnShipProjectileDamage(args); }
                    catch (Exception ex) { NavalLog.Once("fail:arrow", "ship arrow guard failed; native damage kept: " + ex, true); }
                }));
                NavalLog.Info("hook installed: UnitR3EventHooks.OnUnitTakeProjectileDamageEx (Pre); ordinary arrows deal no damage to ships (N-15)");
                subscriptions.Add(MapLoaderR3EventHooks.OnStartMap.Observable.Subscribe(args =>
                {
                    if (args.Phase != EventHookPhase.Post) return;
                    try { Reapply("start map"); }
                    catch (Exception ex) { NavalLog.Once("fail:reapply", "re-apply failed: " + ex, true); }
                }));
                subscriptions.Add(MapLoaderR3EventHooks.OnLoadSave.Observable.Subscribe(args =>
                {
                    if (args.Phase != EventHookPhase.Post) return;
                    try { Reapply("load save"); }
                    catch (Exception ex) { NavalLog.Once("fail:reapply", "re-apply failed: " + ex, true); }
                }));
                subscriptions.Add(MapLoaderR3EventHooks.OnUnloadMap.Observable.Subscribe(args =>
                {
                    ResetCommands();
                    if (args.Phase == EventHookPhase.Pre && registry.Count > 0)
                        NavalLog.Info($"map unloading: dropping {registry.Count} ship record(s)");
                    registry.Clear();
                    lock (deleting) deleting.Clear();
                    NavalLog.Tick = 0;
                }));
                NavalLog.Info("hook installed: MapLoaderR3EventHooks.OnStartMap/OnLoadSave (Post re-apply), OnUnloadMap (clear)");
                tickHandler = Tick;
                GameTimeManagerAPI.Instance.OnTick += tickHandler;
                tickSubscribed = true;
                NavalLog.Info("hook installed: GameTimeManagerAPI.OnTick (arrival, boarding, parking)");
            }
            catch { Dispose(); throw; }
        }

        public void Dispose()
        {
            ResetCommands();
            if (tickSubscribed)
            {
                tickSubscribed = false;
                try { GameTimeManagerAPI.Instance.OnTick -= tickHandler; } catch (Exception) { }
            }
            for (int i = subscriptions.Count - 1; i >= 0; i--)
            {
                try { subscriptions[i].Dispose(); }
                catch (Exception ex) { NavalLog.Warn("event subscription could not unwind: " + ex.Message); }
            }
            subscriptions.Clear();
            if (saveRegistered)
            {
                saveRegistered = false;
                try { ModSaveDataAPI.Instance.UnregisterModDataHandler(ShipCatalog.SaveKey); }
                catch (Exception ex) { NavalLog.Warn("save handler could not unwind: " + ex.Message); }
            }
        }

        // ---- identity -------------------------------------------------------------------------

        /// <summary>The kind and facing of a live registered ship, for the sprite hook (Unity thread).</summary>
        internal bool TryReadShipView(int unitId, out ShipKind kind, out int facing)
        {
            kind = null;
            facing = 0;
            if (unitId <= 0 || registry.Count == 0) return false;
            lock (engineLock)
            {
                GameUnit* unit = NativeUnit.Alive(unitId);
                if (unit == null || !NativeUnit.IsCarrier(unit)) return false;
                if (!registry.TryGet(NativeUnit.Global(unit), out ShipRecord ship)) return false;
                kind = ship.Kind;
                facing = NativeUnit.Facing(unit);
                return true;
            }
        }

        /// <summary>Register a freshly spawned Catapult as a ship and give it the ship fields.</summary>
        internal ShipRecord TagShip(int unitId, ShipKind kind, string source)
        {
            lock (engineLock)
            {
                GameUnit* unit = NativeUnit.Alive(unitId);
                if (unit == null)
                {
                    // spawn_ex leaves the record in NeedsInit until the unit loop runs; accept that too.
                    if (!GameUnitManagerAPI.Instance.TryGetUnitById(unitId, out unit) || unit == null || unit->r_AliveState == AliveState.None)
                    {
                        NavalLog.Warn($"tag failed: unit {unitId} is not present ({source})");
                        return null;
                    }
                }
                if (!NativeUnit.IsCarrier(unit))
                {
                    NavalLog.Warn($"tag failed: unit {unitId} is type {(int)unit->r_UnitChimp}, not the Catapult carrier ({source})");
                    return null;
                }
                int global = NativeUnit.Global(unit);
                if (global <= 0) { NavalLog.Warn($"tag failed: unit {unitId} has no global ID ({source})"); return null; }
                ShipRecord ship = registry.Add(global, kind);
                if (ship == null)
                {
                    NavalLog.Warn($"tag failed: unit {unitId} global {global} is already an embarked passenger ({source})");
                    return null;
                }
                ApplyShipFields(unit);
                NavalLog.Info($"ship tagged: {kind.DisplayName} unit {unitId} global {global} owner {NativeUnit.Owner(unit)} at {NativeUnit.TileX(unit)},{NativeUnit.TileY(unit)} " +
                    $"movementMode={NativeUnit.ReadU16(unit, NativeUnit.MovementModeOffset)} speed={NativeUnit.ReadU16(unit, NativeUnit.BaseSpeedOffset)} capacity={kind.Capacity} ({source})");
                return ship;
            }
        }

        private static void ApplyShipFields(GameUnit* unit)
        {
            NativeUnit.WriteU16(unit, NativeUnit.MovementModeOffset, (ushort)NavalConfig.MovementMode);
            NativeUnit.WriteU16(unit, NativeUnit.FrozenOffset, 0);
            NativeUnit.WriteU16(unit, NativeUnit.UnavailableOffset, 0);
            ushort tier = (ushort)NavalConfig.SpeedTier;
            NativeUnit.WriteU16(unit, NativeUnit.BaseSpeedOffset, tier);
            NativeUnit.WriteU16(unit, NativeUnit.LiveSpeedOffset, tier);
        }

        private int arrowsBlocked;

        // N-15: ShipArrowGuard decides; the SE Pre callback's Damage is written back to the native
        // damage register. Runs on the caller thread of the native damage routine; the registry is locked.
        private void OnShipProjectileDamage(UnitTakeDamageByProjectileExEventArgs args)
        {
            if (args.Phase != EventHookPhase.Pre || args.Damage <= 0) return;
            GameUnit* unit = NativeUnit.Alive(args.AttackedUnitId);
            if (!TryGetShip(unit, out ShipRecord ship) || GameNetworkAPI.IsMultiplayerGame()) return;
            if (!GameProjectileManagerAPI.Instance.TryGetProjectileById(args.ProjectileId, out GameProjectile* projectile) ||
                projectile == null) return;
            int damage = args.Damage;
            if (!ShipArrowGuard.Blocks(true, (int)projectile->r_ProjectileType, damage)) return;
            args.Damage = 0;
            int total = System.Threading.Interlocked.Increment(ref arrowsBlocked);
            if (total <= 8 || total % 500 == 0)
                NavalLog.Info($"arrow blocked: ship {ship.GlobalId} ({ship.Kind}) unit {args.AttackedUnitId} projectile {args.ProjectileId} attacker {args.AttackingUnitId} damage {damage} -> 0; total {total}" + (total == 8 ? "; further blocks logged every 500" : ""));
        }

        private bool TryGetShip(GameUnit* unit, out ShipRecord ship)
        {
            ship = null;
            return unit != null && NativeUnit.IsCarrier(unit) && registry.TryGet(NativeUnit.Global(unit), out ship);
        }

        // ---- orders ---------------------------------------------------------------------------

        private void OnTribeMoveHere(TribeIssueOrderMoveHereEventArgs args)
        {
            if (args.Phase != EventHookPhase.Pre || registry.Count == 0) return;
            if (GameNetworkAPI.IsMultiplayerGame()) { NavalLog.Once("mp", "multiplayer game: ship orders are left to the game", true); return; }
            members.Clear();
            shipMembers.Clear();
            otherMembers.Clear();
            if (!GameTribeManagerAPI.Instance.GetUnits(args.TribeId, members)) return;
            foreach (int id in members)
            {
                GameUnit* unit = NativeUnit.Alive(id);
                if (unit == null) continue;
                if (TryGetShip(unit, out ShipRecord ship)) shipMembers.Add((id, ship));
                else otherMembers.Add(id);
            }
            if (shipMembers.Count == 0)
            {
                if (NavalConfig.EnableExperimentalBoarding && otherMembers.Count > 0) TryBoardOrder(args);
                return;
            }
            // Keep native tribe destination, waypoints and per-unit command initialization.
            // Explicitly select the native fallback at 0x118E00, which initializes native
            // unit commands and calls OnUnitMoveHere without the land formation/crew gate.
            if (!ShipFootprint.Fits(args.TileX, args.TileY, WaterMap.IsWater))
            {
                if (otherMembers.Count == 0) { args.SkipOriginalFunction = true; args.ReturnValue = 0; }
                return;
            }
            foreach (var entry in shipMembers) entry.ship.NativeReplans = 0;
            NavalLog.Info($"native tribe order: {args.TribeId} -> {args.TileX},{args.TileY}; ships={shipMembers.Count}; patrol={args.IsPatrolPath}; new={args.IsNewOrder}");
            if (otherMembers.Count == 0 && NativeGroupMove != null)
            {
                // Explicitly choose the engine's unconnected-region route. A sea painter or
                // map editor can leave a stale land PCL; never enter land formation/crew code.
                args.SkipOriginalFunction = true;
                args.ReturnValue = NativeGroupMove(args.TribeId, args.TileX, args.TileY, args.IsPatrolPath, args.IsNewOrder);
                foreach (var entry in shipMembers)
                {
                    GameUnit* moved = NativeUnit.Alive(entry.unitId);
                    if (moved != null && NativeUnit.IsMoving(moved) && args.MoveType != TribeMoveType.NoChange)
                        NativeUnit.WriteU16(moved, 0x78, 16); // native MoveHere's destination pulse; see 0x1222A0
                }
            }
        }

        /// <summary>Troops ordered onto (or next to) an own ship walk to the shore beside it and board when they arrive.</summary>
        private void TryBoardOrder(TribeIssueOrderMoveHereEventArgs args)
        {
            GameUnit* first = NativeUnit.Alive(otherMembers[0]);
            if (first == null) return;
            int owner = NativeUnit.Owner(first);
            // A right-click counts as "board" when it lands on or next to an own ship: within one tile
            // of its anchor, or on a water tile within BoardClickRadius (the hull spans several tiles).
            bool clickOnWater = WaterMap.IsWater(args.TileX, args.TileY);
            ShipRecord target = null;
            GameUnit* shipUnit = null;
            int best = int.MaxValue;
            foreach (ShipRecord ship in registry.Snapshot())
            {
                GameUnit* unit = NativeUnit.AliveByGlobal(ship.GlobalId, out _);
                if (unit == null || NativeUnit.Owner(unit) != owner) continue;
                int distance = NativeUnit.Chebyshev(NativeUnit.TileX(unit), NativeUnit.TileY(unit), args.TileX, args.TileY);
                if (distance > (clickOnWater ? BoardClickRadius : 1) || distance >= best) continue;
                best = distance;
                target = ship;
                shipUnit = unit;
            }
            if (target == null) return;
            int sx = NativeUnit.TileX(shipUnit), sy = NativeUnit.TileY(shipUnit);
            int serial = ++orderSerial;
            int lx = args.TileX, ly = args.TileY;
            if (!(WaterMap.IsWalkableLand(lx, ly) && NativeUnit.Chebyshev(lx, ly, sx, sy) <= BoardReachTiles) &&
                !WaterMap.Nearest(sx, sy, BoardReachTiles, WaterMap.IsWalkableLand, out lx, out ly))
            {
                NavalLog.Info($"order #{serial}: tribe {args.TribeId} clicked ship {target.Kind.Key}#{target.GlobalId} at {sx},{sy} but no walkable land lies within {BoardReachTiles} tiles of it; the order is left to the game");
                return;
            }
            int queued = 0, skipped = 0;
            int free = target.Kind.Capacity - target.Passengers.Count;
            foreach (int id in otherMembers)
            {
                GameUnit* unit = NativeUnit.Alive(id);
                if (unit == null || NativeUnit.Owner(unit) != owner) continue;
                int global = NativeUnit.Global(unit);
                if (global <= 0 || registry.IsPassenger(global, out _) || target.Pending.Exists(p => p.GlobalId == global)) { skipped++; continue; }
                if (queued >= free) { skipped++; continue; }
                target.Pending.Add(new PendingBoarder { GlobalId = global, DeadlineTick = NavalLog.Tick + NavalConfig.BoardTimeoutTicks });
                queued++;
            }
            NavalLog.Info($"order #{serial}: board {target.Kind.Key}#{target.GlobalId} at {sx},{sy}: {queued} troop(s) queued, {skipped} skipped (aboard, queued or over capacity {target.Passengers.Count}/{target.Kind.Capacity}); " +
                $"move target redirected from {args.TileX},{args.TileY} to shore {lx},{ly}; timeout {NavalConfig.BoardTimeoutTicks} ticks");
            args.TileX = lx;
            args.TileY = ly;
        }

        /// <summary>The game (a state machine, or the executor re-planning a blocked step) asks a ship to move.</summary>
        private void OnUnitMoveHere(UnitMoveHereEventArgs args)
        {
            if (args.Phase != EventHookPhase.Pre || registry.Count == 0) return;
            if (GameNetworkAPI.IsMultiplayerGame()) return;
            GameUnit* unit = NativeUnit.Alive(args.UnitId);
            if (!TryGetShip(unit, out ShipRecord ship)) return;
            args.SkipOriginalFunction = true;
            if (!WaterMap.IsWater(args.TileX, args.TileY))
            {
                NavalLog.Once($"unitmove:{ship.GlobalId}:{args.TileX},{args.TileY}",
                    $"{ship.Kind.Key}#{ship.GlobalId}: the game asked it to move to land tile {args.TileX},{args.TileY}; refused (logged once per tile)");
                args.ReturnValue = 0;
                StopShip(ship, unit, args.UnitId, "native move to non-sea tile rejected");
                return;
            }
            bool unload = ship.HasOrder && ship.UnloadOnArrival && ship.TargetX == args.TileX && ship.TargetY == args.TileY;
            args.ReturnValue = Sail(ship, unit, args.UnitId, args.TileX, args.TileY, unload, ship.UnloadX, ship.UnloadY, ++orderSerial, "unit move request", true) ? 1 : 0;
        }

        internal bool SailAutomatic(int global, int x, int y)
        {
            GameUnit* unit = NativeUnit.AliveByGlobal(global, out int id);
            return unit != null && registry.TryGet(global, out ShipRecord ship) && NavigationClearance(global).Fits(x,y) &&
                Sail(ship, unit, id, x, y, false, 0, 0, ++orderSerial, "fishery");
        }

        private bool Sail(ShipRecord ship, GameUnit* unit, int unitId, int destX, int destY, bool unload, int unloadX, int unloadY, int serial, string source, bool nativeRequest = false)
        {
            if (GameNetworkAPI.IsMultiplayerGame()) return false;
            if (!nativeRequest) ship.NativeReplans = 0;
            else if (ship.HasOrder && ++ship.NativeReplans > 3)
            {
                LogState(ship, unit, unitId, "native replan limit reached");
                StopShip(ship, unit, unitId, "native executor requested more than three replans");
                return false;
            }
            LogState(ship, unit, unitId, "before order #" + serial + " (" + source + ")");
            // Native MoveHere (0x196280) replans from the destination of the active tile
            // transition, not the current tile, which changes halfway through interpolation.
            ShipMovementState.PlanningStart(unit, out int sx, out int sy);
            if (!WaterMap.IsWater(NativeUnit.TileX(unit), NativeUnit.TileY(unit)))
            {
                StopShip(ship, unit, unitId, "carrier is outside clear sea; not rerouted through land");
                return false;
            }
            ShipClearance clearance = NavigationClearance(ship.GlobalId);
            if (!clearance.Fits(sx, sy))
            {
                StopShip(ship, unit, unitId, "existing hull overlaps shore, a structure, or another ship; no automatic relocation");
                return false;
            }
            // Reject a shoreline click even when its centre tile is water. Only an occupied
            // clear-sea destination may fan out into separate nearby berths for a group.
            if (!ShipFootprint.Fits(destX, destY, WaterMap.IsWater) ||
                !WaterMap.Nearest(destX, destY, 18, clearance.Fits, out destX, out destY))
            {
                StopShip(ship, unit, unitId, "destination cannot fit the full ship footprint");
                return false;
            }
            if (!WaterMap.TryFindPath(sx, sy, destX, destY, NavalConfig.MaxPathNodes, out List<PackedPathDirection> path, out int expanded, clearance.Fits))
            {
                NavalLog.Info($"order #{serial}: {ship.Kind.Key}#{ship.GlobalId} no water path from {sx},{sy} to {destX},{destY} (expanded {expanded} tiles); {source}");
                StopShip(ship, unit, unitId, "no valid sea path");
                return false;
            }
            ApplyShipFields(unit); // initialization or native state changes may have reset the mode
            if (!WritePlan(unit, unitId, path, destX, destY))
            {
                NavalLog.Warn($"order #{serial}: {ship.Kind.Key}#{ship.GlobalId} plan of {path.Count} steps could not be written; {source}");
                StopShip(ship, unit, unitId, "path write failed");
                return false;
            }
            ship.HasOrder = true;
            ship.HullWaiting = false;
            ship.TargetX = destX; ship.TargetY = destY;
            ship.UnloadOnArrival = unload;
            ship.UnloadX = unloadX; ship.UnloadY = unloadY;
            ship.StuckLogged = false;
            ship.OrderSerial = serial;
            ship.Progress = new MovementProgress();
            ObserveProgress(ship, unit, NavalLog.Tick);
            NavalLog.Info($"plan #{serial}: {ship.Kind.Key}#{ship.GlobalId} unit {unitId} from {sx},{sy} to {destX},{destY}: {path.Count} steps (expanded {expanded}), " +
                $"pathState={unit->r_PathPlanStateBitFlags} substep={unit->r_MovementSubstep} unloadOnArrival={unload}{(unload ? $" at {unloadX},{unloadY}" : "")}; {source}");
            if (path.Count == 0 && !NativeUnit.IsMoving(unit)) Arrive(ship, unit, unitId, "already there");
            return true;
        }

        /// <summary>Mirror c_game_unit_issueorder_movehere's success path (0x196280) for a plan we built ourselves.</summary>
        internal static bool WritePlan(GameUnit* unit, int unitId, List<PackedPathDirection> path, int destX, int destY)
        {
            if (!WaterMap.TryTileId(destX, destY, out int destId)) return false;
            if (!GamePathingManagerAPI.Instance.ReplaceUnitPathPlan(unitId, path.ToArray(), 0)) return false;
            int curX = unit->r_CurrentTilePositionX, curY = unit->r_CurrentTilePositionY;
            uint curId = unit->r_CurrentPositionTileId;
            unit->r_PathPlanLength = (ushort)path.Count;
            unit->r_CurrentPathPlanIndex = 0;
            // Preserve an already-running interpolation; only initialize a stationary unit.
            ShipMovementState.BeginPlan(unit, path.Count);
            unit->r_TargetTilePositionX = (ushort)destX;
            unit->r_TargetTilePositionY = (ushort)destY;
            unit->r_TargetPositionTileId = (uint)destId;
            unit->r_PreviousTilePositionX = (ushort)curX;
            unit->r_PreviousTilePositionY = (ushort)curY;
            unit->r_PreviousPositionTileId = curId;
            unit->r_TargetTilePositionX2 = (ushort)destX;
            unit->r_TargetTilePositionY2 = (ushort)destY;
            // Native destination overlays (0x1222A0) use the formation target, which must
            // agree with the berth assigned to this hull rather than the group's centre.
            unit->r_AttackMoveToTargetTileX = (ushort)destX;
            unit->r_AttackMoveToTargetTileY = (ushort)destY;
            unit->r_SelectedConnectionRecordId = 0;
            unit->r_InitialNextOrTargetPCLId = 0;
            NativeUnit.WriteU16(unit, NativeUnit.BlockedWaitOffset, 0);
            NativeUnit.WriteU16(unit, NativeUnit.MoatPlanOffset, 0);
            NativeUnit.WriteU32(unit, NativeUnit.RetryOffset, 0);
            NativeUnit.WriteU32(unit, NativeUnit.RetryOffset + 4, 0);
            return true;
        }

        // ---- tick -----------------------------------------------------------------------------

        private void Tick(int tick)
        {
            NavalLog.Tick = tick;
            if (GameNetworkAPI.IsMultiplayerGame()) { ResetCommands(); return; }
            if (registry.Count == 0) return;
            try
            {
                DrainCommands();
                foreach (ShipRecord ship in registry.Snapshot())
                {
                    GameUnit* unit = NativeUnit.AliveByGlobal(ship.GlobalId, out int unitId);
                    if (unit == null) continue; // deletion and death are handled by their events
                    TickShip(ship, unit, unitId, tick);
                }
            }
            catch (Exception ex) { NavalLog.Once("fail:tick", "ship tick failed: " + ex, true); }
        }

        private void TickShip(ShipRecord ship, GameUnit* unit, int unitId, int tick)
        {
            int sx = NativeUnit.TileX(unit), sy = NativeUnit.TileY(unit);
            RetryHullWait(ship, unit, unitId, tick);
            if ((tick & 63) == 0) ApplyShipFields(unit); // cheap insurance against anything resetting the fields
            if (ship.HasOrder && !NativeUnit.IsMoving(unit))
            {
                if (sx == ship.TargetX && sy == ship.TargetY) Arrive(ship, unit, unitId, "reached target");
                else if (!ship.StuckLogged)
                {
                    ship.StuckLogged = true;
                    LogState(ship, unit, unitId, "executor stopped before destination");
                    NavalLog.Info($"{ship.Kind.Key}#{ship.GlobalId} stopped at {sx},{sy} short of {ship.TargetX},{ship.TargetY} (pathState={unit->r_PathPlanStateBitFlags}, blockedWait={NativeUnit.ReadU16(unit, NativeUnit.BlockedWaitOffset)}); order dropped");
                    ship.HasOrder = false;
                }
            }
            if (ship.HasOrder)
            {
                bool stalled = ObserveProgress(ship, unit, tick);
                if (stalled)
                {
                    LogState(ship, unit, unitId, "no native position/cursor progress for 512 simulation ticks");
                    StopShip(ship, unit, unitId, "stalled; inspect last state snapshot");
                }
                else if (NavalConfig.MovementDiagnostics && tick - ship.LastDiagnosticTick >= 64)
                {
                    ship.LastDiagnosticTick = tick;
                    LogState(ship, unit, unitId, "progress");
                }
            }
            if (ship.Pending.Count > 0)
            {
                for (int i = ship.Pending.Count - 1; i >= 0; i--)
                {
                    PendingBoarder pending = ship.Pending[i];
                    GameUnit* troop = NativeUnit.AliveByGlobal(pending.GlobalId, out int troopId);
                    if (troop == null) { ship.Pending.RemoveAt(i); NavalLog.Info($"boarding of global {pending.GlobalId} cancelled: unit gone"); continue; }
                    if (NativeUnit.Chebyshev(NativeUnit.TileX(troop), NativeUnit.TileY(troop), sx, sy) <= BoardReachTiles)
                    {
                        ship.Pending.RemoveAt(i);
                        if (ship.Passengers.Count >= ship.Kind.Capacity)
                            NavalLog.Info($"boarding of unit {troopId} refused: {ship.Kind.Key}#{ship.GlobalId} is full ({ship.Passengers.Count}/{ship.Kind.Capacity})");
                        else Board(ship, troop, troopId, sx, sy);
                        continue;
                    }
                    if (tick > pending.DeadlineTick)
                    {
                        ship.Pending.RemoveAt(i);
                        NavalLog.Info($"boarding of unit {troopId} timed out: still {NativeUnit.Chebyshev(NativeUnit.TileX(troop), NativeUnit.TileY(troop), sx, sy)} tiles from {ship.Kind.Key}#{ship.GlobalId}");
                    }
                }
            }
            if (ship.Passengers.Count > 0 && (sx != ship.LastParkX || sy != ship.LastParkY || (tick & 31) == 0))
            {
                ship.LastParkX = sx; ship.LastParkY = sy;
                foreach (int global in ship.Passengers.ToArray())
                {
                    GameUnit* passenger = NativeUnit.AliveByGlobal(global, out int passengerId);
                    if (passenger == null)
                    {
                        registry.RemovePassenger(ship, global);
                        NavalLog.Info($"passenger global {global} of {ship.Kind.Key}#{ship.GlobalId} is gone; dropped");
                        continue;
                    }
                    ApplyPassengerFields(passenger, passengerId, sx, sy);
                }
            }
        }

        private void Arrive(ShipRecord ship, GameUnit* unit, int unitId, string how)
        {
            ship.HasOrder = false;
            NavalLog.Info($"arrived: {ship.Kind.Key}#{ship.GlobalId} unit {unitId} at {NativeUnit.TileX(unit)},{NativeUnit.TileY(unit)} ({how}){(ship.UnloadOnArrival ? $"; unloading at {ship.UnloadX},{ship.UnloadY}" : "")}");
            if (ship.UnloadOnArrival)
            {
                ship.UnloadOnArrival = false;
                Unload(ship, unit, ship.UnloadX, ship.UnloadY, "arrival");
            }
        }

        // ---- boarding -------------------------------------------------------------------------

        private void Board(ShipRecord ship, GameUnit* troop, int troopId, int shipX, int shipY)
        {
            int global = NativeUnit.Global(troop);
            if (global <= 0 || !registry.AddPassenger(ship, global)) return;
            int tileId = (int)troop->r_CurrentPositionTileId;
            if (GameTileManagerAPI.Instance.IsValidTileId(tileId) && GameTileManagerAPI.Instance.GetTileUnitId(tileId) == troopId)
                GameTileManagerAPI.Instance.SetTileUnitId(tileId, 0);
            GamePathingManagerAPI.Instance.ClearUnitPathPlan(troopId);
            troop->r_PathPlanStateBitFlags = 0;
            troop->r_AIState = 0;
            ApplyPassengerFields(troop, troopId, shipX, shipY);
            NavalLog.Info($"board: unit {troopId} global {global} type {(int)troop->r_UnitChimp} -> {ship.Kind.Key}#{ship.GlobalId} ({ship.Passengers.Count}/{ship.Kind.Capacity}); hidden, unavailable, unselectable, parked at {shipX},{shipY}");
        }

        private static void ApplyPassengerFields(GameUnit* passenger, int passengerId, int shipX, int shipY)
        {
            NativeUnit.WriteU16(passenger, NativeUnit.UnavailableOffset, 1);
            if (passenger->r_IsInvisible != 1) GameUnitManagerAPI.Instance.SetIsInvisible(passengerId, true);
            GameUnitManagerAPI.Instance.SetSelectable(passengerId, false);
            if (passenger->r_CurrentTilePositionX != shipX || passenger->r_CurrentTilePositionY != shipY)
                GameUnitManagerAPI.Instance.SetCurrentLocalTilePosition(passengerId, new UnmanagedVector2<ushort>((ushort)shipX, (ushort)shipY));
        }

        private void Unload(ShipRecord ship, GameUnit* unit, int anchorX, int anchorY, string reason)
        {
            if (ship.Passengers.Count == 0) { NavalLog.Info($"unload: {ship.Kind.Key}#{ship.GlobalId} carries nobody ({reason})"); return; }
            int sx = NativeUnit.TileX(unit), sy = NativeUnit.TileY(unit);
            if (!WaterMap.IsWalkableLand(anchorX, anchorY) && !WaterMap.Nearest(sx, sy, 3, WaterMap.IsWalkableLand, out anchorX, out anchorY))
            {
                NavalLog.Info($"unload: {ship.Kind.Key}#{ship.GlobalId} at {sx},{sy} has no walkable land within 3 tiles; passengers stay aboard ({reason})");
                return;
            }
            landedTiles.Clear();
            int landed = 0, kept = 0;
            foreach (int global in ship.Passengers.ToArray())
            {
                GameUnit* passenger = NativeUnit.AliveByGlobal(global, out int passengerId);
                if (passenger == null) { registry.RemovePassenger(ship, global); continue; }
                if (!WaterMap.NearestFreeLand(anchorX, anchorY, 6, landedTiles, out int lx, out int ly)) { kept++; continue; }
                landedTiles.Add(WaterMap.Key(lx, ly));
                Disembark(passenger, passengerId, lx, ly);
                registry.RemovePassenger(ship, global);
                landed++;
                NavalLog.Info($"unload: unit {passengerId} global {global} from {ship.Kind.Key}#{ship.GlobalId} to {lx},{ly}");
            }
            NavalLog.Info($"unload: {ship.Kind.Key}#{ship.GlobalId} at {sx},{sy} landed {landed} troop(s) around {anchorX},{anchorY}, {kept} kept aboard ({reason})");
        }

        private static void Disembark(GameUnit* passenger, int passengerId, int x, int y)
        {
            GameUnitManagerAPI.Instance.SetCurrentLocalTilePosition(passengerId, new UnmanagedVector2<ushort>((ushort)x, (ushort)y));
            NativeUnit.WriteU16(passenger, NativeUnit.UnavailableOffset, 0);
            GameUnitManagerAPI.Instance.SetIsInvisible(passengerId, false);
            GameUnitManagerAPI.Instance.SetSelectable(passengerId, true);
            passenger->r_AIState = 0;
            if (WaterMap.TryTileId(x, y, out int tileId) && GameTileManagerAPI.Instance.GetTileUnitId(tileId) == 0)
                GameTileManagerAPI.Instance.SetTileUnitId(tileId, (ushort)passengerId);
            GameUnitManagerAPI.Instance.MoveToTile(passengerId, x, y);
        }

        // ---- loss -----------------------------------------------------------------------------

        private void OnUnitDelete(UnitDeleteEventArgs args)
        {
            int id = (int)args.UnitId;
            if (args.Phase == EventHookPhase.Pre)
            {
                int global = 0;
                if (GameUnitManagerAPI.Instance.TryGetUnitById(id, out GameUnit* before) && before != null) global = NativeUnit.Global(before);
                lock (deleting) deleting[id] = global;
                return;
            }
            int deletedGlobal;
            lock (deleting)
            {
                if (!deleting.TryGetValue(id, out deletedGlobal)) return;
                deleting.Remove(id);
            }
            if (deletedGlobal <= 0) return;
            // A completed delete can leave the slot briefly present; act only when that exact unit is gone.
            if (GameUnitManagerAPI.Instance.TryGetUnitById(id, out GameUnit* after) && after != null &&
                after->r_GlobalId == (uint)deletedGlobal && after->r_AliveState == AliveState.IsAlive) return;
            if (registry.TryGet(deletedGlobal, out ShipRecord ship)) LoseShip(ship, null, "deleted");
            else if (registry.IsPassenger(deletedGlobal, out int shipGlobal) && registry.TryGet(shipGlobal, out ShipRecord carrier))
            {
                registry.RemovePassenger(carrier, deletedGlobal);
                NavalLog.Info($"passenger global {deletedGlobal} of {carrier.Kind.Key}#{carrier.GlobalId} was deleted");
            }
        }

        private void OnShipKilled(int attackedUnitId, string how)
        {
            if (registry.Count == 0 || attackedUnitId <= 0) return;
            if (!GameUnitManagerAPI.Instance.TryGetUnitById(attackedUnitId, out GameUnit* unit) || unit == null) return;
            if (!NativeUnit.IsCarrier(unit)) return;
            if (!registry.TryGet(NativeUnit.Global(unit), out ShipRecord ship)) return;
            LoseShip(ship, unit, "killed by " + how);
        }

        private void LoseShip(ShipRecord ship, GameUnit* unit, string reason)
        {
            int count = ship.Passengers.Count;
            if (count > 0)
            {
                if (NavalConfig.PassengersDieWithShip)
                {
                    foreach (int global in ship.Passengers.ToArray())
                    {
                        GameUnit* passenger = NativeUnit.AliveByGlobal(global, out int passengerId);
                        registry.RemovePassenger(ship, global);
                        if (passenger == null) continue;
                        NativeUnit.WriteU16(passenger, NativeUnit.UnavailableOffset, 0);
                        GameUnitManagerAPI.Instance.SetIsInvisible(passengerId, false);
                        GameUnitManagerAPI.Instance.SetSelectable(passengerId, true);
                        GameUnitManagerAPI.Instance.KillUnit(passengerId);
                    }
                    NavalLog.Info($"ship lost: {ship.Kind.Key}#{ship.GlobalId} {reason}; {count} passenger(s) killed");
                }
                else if (unit != null)
                {
                    Unload(ship, unit, NativeUnit.TileX(unit), NativeUnit.TileY(unit), reason);
                    foreach (int global in ship.Passengers.ToArray())
                    {
                        GameUnit* passenger = NativeUnit.AliveByGlobal(global, out int passengerId);
                        registry.RemovePassenger(ship, global);
                        if (passenger != null) GameUnitManagerAPI.Instance.KillUnit(passengerId);
                    }
                    NavalLog.Info($"ship lost: {ship.Kind.Key}#{ship.GlobalId} {reason}; passengers unloaded where possible");
                }
                else
                {
                    foreach (int global in ship.Passengers.ToArray())
                    {
                        GameUnit* passenger = NativeUnit.AliveByGlobal(global, out int passengerId);
                        registry.RemovePassenger(ship, global);
                        if (passenger == null) continue;
                        int px = NativeUnit.TileX(passenger), py = NativeUnit.TileY(passenger);
                        if (WaterMap.NearestFreeLand(px, py, 6, null, out int lx, out int ly)) Disembark(passenger, passengerId, lx, ly);
                        else GameUnitManagerAPI.Instance.DeleteUnitSafe(passengerId);
                    }
                    NavalLog.Info($"ship lost: {ship.Kind.Key}#{ship.GlobalId} {reason}; {count} passenger(s) put ashore or removed");
                }
            }
            else NavalLog.Info($"ship lost: {ship.Kind.Key}#{ship.GlobalId} {reason}; no passengers");
            registry.Remove(ship.GlobalId);
        }

        // ---- session --------------------------------------------------------------------------

        private void Reapply(string reason)
        {
            ResetCommands();
            if (GameNetworkAPI.IsMultiplayerGame()) return;
            if (registry.Count == 0) { NavalLog.Info($"session ({reason}): no ships registered"); return; }
            int ships = 0, dropped = 0, passengers = 0;
            foreach (ShipRecord ship in registry.Snapshot())
            {
                GameUnit* unit = NativeUnit.AliveByGlobal(ship.GlobalId, out int unitId);
                if (unit == null || !NativeUnit.IsCarrier(unit))
                {
                    registry.Remove(ship.GlobalId);
                    dropped++;
                    continue;
                }
                ApplyShipFields(unit);
                // The native save contains the packed route, interpolation and tribe waypoints.
                // Restore our bookkeeping from that authoritative state; do not cancel it.
                if (NativeUnit.IsMoving(unit) && WaterMap.IsWater(unit->r_TargetTilePositionX, unit->r_TargetTilePositionY))
                {
                    ship.HasOrder = true;
                    ship.TargetX = unit->r_TargetTilePositionX;
                    ship.TargetY = unit->r_TargetTilePositionY;
                    ship.Progress = new MovementProgress();
                    ship.NativeReplans = 0;
                    ship.StuckLogged = false;
                    // Initialize progress on the first restored simulation tick. The load
                    // callback resets our log tick to zero, but saved ticks may be far ahead.
                    NavalLog.Info($"session {reason}: restored native voyage for {ship.Kind.Key}#{ship.GlobalId} to {ship.TargetX},{ship.TargetY}");
                }
                else if (NativeUnit.IsMoving(unit)) StopShip(ship, unit, unitId, "saved destination is no longer valid sea");
                else ship.HasOrder = false;
                if (!new ShipClearance(OccupiedHullCells(ship.GlobalId)).Fits(NativeUnit.TileX(unit), NativeUnit.TileY(unit)))
                    NavalLog.Warn($"{ship.Kind.Key}#{ship.GlobalId}: saved hull overlaps shore or another ship under the new clearance rules; retained in place, sailing requires a clear hull");
                ship.Pending.Clear();
                ship.LastParkX = ship.LastParkY = -1;
                ships++;
                int sx = NativeUnit.TileX(unit), sy = NativeUnit.TileY(unit);
                foreach (int global in ship.Passengers.ToArray())
                {
                    GameUnit* passenger = NativeUnit.AliveByGlobal(global, out int passengerId);
                    if (passenger == null) { registry.RemovePassenger(ship, global); continue; }
                    ApplyPassengerFields(passenger, passengerId, sx, sy);
                    passengers++;
                }
            }
            NavalLog.Info($"session ({reason}): {ships} ship(s) re-applied with {passengers} passenger(s), {dropped} record(s) dropped: {registry.Summary()}");
        }
    }
}
