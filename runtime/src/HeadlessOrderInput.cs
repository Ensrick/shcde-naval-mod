using System;
using System.Reflection;
using MonoMod.RuntimeDetour;

namespace ByzantineNaval
{
    // Test-only input at the same managed boundary used immediately before DLL_RunTick.
    // No desktop events. The native engine sees distinct press, hold and release ticks.
    internal sealed class HeadlessOrderInput : IDisposable
    {
        private delegate void BeforeTick(EditorDirector self, ref int x, ref int y);
        private readonly Hook hook;
        private readonly BeforeTick original;
        private int phase = -1, targetX, targetY;
        private bool classic, shift;
        private readonly bool originalControls = ConfigSettings.Settings_SH1RTSControls;
        internal bool Pending => phase >= 0;
        internal HeadlessOrderInput()
        {
            hook = new Hook(typeof(EditorDirector).GetMethod("preDLLCallActions", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance), (BeforeTick)Inject);
            original = hook.GenerateTrampoline<BeforeTick>();
        }
        internal void Click(int x, int y, bool oldControls = false, bool queue = false)
        {
            if (Pending) throw new InvalidOperationException("Previous test click is still pending");
            targetX = x; targetY = y; classic = oldControls; shift = queue; phase = 0;
            ConfigSettings.Settings_SH1RTSControls = classic;
        }
        private void Inject(EditorDirector self, ref int x, ref int y)
        {
            original(self, ref x, ref y);
            if (phase < 0) return;
            x = targetX; y = targetY;
            self.shiftPressed = shift;
            int mouse = classic ? (phase == 1 ? 1 : phase == 2 ? 2 : phase == 3 ? 3 : 0) : 0;
            EngineInterface.TroopSelection(mouse, !classic && phase == 1, !classic && phase == 3,
                Array.Empty<int>(), false, false, Array.Empty<int>(), 100, 100, false, Array.Empty<int>());
            if (++phase > 6) phase = -1; // let the native command queue consume the release
        }
        public void Dispose() { hook.Dispose(); ConfigSettings.Settings_SH1RTSControls = originalControls; }
    }
}
