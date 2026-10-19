using System;
using System.IO;
using System.Text;
using ByzantineNaval;

internal static class ShipRegistryTests
{
    internal static void Run(Action<bool, string> check)
    {
        // Construct the actual version-1 save format, independently of Save().
        // Every malformed case calls the real Load() and checks atomicity.
        bool rejectedSelf = Reject("self", Payload((100, new[] { 100 })));
        bool rejectedFuture = Reject("future-ship", Payload((100, new[] { 200 }), (200, Array.Empty<int>())));
        bool rejectedEarlier = Reject("earlier-ship", Payload((200, Array.Empty<int>()), (100, new[] { 200 })));
        bool rejectedDuplicate = Reject("duplicate-passenger", Payload((100, new[] { 300 }), (200, new[] { 300 })));
        bool rejectedShipDuplicate = Reject("duplicate-ship", Payload((100, Array.Empty<int>()), (100, Array.Empty<int>())));
        check(rejectedSelf && rejectedFuture && rejectedEarlier && rejectedDuplicate && rejectedShipDuplicate,
            "Ship registry accepted a ship/passenger identity collision or replaced the prior registry on rejection");

        var normal = new ShipRegistry();
        normal.Load(Payload((200, new[] { 400 }), (100, new[] { 300 })));
        check(normal.Count == 2 && normal.TryGet(100, out ShipRecord first) && first.Passengers.Count == 1 &&
            first.Passengers[0] == 300 && normal.IsPassenger(400, out int owner) && owner == 200,
            "Distinct ship/passenger identities did not load");
        byte[] saved = normal.Save();
        if (!normal.TryGet(100, out ShipRecord moving)) throw new Exception("Missing transient-state control ship");
        moving.HasOrder = true; moving.TargetX = 17; moving.TargetY = 18;
        moving.StuckLogged = true; moving.OrderSerial = 19; moving.LastDiagnosticTick = 20;
        moving.NativeReplans = 21; moving.HullWaiting = true;
        moving.HullWaitStart = 22; moving.HullRetryTick = 23;
        moving.Pending.Add(new PendingBoarder { GlobalId = 500, DeadlineTick = 24 });
        check(Equal(saved, normal.Save()), "Transient sailing/pending state leaked into the saved registry");
        var roundtrip = new ShipRegistry(); roundtrip.Load(saved);
        check(roundtrip.TryGet(100, out ShipRecord reset) && !reset.HasOrder && reset.TargetX == 0 &&
            reset.TargetY == 0 && !reset.StuckLogged && reset.OrderSerial == 0 && reset.LastDiagnosticTick == 0 &&
            reset.NativeReplans == 0 && !reset.HullWaiting && reset.HullWaitStart == 0 && reset.HullRetryTick == 0 &&
            reset.Pending.Count == 0, "Loaded registry retained transient sailing/pending state");
        check(Equal(saved, roundtrip.Save()), "Valid registry save/load was not stable");
        check(!roundtrip.IsPassenger(100, out _) && !roundtrip.IsPassenger(200, out _),
            "A valid ship was registered as its own passenger");
        Console.WriteLine("PASS: registry self/future/earlier ship identity, duplicate rejection, atomicity and valid roundtrip");
    }

    private static bool Reject(string name, byte[] bytes)
    {
        var live = new ShipRegistry();
        live.Add(1000, ShipCatalog.Kinds[0]);
        checkSeed(live);
        byte[] before = live.Save();
        bool rejected = false;
        try { live.Load(bytes); }
        catch (InvalidDataException) { rejected = true; }
        bool unchanged = Equal(before, live.Save());
        Console.WriteLine($"REGISTRY_CASE name={name} rejected={rejected} priorRegistryUnchanged={unchanged}");
        return rejected && unchanged;
    }

    private static void checkSeed(ShipRegistry live)
    {
        if (!live.TryGet(1000, out ShipRecord seed) || !live.AddPassenger(seed, 2000))
            throw new Exception("Registry rejection control could not seed prior state");
    }

    private static byte[] Payload(params (int global, int[] passengers)[] rows)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(0x4C56414E); writer.Write(1); writer.Write(rows.Length);
            foreach (var row in rows)
            {
                writer.Write(row.global);
                byte[] kind = Encoding.ASCII.GetBytes("cog");
                writer.Write((byte)kind.Length); writer.Write(kind);
                writer.Write((byte)0); writer.Write((short)0); writer.Write((short)0);
                writer.Write(row.passengers.Length);
                foreach (int passenger in row.passengers) writer.Write(passenger);
            }
            return stream.ToArray();
        }
    }

    private static bool Equal(byte[] left, byte[] right)
    {
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++) if (left[i] != right[i]) return false;
        return true;
    }
}
