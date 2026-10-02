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
    // Pinned FBCB9319 DLL: 0x198780 returns the number of missing siege engineers.
    // Used by native selection speech, cursor logic and crew-assignment orders. Ships
    // have their own movement controller; they must not ask for or accept engineers.
    // No fake crew IDs/counts and no change to ordinary siege units.
    internal sealed unsafe class ShipCrewRequirement : IDisposable
    {
        private const int Rva = 0x198780;
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int MissingCrew(IntPtr manager, int unitId);
        private readonly ShipController controller;
        private readonly DetourHandle<MissingCrew> handle = new DetourHandle<MissingCrew>();
        private readonly HookTransaction transaction;
        private readonly ScanRegion region;
        private readonly MissingCrew callback, query;
        private readonly IntPtr manager;
        internal ShipCrewRequirement(ShipController ships, IntPtr imageBase)
        {
            controller = ships;
            byte[] expected = { 0x48,0x63,0xc2,0x48,0x69,0xd0,0x90,0x04,0x00,0x00,0x4c,0x8d,0x0c,0x0a,0x41,0x0f };
            var actual = new byte[expected.Length];
            IntPtr site = IntPtr.Add(imageBase, Rva);
            Marshal.Copy(site, actual, 0, actual.Length);
            if (!actual.SequenceEqual(expected)) throw new InvalidOperationException("Crew query bytes differ at 0x198780; refusing conflicting hook.");
            manager = IntPtr.Add(imageBase, 0x67E8400);
            callback = GetMissing;
            region = ScanRegion.FromModule(imageBase, "CrusaderDE.dll (naval crew query)");
            transaction = new HookTransaction(region, null, new HookTransactionOptions {
                FailureMode = TransactionFailureMode.RollbackAndThrow,
                Backend = new NativeDetourBackend(new NativeDetourOptions { SuspendThreadsDuringPatch = false }), OwnsHooks = true });
            transaction.AddDetour(handle, HookTarget.FromRva(Rva), callback);
            CommitResult result = transaction.Commit();
            if (!result.IsCompleteSuccess || !handle.IsInstalled) throw new InvalidOperationException("Crew query hook failed: " + result);
            query = (MissingCrew)Marshal.GetDelegateForFunctionPointer(site, typeof(MissingCrew));
            NavalLog.Info("hook installed: native missing-engineer query 0x198780, exact tagged ships only");
        }
        private int GetMissing(IntPtr sourceManager, int unitId)
        {
            try
            {
                GameUnit* unit = NativeUnit.Alive(unitId);
                if (sourceManager == manager && unit != null && NativeUnit.IsCarrier(unit) &&
                    (IntPtr)unit == IntPtr.Add(manager, 0x65C + unitId * 0x490) &&
                    controller.Registry.IsShip(NativeUnit.Global(unit)) && !GameNetworkAPI.IsMultiplayerGame()) return 0;
            }
            catch (Exception ex) { NavalLog.Once("crew-query", ex.Message, true); }
            return handle.Original(sourceManager, unitId);
        }
        internal int ReadNativeRequired(int id) => query(manager, id);
        public void Dispose() { transaction?.Dispose(); region?.Dispose(); }
    }
}
