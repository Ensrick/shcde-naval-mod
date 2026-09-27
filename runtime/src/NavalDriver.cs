using System;
using UnityEngine;

namespace ByzantineNaval
{
    /// <summary>
    /// Calls the per-frame Unity-thread work (editor tab, sprite refresh) from a hidden GameObject
    /// that survives scene loads; the game destroys the plugin's own object during startup
    /// (ByzantineUnits' UnitsDriver pattern).
    /// </summary>
    public sealed class NavalDriver : MonoBehaviour
    {
        private static Action tick;
        private static GameObject host;

        internal static void Run(Action perFrame)
        {
            tick = perFrame;
            if (host != null) return;
            host = new GameObject("ByzantineNaval.Driver") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            host.AddComponent<NavalDriver>();
        }

        private void Update() => tick?.Invoke();
    }
}
