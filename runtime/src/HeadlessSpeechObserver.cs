using System;
using System.Linq;
using System.Reflection;
using MonoMod.RuntimeDetour;

namespace ByzantineNaval
{
    // Test-only observation of the installed speech owner's managed entry. Never double-hook
    // its native prologue, replace audio, suppress refusal or manufacture an acknowledgment.
    internal sealed class HeadlessSpeechObserver : IDisposable
    {
        private delegate void Speech(object self, IntPtr manager, int type, int category, int target);
        private readonly Hook hook;
        private readonly Speech original;
        private readonly ShipController controller;
        internal int Accepted, Refused;
        internal HeadlessSpeechObserver(ShipController ships)
        {
            controller = ships;
            Type owner = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ByzantinePreview.HopliteAudioRuntime", false)).FirstOrDefault(t => t != null)
                ?? throw new InvalidOperationException("Installed speech observer target missing");
            hook = new Hook(owner.GetMethod("GenerateSpeech", BindingFlags.NonPublic | BindingFlags.Instance), (Speech)Observe);
            original = hook.GenerateTrampoline<Speech>();
        }
        private void Observe(object self, IntPtr manager, int type, int category, int target)
        {
            if (type == ShipCatalog.CarrierChimp && controller.HasOnlyOwnedShipsSelected())
            {
                if (category == 6 || category == 10) Accepted++;
                if (category == 9) Refused++;
                NavalLog.Info($"NATIVE_TEST SPEECH type={type} category={category} target={target}");
            }
            original(self, manager, type, category, target);
        }
        public void Dispose() => hook.Dispose();
    }
}
