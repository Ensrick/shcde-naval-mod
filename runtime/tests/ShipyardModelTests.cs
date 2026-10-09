using System;
using System.IO;
using ByzantineNaval;

internal static class ShipyardModelTests
{
    private sealed class Wallet : IShipyardWallet
    {
        internal int Gold = 500, Charges, Refunds;
        internal bool RefuseRefund;
        public bool TryCharge(int owner, int gold)
        {
            if (owner != 1 && owner != 2 || Gold < gold) return false;
            Gold -= gold; Charges++; return true;
        }
        public bool TryRefund(int owner, int gold)
        {
            if (RefuseRefund || owner != 1 && owner != 2) return false;
            Gold += gold; Refunds++; return true;
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        var book = new ShipyardBook();
        var wallet = new Wallet();
        check(book.Register(42, 1, 10, 20, 0, 13, 9), "Could not register shipyard");
        check(!book.Register(42, 1, 10, 20, 0, 13, 9), "Recycled global ID registered twice");
        check(!book.Register(43, 1, 10, 20, 4, 13, 9), "Invalid orientation registered");
        check(!book.Queue(42, 2, "cog", 100, wallet), "Foreign owner ordered a ship");
        check(!book.Queue(42, 1, "unknown", 100, wallet), "Unknown ship ordered");
        check(book.Queue(42, 1, "cog", 100, wallet) && wallet.Gold == 400 && wallet.Charges == 1,
            "First order did not debit exactly once");
        check(!book.Queue(42, 1, "cog", 100, wallet) && wallet.Gold == 400 && wallet.Charges == 1,
            "Repeated click debited a pending order");
        int spawns = 0;
        check(!book.Advance(42, (_, _) => false, (_, _, _, _) => { spawns++; return true; }) && spawns == 0,
            "Blocked berth spawned a ship");

        // Save/load is a payment boundary: the wallet was already debited.
        byte[] saved = book.Save();
        var loaded = new ShipyardBook(); loaded.Load(saved);
        check(loaded.TryGet(42, out ShipyardRecord restored) && restored.PendingKind == "cog" &&
            restored.PendingGold == 100 && wallet.Gold == 400, "Paid order did not survive save/load");
        check(!loaded.Advance(42, (_, _) => true, (_, _, _, _) => { spawns++; return false; }) &&
            restored.PendingKind == "cog" && wallet.Charges == 1, "Failed spawn lost or repaid order");
        check(loaded.Advance(42, (_, _) => true, (_, kind, x, y) => {
            spawns++; return kind == "cog" && x == 13 && y == 9;
        }) && spawns == 2, "Clear berth did not complete saved order once");
        check(!loaded.Advance(42, (_, _) => true, (_, _, _, _) => { spawns++; return true; }) &&
            spawns == 2 && wallet.Charges == 1, "Completed order spawned twice");
        check(loaded.Remove(42, wallet) && wallet.Refunds == 0, "Completed order refunded on demolition");

        check(loaded.Register(44, 1, 30, 40, 2, 33, 51), "Second dock registration failed");
        check(loaded.Queue(44, 1, "dromon", 150, wallet) && wallet.Gold == 250,
            "Second dock payment failed");
        wallet.RefuseRefund = true;
        check(!loaded.Remove(44, wallet) && loaded.TryGet(44, out restored) &&
            restored.PendingKind == "dromon", "Failed refund destroyed paid order");
        wallet.RefuseRefund = false;
        check(loaded.Transfer(44, 2, wallet) && wallet.Gold == 400 && wallet.Refunds == 1 &&
            restored.Owner == 2 && restored.PendingKind == null, "Capture did not refund original owner once");
        check(!loaded.Queue(44, 1, "dhow", 100, wallet) &&
            loaded.Queue(44, 2, "dhow", 100, wallet) && wallet.Gold == 300,
            "Capture retained old recruitment rights");
        check(loaded.Cancel(44, wallet) && loaded.Cancel(44, wallet) && wallet.Gold == 400 &&
            wallet.Refunds == 2, "Cancellation refunded more than once");

        byte[] corrupt = (byte[])loaded.Save().Clone();
        corrupt[0] ^= 0x7f;
        bool rejected = false;
        try { loaded.Load(corrupt); } catch (InvalidDataException) { rejected = true; }
        check(rejected && loaded.TryGet(44, out restored) && restored.Owner == 2,
            "Malformed save partially replaced live shipyard ledger");
    }
}
