using System;
using System.Reflection;
using MonoMod.RuntimeDetour;
using SHCDESE.API;
using SHCDESE.Interop;

namespace ByzantineNaval
{
    // Own ships use sea navigation, not the Catapult AI's crew-dependent command consumer.
    // Hook the game's managed mouse-to-engine boundary; never synthesize desktop input.
    internal sealed class ShipInput : IDisposable
    {
        private delegate void Selection(int mouseState, bool rightDown, bool rightUp, int[] selected,
            bool selecting, bool established, int[] underCursor, int x, int y, bool top, int[] screen);
        private delegate string ActionText(FatControler self, EngineInterface.PlayState state, bool islamic);
        private readonly ShipController controller;
        private readonly Hook selectionHook, textHook;
        private readonly Selection selectionOriginal;
        private readonly ActionText textOriginal;
        internal int AcceptedMouseOrders { get; private set; }
        internal ShipInput(ShipController ships)
        {
            controller = ships;
            selectionHook = new Hook(typeof(EngineInterface).GetMethod("TroopSelection", BindingFlags.Public | BindingFlags.Static), (Selection)OnSelection);
            selectionOriginal = selectionHook.GenerateTrampoline<Selection>();
            textHook = new Hook(typeof(FatControler).GetMethod("getChimpActionText"), (ActionText)GetActionText);
            textOriginal = textHook.GenerateTrampoline<ActionText>();
            NavalLog.Info("hook installed: native mouse-order boundary and tagged ship status text");
        }
        private void OnSelection(int mouseState, bool rightDown, bool rightUp, int[] selected,
            bool selecting, bool established, int[] underCursor, int x, int y, bool top, int[] screen)
        {
            try
            {
                // Classic controls use left-click movement. Never intercept a drag selection,
                // placement tool, UI click, or enemy click as a sailing order.
                bool classicMove = ConfigSettings.Settings_SH1RTSControls && mouseState == 3 && !selecting && !established && (underCursor == null || underCursor.Length == 0);
                if ((rightDown || classicMove) && x >= 0 && y >= 0 && MainControls.instance != null &&
                    MainControls.instance.CurrentAction == 0 && !MainControls.instance.overGUI && GameMap.instance != null)
                {
                    float mx = 0, my = 0;
                    MainControls.instance.getMouseMapTilePosition(ref mx, ref my);
                    GameMapTile tile = GameMap.instance.getMapTile((int)mx, (int)my);
                    if (tile != null)
                    {
                        bool allShips;
                        bool queued;
                        lock (controller.EngineLock) queued = controller.QueueSelectedSail(tile.gameMapX, tile.gameMapY, out allShips);
                        if (queued)
                        {
                            AcceptedMouseOrders++;
                            if (allShips) { rightDown = false; rightUp = false; mouseState = 0; }
                        }
                    }
                }
            }
            catch (Exception ex) { NavalLog.Once("input-error", "ship mouse input failed: " + ex, true); }
            selectionOriginal(mouseState, rightDown, rightUp, selected, selecting, established, underCursor, x, y, top, screen);
        }
        private string GetActionText(FatControler self, EngineInterface.PlayState state, bool islamic)
        {
            try
            {
                if (state != null && controller.TryReadShipStatus(state.in_chimp, out string status)) return status;
            }
            catch (Exception ex) { NavalLog.Once("status-error", ex.Message, true); }
            return textOriginal(self, state, islamic);
        }
        public void Dispose() { textHook?.Dispose(); selectionHook?.Dispose(); }
    }

    internal sealed unsafe partial class ShipController
    {
        internal bool TryReadShipStatus(int id, out string status)
        {
            status = null;
            lock (engineLock)
            {
                GameUnit* unit = NativeUnit.Alive(id);
                if (!TryGetShip(unit, out ShipRecord ship)) return false;
                status = ship.HasOrder ? "Sailing" : "At anchor";
                return true;
            }
        }
        internal bool QueueSelectedSail(int x, int y, out bool allShips)
        {
            allShips = true;
            if (GameNetworkAPI.IsMultiplayerGame()) { allShips = false; return false; }
            int owner = GamePlayerManagerAPI.Instance.GetLocalPlayerId(), count = 0;
            foreach (var selected in GamePlayerManagerAPI.Instance.GetSelectedChimps())
            {
                GameUnit* unit = NativeUnit.Alive(selected.UnitId);
                if (!TryGetShip(unit, out ShipRecord ship) || NativeUnit.Owner(unit) != owner) { allShips = false; continue; }
                if (commands.Count >= 128) break;
                commands.Enqueue(new ShipCommand { Kind = ShipCommandKind.Sail, GlobalId = ship.GlobalId, Owner = owner, X = x, Y = y, Session = session });
                count++;
            }
            if (count > 0) NavalLog.Info($"mouse sail: {count} owned ship(s) -> {x},{y}; allShips={allShips}");
            return count > 0;
        }
    }
}
