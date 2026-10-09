using System;
using System.Collections.Generic;
using System.IO;

namespace ByzantineNaval
{
    /// <summary>One atomic payment boundary supplied by the simulation thread.</summary>
    internal interface IShipyardWallet
    {
        bool TryCharge(int owner, int gold);
        bool TryRefund(int owner, int gold);
    }

    internal sealed class ShipyardRecord
    {
        internal int Global, Owner, X, Y, Direction, BerthX, BerthY;
        internal string PendingKind;
        internal int PendingGold;
        internal bool Completing; // transient; never saved
    }

    /// <summary>
    /// A separate, one-slot, paid production ledger. Native building IDs can
    /// be recycled, so every operation uses the stable building global ID.
    /// The runtime must validate the live building and current owner before
    /// invoking an operation. No native troop recruitment is involved.
    /// </summary>
    internal sealed class ShipyardBook
    {
        private const int Magic = 0x59504853; // SHPY
        private readonly Dictionary<int, ShipyardRecord> docks = new Dictionary<int, ShipyardRecord>();
        internal IEnumerable<ShipyardRecord> Docks => docks.Values;

        internal bool TryGet(int global, out ShipyardRecord dock) => docks.TryGetValue(global, out dock);

        internal bool Register(int global, int owner, int x, int y, int direction, int berthX, int berthY)
        {
            if (global <= 0 || owner < 1 || owner > 8 || direction < 0 || direction > 3 ||
                x < 0 || y < 0 || berthX < 0 || berthY < 0 || docks.ContainsKey(global) || docks.Count >= 256)
                return false;
            docks.Add(global, new ShipyardRecord { Global = global, Owner = owner, X = x, Y = y,
                Direction = direction, BerthX = berthX, BerthY = berthY });
            return true;
        }

        internal bool Queue(int global, int owner, string kind, int gold, IShipyardWallet wallet)
        {
            if (!docks.TryGetValue(global, out ShipyardRecord dock) || dock.Owner != owner ||
                dock.PendingKind != null || dock.Completing || !KnownKind(kind) || gold <= 0 ||
                gold > 100000 || wallet == null) return false;
            if (!wallet.TryCharge(owner, gold)) return false;
            dock.PendingKind = kind;
            dock.PendingGold = gold;
            return true;
        }

        /// <summary>
        /// Retain the paid order while the full berth or spawn is blocked.
        /// The spawn delegate must roll back a created native unit if tagging
        /// fails before returning false; otherwise a retry could duplicate it.
        /// </summary>
        internal bool Advance(int global, Func<int, int, bool> fullBerthClear,
            Func<int, string, int, int, bool> spawn)
        {
            if (!docks.TryGetValue(global, out ShipyardRecord dock) || dock.PendingKind == null ||
                dock.Completing || fullBerthClear == null || spawn == null) return false;
            if (!fullBerthClear(dock.BerthX, dock.BerthY)) return false;
            dock.Completing = true;
            try
            {
                if (!spawn(dock.Owner, dock.PendingKind, dock.BerthX, dock.BerthY)) return false;
                dock.PendingKind = null;
                dock.PendingGold = 0;
                return true;
            }
            finally { dock.Completing = false; }
        }

        /// <summary>Cancel one order and refund it once. A failed refund retains it.</summary>
        internal bool Cancel(int global, IShipyardWallet wallet)
        {
            if (!docks.TryGetValue(global, out ShipyardRecord dock) || dock.Completing || wallet == null) return false;
            if (dock.PendingKind == null) return true;
            if (!wallet.TryRefund(dock.Owner, dock.PendingGold)) return false;
            dock.PendingKind = null;
            dock.PendingGold = 0;
            return true;
        }

        internal bool Remove(int global, IShipyardWallet wallet)
        {
            if (!docks.ContainsKey(global) || !Cancel(global, wallet)) return false;
            return docks.Remove(global);
        }

        internal bool Transfer(int global, int newOwner, IShipyardWallet wallet)
        {
            if (newOwner < 1 || newOwner > 8 || !docks.TryGetValue(global, out ShipyardRecord dock) ||
                !Cancel(global, wallet)) return false;
            dock.Owner = newOwner;
            return true;
        }

        internal byte[] Save()
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Magic); writer.Write(1); writer.Write(docks.Count);
                var sorted = new List<int>(docks.Keys); sorted.Sort();
                foreach (int global in sorted)
                {
                    ShipyardRecord d = docks[global];
                    foreach (int value in new[] { d.Global, d.Owner, d.X, d.Y, d.Direction,
                        d.BerthX, d.BerthY, d.PendingGold }) writer.Write(value);
                    writer.Write(d.PendingKind ?? "");
                }
                return stream.ToArray();
            }
        }

        internal void Load(byte[] bytes)
        {
            if (bytes == null || bytes.Length > 32768) throw new InvalidDataException("Invalid shipyard data length");
            var loaded = new Dictionary<int, ShipyardRecord>();
            using (var stream = new MemoryStream(bytes, false))
            using (var reader = new BinaryReader(stream))
            {
                if (reader.ReadInt32() != Magic || reader.ReadInt32() != 1)
                    throw new InvalidDataException("Unknown shipyard data");
                int count = reader.ReadInt32();
                if (count < 0 || count > 256) throw new InvalidDataException("Invalid shipyard count");
                for (int i = 0; i < count; i++)
                {
                    var d = new ShipyardRecord { Global = reader.ReadInt32(), Owner = reader.ReadInt32(),
                        X = reader.ReadInt32(), Y = reader.ReadInt32(), Direction = reader.ReadInt32(),
                        BerthX = reader.ReadInt32(), BerthY = reader.ReadInt32(), PendingGold = reader.ReadInt32() };
                    string kind = reader.ReadString();
                    d.PendingKind = kind.Length == 0 ? null : kind;
                    if (d.Global <= 0 || d.Owner < 1 || d.Owner > 8 || d.X < 0 || d.Y < 0 ||
                        d.Direction < 0 || d.Direction > 3 || d.BerthX < 0 || d.BerthY < 0 ||
                        (d.PendingKind == null ? d.PendingGold != 0 :
                            !KnownKind(d.PendingKind) || d.PendingGold <= 0 || d.PendingGold > 100000) ||
                        loaded.ContainsKey(d.Global)) throw new InvalidDataException("Invalid shipyard record");
                    loaded.Add(d.Global, d);
                }
                if (stream.Position != stream.Length) throw new InvalidDataException("Trailing shipyard data");
            }
            docks.Clear(); foreach (var row in loaded) docks.Add(row.Key, row.Value);
        }

        internal void Clear() => docks.Clear();
        private static bool KnownKind(string key) => key == "dromon" || key == "dhow" || key == "cog";
    }
}
