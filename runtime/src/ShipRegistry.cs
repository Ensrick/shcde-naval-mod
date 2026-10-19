using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ByzantineNaval
{
    /// <summary>A troop that was ordered onto a ship and is walking to the shore next to it.</summary>
    internal struct PendingBoarder
    {
        internal int GlobalId;
        internal int DeadlineTick;
    }

    /// <summary>Everything the plugin knows about one ship, keyed by the carrier's global unit ID.</summary>
    internal sealed class ShipRecord
    {
        internal int GlobalId;
        internal ShipKind Kind;
        internal readonly List<int> Passengers = new List<int>();
        internal readonly List<PendingBoarder> Pending = new List<PendingBoarder>();
        // Live sailing order, restored from the native saved path. Optional unload metadata
        // is persisted in our payload.
        internal bool HasOrder;
        internal int TargetX, TargetY;
        internal bool UnloadOnArrival;
        internal int UnloadX, UnloadY;
        internal int LastParkX = -1, LastParkY = -1;
        internal bool StuckLogged;
        // The last global order counter that produced a plan, for the log.
        internal int OrderSerial;
        internal MovementProgress Progress = new MovementProgress();
        internal int LastDiagnosticTick;
        internal int NativeReplans;
        internal bool HullWaiting;
        internal int HullWaitStart, HullRetryTick;
    }

    /// <summary>
    /// Ships and their passengers by global unit ID (native unit slots are recycled; the global ID is
    /// the only stable identity, as ByzantineUnits' UnitIdentities). Saved through ModSaveDataAPI:
    /// "NAVL", version 1, count, then per ship (global ID, kind key, unload flag + tile, passenger
    /// count, passenger global IDs). Routes/waypoints are saved natively; pending boarders are not.
    /// </summary>
    internal sealed class ShipRegistry
    {
        private const int Magic = 0x4C56414E; // NAVL
        private const int Version = 1;
        private const int MaxShips = 10000;
        private const int MaxPassengers = 1000;
        private readonly object gate = new object();
        private Dictionary<int, ShipRecord> ships = new Dictionary<int, ShipRecord>();
        private Dictionary<int, int> passengerShip = new Dictionary<int, int>();

        internal object Gate => gate;

        internal int Count { get { lock (gate) return ships.Count; } }

        internal bool TryGet(int globalId, out ShipRecord ship)
        {
            ship = null;
            if (globalId <= 0) return false;
            lock (gate) return ships.TryGetValue(globalId, out ship);
        }

        internal bool IsShip(int globalId) { lock (gate) return globalId > 0 && ships.ContainsKey(globalId); }

        internal bool IsPassenger(int globalId, out int shipGlobalId)
        {
            lock (gate) return passengerShip.TryGetValue(globalId, out shipGlobalId);
        }

        internal ShipRecord Add(int globalId, ShipKind kind)
        {
            if (globalId <= 0) throw new ArgumentOutOfRangeException(nameof(globalId));
            if (kind == null) throw new ArgumentNullException(nameof(kind));
            lock (gate)
            {
                if (passengerShip.ContainsKey(globalId)) return null;
                if (ships.TryGetValue(globalId, out ShipRecord existing)) return existing;
                var ship = new ShipRecord { GlobalId = globalId, Kind = kind };
                ships.Add(globalId, ship);
                return ship;
            }
        }

        internal bool Remove(int globalId)
        {
            lock (gate)
            {
                if (!ships.TryGetValue(globalId, out ShipRecord ship)) return false;
                foreach (int passenger in ship.Passengers) passengerShip.Remove(passenger);
                return ships.Remove(globalId);
            }
        }

        internal bool AddPassenger(ShipRecord ship, int globalId)
        {
            lock (gate)
            {
                if (!OwnsRecord(ship) || globalId <= 0 || ships.ContainsKey(globalId) ||
                    passengerShip.ContainsKey(globalId) || ship.Passengers.Contains(globalId)) return false;
                ship.Passengers.Add(globalId);
                passengerShip[globalId] = ship.GlobalId;
                return true;
            }
        }

        internal bool RemovePassenger(ShipRecord ship, int globalId)
        {
            lock (gate)
            {
                if (!OwnsRecord(ship) || !passengerShip.TryGetValue(globalId, out int owner) ||
                    owner != ship.GlobalId || !ship.Passengers.Contains(globalId)) return false;
                ship.Passengers.Remove(globalId);
                passengerShip.Remove(globalId);
                return true;
            }
        }

        // Call only while holding gate: record identity must match this registry generation.
        private bool OwnsRecord(ShipRecord ship) => ship != null &&
            ships.TryGetValue(ship.GlobalId, out ShipRecord current) && ReferenceEquals(current, ship);

        internal List<ShipRecord> Snapshot()
        {
            lock (gate) return ships.Values.OrderBy(s => s.GlobalId).ToList();
        }

        internal void Clear()
        {
            lock (gate) { ships.Clear(); passengerShip.Clear(); }
        }

        internal string Summary()
        {
            lock (gate)
            {
                if (ships.Count == 0) return "none";
                return string.Join(", ", ships.Values.OrderBy(s => s.GlobalId)
                    .Select(s => $"{s.Kind.Key}#{s.GlobalId}({s.Passengers.Count})"));
            }
        }

        /// <summary>Always a full payload, even with no ships, so a save overwrites stale data.</summary>
        internal byte[] Save()
        {
            lock (gate)
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Magic);
                writer.Write(Version);
                writer.Write(ships.Count);
                foreach (ShipRecord ship in ships.Values.OrderBy(s => s.GlobalId))
                {
                    writer.Write(ship.GlobalId);
                    WriteText(writer, ship.Kind.Key);
                    writer.Write((byte)(ship.UnloadOnArrival ? 1 : 0));
                    writer.Write((short)ship.UnloadX);
                    writer.Write((short)ship.UnloadY);
                    writer.Write(ship.Passengers.Count);
                    foreach (int passenger in ship.Passengers) writer.Write(passenger);
                }
                writer.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>
        /// Validate the whole payload before replacing the live registry; throws InvalidDataException
        /// and leaves the registry unchanged on any problem (the caller fails closed).
        /// </summary>
        internal void Load(byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            var loadedShips = new Dictionary<int, ShipRecord>();
            var loadedPassengers = new Dictionary<int, int>();
            using (var stream = new MemoryStream(bytes, false))
            using (var reader = new BinaryReader(stream))
            {
                try
                {
                    if (reader.ReadInt32() != Magic) throw new InvalidDataException("Not Byzantine naval ship data.");
                    int version = reader.ReadInt32();
                    if (version != Version) throw new InvalidDataException($"Unsupported ship data version {version}.");
                    int count = reader.ReadInt32();
                    if (count < 0 || count > MaxShips) throw new InvalidDataException($"Invalid ship count {count}.");
                    for (int i = 0; i < count; i++)
                    {
                        int global = reader.ReadInt32();
                        string key = ReadText(reader);
                        bool unload = reader.ReadByte() != 0;
                        int unloadX = reader.ReadInt16();
                        int unloadY = reader.ReadInt16();
                        int passengers = reader.ReadInt32();
                        if (global <= 0) throw new InvalidDataException($"Invalid ship global ID {global}.");
                        if (!ShipCatalog.TryFind(key, out ShipKind kind)) throw new InvalidDataException($"Unknown ship kind '{key}'.");
                        if (loadedShips.ContainsKey(global) || loadedPassengers.ContainsKey(global))
                            throw new InvalidDataException($"Ship {global} appears twice or is also a passenger.");
                        if (passengers < 0 || passengers > MaxPassengers) throw new InvalidDataException($"Invalid passenger count {passengers}.");
                        var ship = new ShipRecord { GlobalId = global, Kind = kind, UnloadOnArrival = unload, UnloadX = unloadX, UnloadY = unloadY };
                        for (int p = 0; p < passengers; p++)
                        {
                            int passenger = reader.ReadInt32();
                            if (passenger <= 0) throw new InvalidDataException($"Invalid passenger global ID {passenger}.");
                            if (passenger == global || loadedPassengers.ContainsKey(passenger) || loadedShips.ContainsKey(passenger))
                                throw new InvalidDataException($"Passenger {passenger} appears twice.");
                            ship.Passengers.Add(passenger);
                            loadedPassengers[passenger] = global;
                        }
                        loadedShips.Add(global, ship);
                    }
                    if (stream.Position != stream.Length) throw new InvalidDataException("Trailing ship data.");
                }
                catch (EndOfStreamException ex)
                {
                    throw new InvalidDataException("Truncated ship data.", ex);
                }
            }
            lock (gate) { ships = loadedShips; passengerShip = loadedPassengers; }
        }

        private static void WriteText(BinaryWriter writer, string text)
        {
            byte[] data = Encoding.ASCII.GetBytes(text);
            if (data.Length > 32) throw new InvalidOperationException("Ship kind key is too long: " + text);
            writer.Write((byte)data.Length);
            writer.Write(data);
        }

        private static string ReadText(BinaryReader reader)
        {
            int length = reader.ReadByte();
            if (length == 0 || length > 32) throw new InvalidDataException($"Invalid ship kind length {length}.");
            byte[] data = reader.ReadBytes(length);
            if (data.Length != length) throw new EndOfStreamException();
            foreach (byte b in data)
                if (!(b >= (byte)'a' && b <= (byte)'z') && !(b >= (byte)'0' && b <= (byte)'9') && b != (byte)'_')
                    throw new InvalidDataException("Ship kind key has an invalid character.");
            return Encoding.ASCII.GetString(data);
        }
    }
}
