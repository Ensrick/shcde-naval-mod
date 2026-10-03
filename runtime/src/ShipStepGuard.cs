using System;
using System.Linq;
using System.Runtime.InteropServices;
using RedBird.Abstractions.Hooks;
using RedBird.Abstractions.Hooks.Transaction;
using RedBird.Backends.NativeX64;
using RedBird.Core.Memory;
using RedBird.X64.Hooks;
using RedBird.X64.Hooks.Transaction;
using SHCDESE.API;
using SHCDESE.Interop;

namespace ByzantineNaval
{
    internal sealed unsafe class ShipStepGuard : IDisposable
    {
        private const int Rva = 0x1855A0;
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate long Step(IntPtr manager, int unitId, int extraSteps, byte alternateMode);
        private readonly ShipController controller;
        private readonly DetourHandle<Step> handle = new DetourHandle<Step>();
        private readonly HookTransaction transaction;
        private readonly ScanRegion region;
        private readonly Step callback;
        private readonly IntPtr manager;
        internal ShipStepGuard(ShipController ships, IntPtr imageBase)
        {
            controller = ships;
            byte[] expected = { 0x48,0x89,0x5c,0x24,0x10,0x48,0x89,0x6c,0x24,0x18,0x48,0x89,0x74,0x24,0x20,0x57 };
            var actual = new byte[expected.Length];
            Marshal.Copy(IntPtr.Add(imageBase, Rva), actual, 0, actual.Length);
            if (!actual.SequenceEqual(expected)) throw new InvalidOperationException("Ship step bytes differ at 0x1855A0; refusing conflicting hook.");
            manager = IntPtr.Add(imageBase, 0x67E8400);
            callback = Guard;
            region = ScanRegion.FromModule(imageBase, "CrusaderDE.dll (naval hull clearance)");
            transaction = new HookTransaction(region, null, new HookTransactionOptions {
                FailureMode = TransactionFailureMode.RollbackAndThrow,
                Backend = new NativeDetourBackend(new NativeDetourOptions { SuspendThreadsDuringPatch = false }), OwnsHooks = true });
            transaction.AddDetour(handle, HookTarget.FromRva(Rva), callback);
            CommitResult result = transaction.Commit();
            if (!result.IsCompleteSuccess || !handle.IsInstalled) throw new InvalidOperationException("Ship step hook failed: " + result);
            NavalLog.Info("hook installed: native step 0x1855A0; 69-cell hull and swept-step clearance, tagged ships only");
        }
        private long Guard(IntPtr source, int id, int extraSteps, byte alternateMode)
        {
            GameUnit* u = NativeUnit.Alive(id);
            bool ship = source == manager && u != null && NativeUnit.IsCarrier(u) &&
                (IntPtr)u == IntPtr.Add(manager, 0x65C + id * 0x490) && controller.Registry.IsShip(NativeUnit.Global(u));
            if (ship)
            {
                try
                {
                    // Return success-without-progress while waiting, to avoid the carrier
                    // FSM treating traffic as a failed native land route and replacing it.
                    if (GameNetworkAPI.IsMultiplayerGame() || alternateMode != 0 ||
                        !controller.AllowNativeShipStep(u, id, extraSteps)) return 1;
                }
                catch (Exception ex) { NavalLog.Once("hull-guard", "Ship held after clearance error: " + ex, true); return 1; }
            }
            return handle.Original(source, id, extraSteps, alternateMode);
        }
        public void Dispose() { transaction?.Dispose(); region?.Dispose(); }
    }
}
