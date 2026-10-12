using MonoMod.RuntimeDetour;
using R3;
using SHCDESE.API;
using SHCDESE.EventAPI;
using SHCDESE.Interop;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace ByzantineNaval
{
    /// <summary>
    /// Puts a ship on a sea tile. An editor button arms the Catapult's native troop tool
    /// (MAPPER_PEOPLE_CATAPULTS); the click reaches EngineInterface.PlaceMapperItem with the map
    /// tile, and instead of the native placement (whose mask 0x50501581 refuses Sea) the plugin calls
    /// GameUnitManagerAPI.CreateUnitWorld, which does no terrain check, and tags the new unit. A hotkey
    /// spawns the armed (or default) kind at the hovered tile as a fallback for the editor and for a
    /// skirmish test. Adapted from ByzantineUnits' UnitPlacement StartMapperItem/PlaceMapperItem route.
    /// </summary>
    internal sealed class ShipPlacement : IDisposable
    {
        private delegate int StartMapper(int item);
        private delegate void PlaceMapper(int item, int x, int y, int size, int player,
            bool inGameNotEditor, bool constructingOnly, int mouseState);

        private readonly ShipController controller;
        private readonly List<IDisposable> subscriptions = new List<IDisposable>();
        private Hook startHook, placeHook;
        private StartMapper startOriginal;
        private PlaceMapper placeOriginal;
        private ShipKind arming, armed;
        private int mapper;

        internal ShipPlacement(ShipController ships)
        {
            controller = ships ?? throw new ArgumentNullException(nameof(ships));
        }

        internal int Mapper => mapper;

        /// <summary>The kind whose button armed the editor tool, while that exact tool is still active.</summary>
        internal ShipKind ArmedKind
        {
            get
            {
                ShipKind current = armed;
                return current != null && MainControls.instance != null &&
                    MainControls.instance.CurrentAction == 7 && MainControls.instance.CurrentSubAction == mapper
                    ? current : null;
            }
        }

        internal void Install(int mapperValue)
        {
            if (startHook != null) throw new InvalidOperationException("Ship placement is already installed.");
            mapper = mapperValue;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
            MethodInfo start = typeof(global::EngineInterface).GetMethod("StartMapperItem", flags)
                ?? throw new MissingMethodException("EngineInterface.StartMapperItem");
            MethodInfo place = typeof(global::EngineInterface).GetMethod("PlaceMapperItem", flags)
                ?? throw new MissingMethodException("EngineInterface.PlaceMapperItem");
            try
            {
                startHook = new Hook(start, (StartMapper)StartMapperDetour);
                startOriginal = startHook.GenerateTrampoline<StartMapper>();
                placeHook = new Hook(place, (PlaceMapper)PlaceMapperDetour);
                placeOriginal = placeHook.GenerateTrampoline<PlaceMapper>();
                NavalLog.Info($"hook installed: EngineInterface.StartMapperItem / PlaceMapperItem (ship buttons arm editor tool {mapper})");
                subscriptions.Add(InputR3EventHooks.OnKeyDown.Observable.Subscribe(args =>
                {
                    try { OnKeyDown(args); }
                    catch (Exception ex) { NavalLog.Once("fail:hotkey", "spawn hotkey failed: " + ex, true); }
                }));
                NavalLog.Info($"hook installed: InputR3EventHooks.OnKeyDown (spawn hotkey {NavalConfig.SpawnKey})");
            }
            catch { Dispose(); throw; }
        }

        public void Dispose()
        {
            Disarm();
            for (int i = subscriptions.Count - 1; i >= 0; i--)
            {
                try { subscriptions[i].Dispose(); } catch (Exception) { }
            }
            subscriptions.Clear();
            try { placeHook?.Dispose(); placeHook = null; placeOriginal = null; }
            catch (Exception ex) { NavalLog.Warn("place hook could not unwind: " + ex.Message); }
            try { startHook?.Dispose(); startHook = null; startOriginal = null; }
            catch (Exception ex) { NavalLog.Warn("arm hook could not unwind: " + ex.Message); }
        }

        /// <summary>Called only by our editor buttons, around the native arming action.</summary>
        internal void Arm(ShipKind kind, Action nativeArm)
        {
            Disarm();
            arming = kind ?? throw new ArgumentNullException(nameof(kind));
            try { nativeArm(); }
            finally { arming = null; }
            NavalLog.Info($"editor: {kind.DisplayName} button {(ReferenceEquals(ArmedKind, kind) ? "armed the Catapult tool" : "did not arm the Catapult tool")}");
        }

        /// <summary>Cancel our session when the editor leaves the troop tabs or switches tools.</summary>
        internal void Sync(bool troopTabVisible)
        {
            if (armed != null && (!troopTabVisible || ArmedKind == null)) Disarm();
        }

        private void Disarm()
        {
            armed = null;
            ShipSprites.ReleaseGhost();
        }

        private int StartMapperDetour(int item)
        {
            Disarm();
            int result = startOriginal(item);
            ShipKind kind = arming;
            if (kind != null && item == mapper && result >= 0) armed = kind;
            return result;
        }

        private void PlaceMapperDetour(int item, int x, int y, int size, int player,
            bool inGameNotEditor, bool constructingOnly, int mouseState)
        {
            ShipKind kind = ArmedKind;
            if (kind == null || item != mapper || inGameNotEditor || constructingOnly || mouseState != 3)
            {
                placeOriginal(item, x, y, size, player, inGameNotEditor, constructingOnly, mouseState);
                return;
            }
            // Our tool: never the native placement (it would refuse the sea tile or place a land Catapult).
            UnmanagedVector2<uint> mouse = GamePlayerManagerAPI.Instance.GetMousePosition();
            NavalLog.Info($"editor click: {kind.DisplayName} PlaceMapperItem tile {x},{y} (cursor manager says {mouse.X},{mouse.Y}) player {player}");
            TrySpawn(kind, x, y, player, "editor click");
        }

        private void OnKeyDown(SHCDESE.EventAPI.Input.UnityInputEventArgs args)
        {
            if (args.Phase == EventHookPhase.Pre &&
                (args.Key == NavalConfig.SailKey || args.Key == NavalConfig.StopKey || args.Key == NavalConfig.SnapshotKey) &&
                (UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftControl) || UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightControl)) &&
                (UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftAlt) || UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightAlt)))
            {
                lock (controller.EngineLock)
                    if (controller.QueueSelectedCommand(args.Key == NavalConfig.SailKey ? ShipCommandKind.Sail :
                        args.Key == NavalConfig.StopKey ? ShipCommandKind.Stop : ShipCommandKind.Snapshot)) args.Result = false;
                return;
            }
            if (args.Phase != EventHookPhase.Pre || args.Key != NavalConfig.SpawnKey) return;
            ShipKind kind = ArmedKind ?? NavalConfig.DefaultSpawnKind;
            if (kind == null) return;
            if (!GamePlayerManagerAPI.Instance.IsCursorInGame())
            {
                NavalLog.Info($"hotkey {args.Key}: cursor is not over the map; nothing spawned");
                return;
            }
            UnmanagedVector2<uint> mouse = GamePlayerManagerAPI.Instance.GetMousePosition();
            int player = GamePlayerManagerAPI.Instance.GetLocalPlayerId();
            NavalLog.Info($"hotkey {args.Key}: {kind.DisplayName} at hovered tile {mouse.X},{mouse.Y} for player {player}");
            lock (controller.EngineLock) TrySpawn(kind, (int)mouse.X, (int)mouse.Y, player, "hotkey");
        }

        private void TrySpawn(ShipKind kind, int x, int y, int player, string source)
        {
            if (GameNetworkAPI.IsMultiplayerGame())
            {
                NavalLog.Once("mp-spawn", "multiplayer game: ships cannot be placed", true);
                return;
            }
            if (!ShipSprites.Covers(kind))
            {
                NavalLog.Warn($"{kind.DisplayName}: no art loaded; not placed ({source})");
                return;
            }
            if (!WaterMap.InBounds(x, y))
            {
                NavalLog.Info($"{kind.DisplayName}: tile {x},{y} is outside the map; not placed ({source})");
                return;
            }
            if (!controller.CanPlaceShip(x, y))
            {
                NavalLog.Info($"{kind.DisplayName}: full hull at {x},{y} overlaps shore, a structure, or another ship; not placed ({source})");
                return;
            }
            // U-37: a local id outside 1..8 (SE gives -1 with no local slot) refuses; 0.2.8 spawned for player 1.
            int local = ShipSpawnOwner.IsPlayer(player) ? player : GamePlayerManagerAPI.Instance.GetLocalPlayerId();
            if (!ShipSpawnOwner.TryResolve(player, local, out int owner))
            {
                NavalLog.Warn($"{kind.DisplayName}: owner {player} and local player id {local} are both outside players 1..8 (no local player slot); not placed ({source})");
                return;
            }
            player = owner;
            long created = GameUnitManagerAPI.Instance.CreateUnitWorld(player, player, x * 8, y * 8, 8, eChimps.CHIMP_TYPE_CATAPULT);
            if (created <= 0 || created > int.MaxValue)
            {
                NavalLog.Warn($"{kind.DisplayName}: CreateUnitWorld returned {created} at {x},{y}; not placed ({source})");
                return;
            }
            NavalLog.Info($"spawn: {kind.DisplayName} Catapult unit {created} at water tile {x},{y} for player {player} ({source})");
            controller.TagShip((int)created, kind, source);
        }
    }
}
