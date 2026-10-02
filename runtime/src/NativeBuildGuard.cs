using SHCDESE.Interop;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace ByzantineNaval
{
    internal static class NativeBuildGuard
    {
        internal const string SupportedSha256 = "FBCB93195FC7EFCA9BDAC5204852EFDD76F9818F59A6711750D77C9CEF2831E2";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetModuleFileName(IntPtr module, StringBuilder path, int capacity);

        internal static bool Verify(IntPtr module)
        {
            try
            {
                var path = new StringBuilder(32768);
                uint length = GetModuleFileName(module, path, path.Capacity);
                if (module == IntPtr.Zero || length == 0 || length >= path.Capacity)
                    throw new InvalidOperationException("Cannot identify the loaded native library.");
                string digest;
                using (var stream = File.OpenRead(path.ToString()))
                using (var hash = SHA256.Create())
                    digest = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
                if (digest != SupportedSha256)
                    throw new InvalidOperationException("Unverified CrusaderDE.dll SHA-256 " + digest);
                if (Marshal.SizeOf(typeof(GameUnit)) != 0x490 ||
                    Marshal.OffsetOf(typeof(GameUnit), nameof(GameUnit.r_CurrentTilePositionX)).ToInt32() != 0xC0 ||
                    Marshal.OffsetOf(typeof(GameUnit), nameof(GameUnit.r_PathPlanStateBitFlags)).ToInt32() != 0xF2 ||
                    Marshal.OffsetOf(typeof(GameUnit), nameof(GameUnit.r_AIState)).ToInt32() != 0x2BC)
                    throw new InvalidOperationException("Script Extender unit layout does not match the audited offsets.");
                NavalLog.Info("native compatibility verified: " + digest + "; unit layout 0x490");
                return true;
            }
            catch (Exception ex)
            {
                NavalLog.Error("Ship hooks disabled before native writes: " + ex.Message);
                return false;
            }
        }
    }
}
