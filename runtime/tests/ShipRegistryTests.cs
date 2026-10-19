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
        MutatorControls(check);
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

    private static void MutatorControls(Action<bool, string> check)
    {
        // Evaluate every named control before the first assertion can abort an old-source run.
        bool[] results = {
            RefusedPassenger("add-self", 100, 0),
            RefusedPassenger("add-other-ship", 200, 0),
            RefusedPassenger("add-zero", 0, 0),
            RefusedPassenger("add-negative", -1, 0),
            RefusedPassenger("add-null-record", 400, 1),
            RefusedPassenger("add-foreign-record", 400, 2),
            RefusedPassenger("add-stale-record", 400, 3),
            RefusedPassenger("add-removed-record", 400, 4),
            RefusedPassenger("add-duplicate-passenger", 300, 0),
            RefusedShipRole(),
            RefusedRemoval("remove-wrong-record", 0),
            RefusedRemoval("remove-null-record", 1),
            RefusedRemoval("remove-foreign-record", 2),
            RefusedRemoval("remove-stale-record", 3),
            RefusedRemoval("remove-missing-forward-member", 4),
            RefusedRemoval("remove-nonmember", 5),
            ValidMutations()
        };
        foreach (bool result in results)
            check(result, "Ship registry mutator invariant or failed-operation atomicity regression");
        Console.WriteLine("PASS: registry current-record, role, positive ID, atomic refusal and valid mutation controls");
    }

    private static ShipRegistry MutationSeed(out ShipRecord first, out ShipRecord second)
    {
        var registry = new ShipRegistry();
        first = registry.Add(100, ShipCatalog.Kinds[0]);
        second = registry.Add(200, ShipCatalog.Kinds[1]);
        if (!registry.AddPassenger(first, 300)) throw new Exception("Mutation control could not seed passenger");
        return registry;
    }

    private static bool RefusedPassenger(string name, int global, int recordMode)
    {
        var registry = MutationSeed(out ShipRecord first, out _);
        ShipRecord supplied = first;
        if (recordMode == 1) supplied = null;
        else if (recordMode == 2) supplied = new ShipRegistry().Add(100, ShipCatalog.Kinds[0]);
        else if (recordMode == 3) registry.Load(registry.Save());
        else if (recordMode == 4) registry.Remove(100);
        byte[] before = registry.Save();
        int[] oldList = supplied?.Passengers.ToArray();
        bool mapped = registry.IsPassenger(global, out int owner);
        bool seeded = registry.IsPassenger(300, out int seedOwner);
        bool refused = false;
        try { refused = !registry.AddPassenger(supplied, global); }
        catch (NullReferenceException) { } // Old null-record behavior is a failed control, not a pass.
        return MutationResult(name, refused && Equal(before, registry.Save()) &&
            SameMapping(registry, global, mapped, owner) && SameMapping(registry, 300, seeded, seedOwner) &&
            SameList(oldList, supplied?.Passengers.ToArray()));
    }

    private static bool RefusedShipRole()
    {
        var registry = MutationSeed(out ShipRecord first, out _);
        byte[] before = registry.Save();
        ShipRecord refused = registry.Add(300, ShipCatalog.Kinds[2]);
        return MutationResult("add-ship-passenger-role", refused == null && Equal(before, registry.Save()) &&
            !registry.IsShip(300) && registry.IsPassenger(300, out int owner) && owner == 100 &&
            first.Passengers.Count == 1 && first.Passengers[0] == 300);
    }

    private static bool RefusedRemoval(string name, int recordMode)
    {
        var registry = MutationSeed(out ShipRecord first, out ShipRecord second);
        ShipRecord supplied = second;
        int passenger = 300;
        if (recordMode == 1) supplied = null;
        else if (recordMode == 2)
        {
            var foreign = new ShipRegistry();
            supplied = foreign.Add(100, ShipCatalog.Kinds[0]);
            if (!foreign.AddPassenger(supplied, 300)) throw new Exception("Foreign control seed failed");
        }
        else if (recordMode == 3) { supplied = first; registry.Load(registry.Save()); }
        else if (recordMode == 4) { supplied = first; first.Passengers.Remove(300); }
        else if (recordMode == 5) { supplied = first; passenger = 999; }
        byte[] before = registry.Save();
        int[] oldList = supplied?.Passengers.ToArray();
        bool mapped = registry.IsPassenger(300, out int owner);
        bool refused = false;
        try { refused = !registry.RemovePassenger(supplied, passenger); }
        catch (NullReferenceException) { } // Old null-record behavior must fail without aborting the other controls.
        return MutationResult(name, refused && Equal(before, registry.Save()) &&
            SameMapping(registry, 300, mapped, owner) && SameList(oldList, supplied?.Passengers.ToArray()));
    }

    private static bool ValidMutations()
    {
        var registry = MutationSeed(out ShipRecord first, out _);
        byte[] before = registry.Save();
        bool sameShip = ReferenceEquals(first, registry.Add(100, ShipCatalog.Kinds[0]));
        bool removed = registry.RemovePassenger(first, 300);
        bool cleared = !registry.IsPassenger(300, out _) && first.Passengers.Count == 0;
        byte[] unboarded = registry.Save();
        bool repeated = !registry.RemovePassenger(first, 300) && Equal(unboarded, registry.Save());
        bool boarded = registry.AddPassenger(first, 300) && Equal(before, registry.Save());
        var loaded = new ShipRegistry(); loaded.Load(registry.Save());
        return MutationResult("valid-mutation-roundtrip", sameShip && removed && cleared && repeated && boarded &&
            Equal(before, loaded.Save()) && loaded.IsPassenger(300, out int owner) && owner == 100);
    }

    private static bool SameMapping(ShipRegistry registry, int global, bool exists, int owner) =>
        registry.IsPassenger(global, out int current) == exists && (!exists || current == owner);

    private static bool SameList(int[] left, int[] right)
    {
        if (left == null || right == null) return left == right;
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++) if (left[i] != right[i]) return false;
        return true;
    }

    private static bool MutationResult(string name, bool passed)
    {
        Console.WriteLine($"MUTATOR_CASE name={name} guarded={passed}");
        return passed;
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
