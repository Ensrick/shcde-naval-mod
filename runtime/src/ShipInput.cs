using System;
using System.Reflection;
using MonoMod.RuntimeDetour;
using SHCDESE.API;
using SHCDESE.Interop;

namespace ByzantineNaval
{
    // Status label only. The native input and command pipeline owns movement.
    internal sealed class ShipInput : IDisposable
    {
        private delegate string ActionText(FatControler self, EngineInterface.PlayState state, bool islamic);
        private readonly ShipController controller;
        private readonly Hook textHook;
        private readonly ActionText textOriginal;
        internal ShipInput(ShipController ships)
        {
            controller = ships;
            textHook = new Hook(typeof(FatControler).GetMethod("getChimpActionText"), (ActionText)GetActionText);
            textOriginal = textHook.GenerateTrampoline<ActionText>();
            NavalLog.Info("hook installed: tagged ship status text (native input is untouched)");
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
        public void Dispose() { textHook?.Dispose(); }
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
    }
}
