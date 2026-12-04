using System;
using System.Linq;
using System.Reflection;
using MonoMod.RuntimeDetour;

namespace ByzantineNaval
{
    // Test-only observation of native unit speech for the movement fixture. Never double-hook a
    // native prologue, replace audio, suppress refusal or manufacture an acknowledgment.
    // 0.2.9.4: APIShared is the single speech hook owner when it provides UnitVoiceEvents, and
    // ByzantinePreview then installs no 0x3BC0 detour (its APIShared voice route), so the old hook on
    // Preview's managed GenerateSpeech never ran. The observer now registers a Post-only
    // UnitVoiceEvents callback; the Preview hook is only the fallback when that is unavailable.
    internal sealed class HeadlessSpeechObserver : IDisposable
    {
        private delegate void Speech(object self, IntPtr manager, int type, int category, int target);
        private readonly Hook hook;
        private readonly Speech original;
        private readonly UnitVoiceObserverBinding voices;
        internal readonly SpeechLedger Ledger = new SpeechLedger();
        internal readonly string Route;

        internal HeadlessSpeechObserver(string ownerGuid)
        {
            Assembly api = PclBrokerContract.FindLoaded();
            voices = UnitVoiceObserverBinding.TryCreate(api, ownerGuid,
                (type, situation) => Ledger.Add(type, SpeechClassifier.FromSituation(situation), situation), out string voiceRefusal);
            if (voices != null)
            {
                Route = voices.Describe;
                return;
            }
            Type owner = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ByzantinePreview.HopliteAudioRuntime", false)).FirstOrDefault(t => t != null);
            MethodInfo generate = owner?.GetMethod("GenerateSpeech", BindingFlags.NonPublic | BindingFlags.Instance);
            if (generate == null)
            {
                Route = "none (UnitVoiceEvents: " + voiceRefusal + "; ByzantinePreview GenerateSpeech missing)";
                return;
            }
            hook = new Hook(generate, (Speech)Observe);
            original = hook.GenerateTrampoline<Speech>();
            Route = "ByzantinePreview GenerateSpeech fallback (UnitVoiceEvents: " + voiceRefusal + ")";
        }

        internal bool Bound => voices != null || hook != null;
        internal string State => voices != null
            ? $"available={voices.Available} diagnostic={voices.Diagnostic} posts={voices.Calls}"
            : hook != null ? "preview-hook" : "unbound";

        private void Observe(object self, IntPtr manager, int type, int category, int target)
        {
            Ledger.Add(type, SpeechClassifier.FromCategory(category), "category" + category);
            original(self, manager, type, category, target);
        }

        public void Dispose()
        {
            hook?.Dispose();
            try { voices?.SetEnabled(false); } catch { /* the registration lives until exit; disabling is best effort */ }
        }
    }
}
