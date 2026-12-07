using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using ByzantineNaval;

// 0.2.9.4: the movement fixture's test-only observers (src/HeadlessObserverBindings.cs) against REAL
// APIShared assemblies. UnitVoiceEvents binding: every APIShared in NAVAL_APISHARED_LEGACY_DLLS and
// NAVAL_APISHARED_BROKER_DLL must resolve, and a Post built from the real types must reach the ledger
// with its requested unit type and situation. Broker observer: in the broker's own registry it counts
// exactly the queries returning to 0x195F4B, sees the final result after transforms and never changes it.
static class HeadlessObserverBindingTests
{
    const string DefaultGame = @"C:\Program Files (x86)\Steam\steamapps\common\Stronghold Crusader Definitive Edition";
    const int MoveStager = 0x195F4B;
    static int originalValue;
    static int Original(IntPtr manager, int player, int first, int second, int mode) => originalValue;
    static Action<T, Exception> Failure<T>() => (registration, error) => { };

    sealed class ProbeContext : AssemblyLoadContext
    {
        readonly string[] dirs;
        public ProbeContext(string name, string[] dirs) : base(name) { this.dirs = dirs; }
        protected override Assembly Load(AssemblyName name)
        {
            if (name.Name == "mscorlib" || name.Name == "netstandard" || name.Name.StartsWith("System", StringComparison.Ordinal))
                return null;
            foreach (string dir in dirs)
            {
                string path = Path.Combine(dir, name.Name + ".dll");
                if (File.Exists(path)) return LoadFromAssemblyPath(path);
            }
            return null;
        }
    }

    static Assembly LoadApi(string dll, string game, string label)
    {
        string[] dirs = { Path.GetDirectoryName(dll), Path.Combine(game, @"BepInEx\core"),
            Path.Combine(game, @"BepInEx\plugins\000shcdese"),
            Path.Combine(game, @"Stronghold Crusader Definitive Edition_Data\Managed") };
        return new ProbeContext(label, dirs).LoadFromAssemblyPath(Path.GetFullPath(dll));
    }

    // Sets a get-only auto-property through its compiler backing field (test construction only).
    static void SetAuto(object target, string property, object value)
    {
        FieldInfo field = target.GetType().GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(target.GetType().FullName, property);
        field.SetValue(target, value);
    }

    internal static void Run(Action<bool, string> check)
    {
        check(SpeechClassifier.FromSituation("Move") == SpeechKind.Accepted && SpeechClassifier.FromSituation("MoveDistant") == SpeechKind.Accepted,
            "Move/MoveDistant must count as acknowledgment");
        check(SpeechClassifier.FromSituation("MoveUnreachable") == SpeechKind.Refused, "MoveUnreachable must count as refusal");
        foreach (string other in new[] { "Selection", "AttackStrong", "Unknown", "CivilianComment", "null" })
            check(SpeechClassifier.FromSituation(other) == SpeechKind.Other, "non-move situation counted: " + other);
        check(SpeechClassifier.FromCategory(6) == SpeechKind.Accepted && SpeechClassifier.FromCategory(10) == SpeechKind.Accepted &&
            SpeechClassifier.FromCategory(9) == SpeechKind.Refused && SpeechClassifier.FromCategory(1) == SpeechKind.Other,
            "Preview-route category mapping changed");

        var ledger = new SpeechLedger();
        ledger.Add(3, SpeechKind.Accepted, "Move");
        long mark = ledger.Mark;
        ledger.Add(39, SpeechKind.Accepted, "Move");
        ledger.Add(39, SpeechKind.Refused, "MoveUnreachable");
        ledger.Add(3, SpeechKind.Other, "Selection");
        SpeechLedger.Counts ships = ledger.Count(mark, 39), all = ledger.Count(mark, null), before = ledger.Count(0, 3);
        check(mark == 1 && ledger.Mark == 4, "ledger sequence");
        check(ships.Accepted == 1 && ships.Refused == 1 && ships.Other == 0 && ships.Total == 2, "type window counts: " + ships);
        check(all.Total == 3 && before.Accepted == 1 && before.Other == 1, "unfiltered window counts");
        check(ledger.Histogram(mark) == "39:Move=1,39:MoveUnreachable=1,3:Selection=1", "histogram: " + ledger.Histogram(mark));
        var full = new SpeechLedger();
        for (int i = 0; i < 4100; i++) full.Add(1, SpeechKind.Other, "x");
        check(full.Mark == 4100 && full.Dropped == 4 && full.Count(0, null).Total == 4096, "ledger capacity bound");

        string game = Environment.GetEnvironmentVariable("NAVAL_GAME_DIR") ?? DefaultGame;
        var dlls = new List<string>();
        foreach (string name in new[] { "NAVAL_APISHARED_LEGACY_DLLS", "NAVAL_APISHARED_BROKER_DLL" })
            dlls.AddRange((Environment.GetEnvironmentVariable(name) ?? "").Split(';').Where(p => p.Length > 0));
        if (dlls.Count == 0) dlls.Add(Path.Combine(game, @"BepInEx\plugins\APIShared_Serp\APIShared.dll"));
        string brokerList = Environment.GetEnvironmentVariable("NAVAL_APISHARED_BROKER_DLL") ?? "";
        int n = 0;
        foreach (string dll in dlls)
        {
            Assembly api = LoadApi(dll, game, "voice-" + n++);
            string label = $"{api.GetName().Name} {api.GetName().Version}";
            CheckVoiceBinding(check, api, label);
            if (brokerList.Split(';').Contains(dll)) CheckBrokerObserver(check, api, label);
        }
        check(UnitVoiceObserverBinding.TryCreate(null, "ByzantineNaval", (t, s) => { }, out string none) == null && none == "APIShared is not loaded",
            "missing APIShared must refuse the speech observer");
    }

    static void CheckVoiceBinding(Action<bool, string> check, Assembly api, string label)
    {
        var seen = new List<(int Type, string Situation)>();
        MethodInfo registeredWith = null;
        object[] registeredArgs = null;
        UnitVoiceObserverBinding binding = UnitVoiceObserverBinding.TryCreate(api, "ByzantineNaval", (t, s) => seen.Add((t, s)), (method, args) =>
        {
            registeredWith = method; registeredArgs = args;
            args[4] = RuntimeHelpers.GetUninitializedObject(api.GetType(UnitVoiceObserverBinding.RegistrationTypeName, true));
            return true;
        }, out string reason);
        check(binding != null && reason.Length == 0, label + ": UnitVoiceEvents observer did not bind: " + reason);
        if (binding == null) return;
        check(registeredWith.Name == "TryRegister" && registeredWith.DeclaringType.FullName == UnitVoiceObserverBinding.EventsTypeName &&
            (string)registeredArgs[1] == UnitVoiceObserverBinding.RegistrationId && registeredArgs[2] == null && registeredArgs[3] is Delegate &&
            (int)registeredArgs[6] == 0, label + ": registration must be Post-only on UnitVoiceEvents.TryRegister");

        // A Post built from the real types: Context.Source.RequestedUnitType / Situation reach the ledger.
        Type postType = api.GetType(UnitVoiceObserverBinding.PostTypeName, true);
        PropertyInfo contextProperty = postType.GetProperty("Context");
        object context = RuntimeHelpers.GetUninitializedObject(contextProperty.PropertyType);
        PropertyInfo sourceProperty = contextProperty.PropertyType.GetProperty("Source");
        object source = RuntimeHelpers.GetUninitializedObject(sourceProperty.PropertyType);
        Type situation = sourceProperty.PropertyType.GetProperty("Situation").PropertyType;
        object post = RuntimeHelpers.GetUninitializedObject(postType);
        foreach ((int? type, string name) in new[] { ((int?)39, "Move"), ((int?)39, "MoveUnreachable"), ((int?)null, "Selection") })
        {
            SetAuto(source, "RequestedUnitType", type);
            SetAuto(source, "Situation", Enum.Parse(situation, name));
            SetAuto(context, "Source", source);
            SetAuto(post, "Context", context);
            binding.Callback.DynamicInvoke(post);
        }
        check(seen.SequenceEqual(new[] { (39, "Move"), (39, "MoveUnreachable"), (-1, "Selection") }),
            label + ": Post did not reach the ledger as (type, situation): " + string.Join(";", seen));
        check(binding.Calls == 3, label + ": Post call count");
        Console.WriteLine($"SPEECH-OBSERVER {label}: UnitVoiceEvents.TryRegister bound Post-only; real Post shape read (type, situation) x3");
    }

    static void CheckBrokerObserver(Action<bool, string> check, Assembly broker, string label)
    {
        PclBrokerContract.Binding binding = PclBrokerContract.Resolve(broker, out string bindReason);
        check(binding != null, label + ": broker did not bind: " + bindReason);
        if (binding == null) return;
        Type registryType = broker.GetType("APIShared.Pathfinding.PclReachabilityRegistry", true);
        Type reportType = typeof(Action<,>).MakeGenericType(binding.Registration, typeof(Exception));
        object report = typeof(HeadlessObserverBindingTests).GetMethod(nameof(Failure), BindingFlags.NonPublic | BindingFlags.Static)
            .MakeGenericMethod(binding.Registration).Invoke(null, null);
        object registry = registryType.GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null,
            new[] { typeof(Action), typeof(Action<bool>), reportType, typeof(Func<bool>) }, null)
            .Invoke(new object[] { (Action)(() => { }), (Action<bool>)(d => { }), report, (Func<bool>)(() => true) });
        MethodInfo tryObserve = registryType.GetMethod("TryObserve", BindingFlags.NonPublic | BindingFlags.Instance);
        MethodInfo tryRegister = registryType.GetMethod("TryRegister", BindingFlags.NonPublic | BindingFlags.Instance);
        MethodInfo foreign = registryType.GetMethod("HasRegisteredForeignUnrestrictedTransform", BindingFlags.NonPublic | BindingFlags.Instance);

        BrokerResultObserver observer = BrokerResultObserver.TryCreate(binding, "ByzantineNaval", MoveStager,
            args => (bool)tryObserve.Invoke(registry, args), out string reason);
        check(observer != null && reason.Length == 0, label + ": broker observer did not register: " + reason);
        if (observer == null) return;
        observer.Enable();
        check(!(bool)foreign.Invoke(registry, new object[] { "Pathfinding" }), label + ": the AllQueries observer counted as an unrestricted transform");
        // 0.2.9.5: the cursor-flag observer (0x8F1C4) registers beside it under its own id.
        check(BrokerResultObserver.IdFor(MoveStager) == "naval-test-195f4b-observer" &&
            BrokerResultObserver.IdFor(0x8F1C4) == "naval-test-8f1c4-observer", label + ": per-site observer ids");
        BrokerResultObserver cursorObserver = BrokerResultObserver.TryCreate(binding, "ByzantineNaval", 0x8F1C4,
            args => (bool)tryObserve.Invoke(registry, args), out string cursorReason);
        check(cursorObserver != null && cursorReason.Length == 0, label + ": 0x8F1C4 observer did not register beside 0x195F4B: " + cursorReason);
        cursorObserver?.Enable();
        BrokerResultObserver trail = BrokerResultObserver.TryCreate(binding, "ByzantineNaval", BrokerResultObserver.AnyRva,
            args => (bool)tryObserve.Invoke(registry, args), out string trailReason);
        check(trail != null && trailReason.Length == 0 && BrokerResultObserver.IdFor(BrokerResultObserver.AnyRva) == "naval-test-any-observer",
            label + ": all-sites trail observer did not register: " + trailReason);
        trail?.Enable();
        BrokerResultObserver census = BrokerResultObserver.TryCreate(binding, "ByzantineNaval", BrokerResultObserver.ScopeCensus,
            args => (bool)tryObserve.Invoke(registry, args), out string censusReason);
        check(census != null && censusReason.Length == 0 && BrokerResultObserver.IdFor(BrokerResultObserver.ScopeCensus) == "naval-test-scope-census",
            label + ": scope census observer did not register: " + censusReason);
        census?.Enable();

        // A transform that answers 1 on the ship order, like Naval's callee registration, so the observer
        // must report the FINAL result rather than the original.
        bool answer = false;
        Delegate transform = PclBrokerContract.CreateTransform(binding, new PclTransformAdapter(() => answer ? 1 : (int?)null));
        object scope = Enum.Parse(binding.Scope, "AllQueries");
        object[] reg = { "TestTransform", "t", 0, scope, transform, null, null };
        check((bool)tryRegister.Invoke(registry, reg), label + ": test transform refused");
        binding.SetEnabled.Invoke(reg[5], new object[] { true });

        MethodInfo invoke = registryType.GetMethod("Invoke", BindingFlags.NonPublic | BindingFlags.Instance);
        Delegate original = Delegate.CreateDelegate(broker.GetType("APIShared.Pathfinding.PclReachabilityNative+NativeCall", true),
            typeof(HeadlessObserverBindingTests).GetMethod(nameof(Original), BindingFlags.NonPublic | BindingFlags.Static));
        int Query(int rva, int orig, bool yes) { originalValue = orig; answer = yes; return (int)invoke.Invoke(registry, new object[] { IntPtr.Zero, 1, 3, 5, 0, rva, original, false }); }

        check(observer.Verdict() == "NOT-REACHED", label + ": verdict before any query");
        foreach (int rva in new[] { -1, 0x8F1C4, 0x196528, 0x195F46 }) check(Query(rva, 0, true) == 1, label + ": transform result elsewhere");
        check(observer.Calls == 0, label + ": observer counted another return site");
        check(trail != null && trail.Trail == "none" && trail.Calls == 0, label + ": the trail recorded while not recording: " + trail?.Trail);
        trail?.Record(true);
        Query(0x8F1C4, 0, false); Query(0xE7EC1, 1, true);
        trail?.Record(false);
        Query(0xEA23B, 1, true);
        check(trail != null && trail.Trail == "8F1C4:0>0,E7EC1:1>1", label + ": trail must list (rva:original>final) only while recording: " + trail?.Trail);
        trail?.Record(true);
        for (int i = 0; i < BrokerResultObserver.TrailLimit + 3; i++) Query(0x8F1C4, 0, true);
        trail?.Record(false);
        check(trail != null && trail.Trail.EndsWith(",+3") && trail.Trail.Split(',').Length == BrokerResultObserver.TrailLimit + 1,
            label + ": trail must stop at its limit and count the rest");
        cursorObserver?.Reset();
        // 0.2.9.9 scope census: witness sites (dispatcher 0x8F1C4; 0x195F4B only where the callee scope exists) vs
        // every other return RVA; "changed" means the final result differs from native.
        if (census != null)
        {
            long w0 = census.WitnessQueries, o0 = census.OutsideQueries, oc0 = census.OutsideChanged;
            Query(0x8F1C4, 0, true); Query(0x11B785, 0, true); Query(0x11B785, 1, false); Query(0xE7EC1, 1, true);
            int per0 = census.OutsideCountFor(0x11B785), perChanged0 = census.OutsideChangedCountFor(0x11B785);
            check(census.WitnessQueries - w0 == 1 && census.OutsideQueries - o0 == 3 && census.OutsideChanged - oc0 == 1,
                label + ": census split/changed counts: " + census.Census);
            string changedTop = census.Census.Substring(census.Census.IndexOf("outside_changed_top=", StringComparison.Ordinal));
            check(changedTop.Contains("11B785:") && !changedTop.Contains("E7EC1:") && census.Census.Contains("E7EC1:"),
                label + ": census lists outside and changed outside sites by RVA: " + census.Census);
            check(census.OutsideCountFor(0x11B785) == 2 && census.OutsideChangedCountFor(0x11B785) == 1 && census.OutsideCountFor(0x12345) == 0,
                label + $": per-RVA outside counts ({per0}/{perChanged0} before the block)");
            // 0.2.11.4: window deltas list only natural callers that grew; the managed control (-1) is never natural.
            var mark = census.OutsideSnapshot(false);
            var markChanged = census.OutsideSnapshot(true);
            Query(0x196528, 1, true); Query(0x196528, 1, true); Query(-1, 0, true); Query(0xE7EC1, 0, true);
            var grown = BrokerResultObserver.NaturalDelta(mark, census.OutsideSnapshot(false));
            var grownChanged = BrokerResultObserver.NaturalDelta(markChanged, census.OutsideSnapshot(true));
            check(BrokerResultObserver.Format(grown) == "196528:2,E7EC1:1" && BrokerResultObserver.Format(grownChanged) == "E7EC1:1"
                && BrokerResultObserver.Format(BrokerResultObserver.NaturalDelta(mark, mark)) == "none",
                label + $": natural window deltas {BrokerResultObserver.Format(grown)} / {BrokerResultObserver.Format(grownChanged)}");
            long wq = census.WitnessQueries;
            Query(0x195F4B, 0, true);
            bool calleeWitness = binding.DispatcherCalleeBoolean != null;
            check(calleeWitness ? census.WitnessQueries == wq + 1 : census.WitnessQueries == wq,
                label + $": 0x195F4B is a witness only with the callee scope (scope={calleeWitness})");
            observer.Reset(); // the 0x195F4B observer counted that query; its own checks follow
        }
        cursorObserver?.Reset();
        check(cursorObserver != null && cursorObserver.Calls == 0, label + ": cursor observer reset");
        Query(0x8F1C4, 0, true);
        check(cursorObserver != null && cursorObserver.Calls == 1 && cursorObserver.Ones == 1 && cursorObserver.Counts == "1/1/0/0 last=0/1",
            label + ": 0x8F1C4 observer must count exactly its own site, final result: " + cursorObserver?.Counts);
        check(Query(MoveStager, 0, true) == 1 && Query(MoveStager, 0, true) == 1, label + ": observer changed the result");
        check(observer.Calls == 2 && observer.Ones == 2 && observer.Zeros == 0 && observer.LastOriginal == 0 && observer.LastCurrent == 1 &&
            observer.Verdict() == "PASS", label + ": final result 1 not observed: " + observer.Summary(observer.Verdict()));
        bool calleeScope = binding.DispatcherCalleeBoolean != null;
        check(observer.HasCalleeFlag == calleeScope && (!calleeScope || observer.CalleeFlagged == 2),
            label + $": callee flag present={observer.HasCalleeFlag} flagged={observer.CalleeFlagged}, broker callee scope={calleeScope}");
        check(Query(MoveStager, 0, false) == 0 && observer.Zeros == 1 && observer.Verdict() == "FAIL", label + ": a native 0 must fail the window");
        check(observer.LastPlayer == 1 && observer.LastFirst == 3 && observer.LastSecond == 5 && observer.LastMode == 0 &&
            observer.Summary("x").Contains(" args=1/3/5/0 "), label + ": the site's last query arguments (player/first/second/mode)");
        string summary = observer.Summary(observer.Verdict());
        observer.Reset();
        check(observer.Calls == 0 && observer.Verdict() == "NOT-REACHED" && observer.LastCurrent == int.MinValue, label + ": reset");
        check(cursorObserver != null && cursorObserver.Calls == 1, label + ": 0x8F1C4 observer counted a 0x195F4B query");
        Console.WriteLine($"BROKER-OBSERVER {label}: AllQueries observers count only their own site (0x195F4B, 0x8F1C4 beside it), final result after transforms, never change it; " +
            $"callee flag {(calleeScope ? "set on 417c523-style broker" : "absent")}; sample {summary}");
    }
}
