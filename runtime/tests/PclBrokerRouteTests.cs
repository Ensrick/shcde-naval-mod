using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using ByzantineNaval;

// FWP-COINST-01 (0.2.9.2, 0.2.9.3): Naval's reachability answer through APIShared's PclReachabilityBroker.
// Uses the production binding (src/PclBrokerRoute.cs) against REAL APIShared assemblies:
//  - every no-broker APIShared (default: the installed 0.73.4) must select the legacy route;
//  - a broker-capable APIShared (NAVAL_APISHARED_BROKER_DLL) must bind, and its own internal
//    PclReachabilityRegistry must run Naval's transform at exactly the call sites listed below.
// The legacy model is the 0.2.9.1 entry detour: while inputDepth > 0 it answered EVERY 0xE2610
// call, so the calls it overrode are the direct call sites reachable from 0x8C5F0
// (fixtures/e2610_call_scope_FBCB9319.json, runtime/tools/audit_e2610_scope.py).
static class PclBrokerRouteTests
{
    const string DefaultGame = @"C:\Program Files (x86)\Steam\steamapps\common\Stronghold Crusader Definitive Edition";
    const string ImageSha = "FBCB93195FC7EFCA9BDAC5204852EFDD76F9818F59A6711750D77C9CEF2831E2";
    // APIShared develop src/Pathfinding/Reachability/PclReachabilityNative.cs DispatcherWitness cases.
    static readonly string[] BrokerWitnesses = { "8D632", "8D71D", "8DA4D", "8E460", "8E549", "8E872", "8E8EF", "8F1C4" };
    // Boolean E2610 calls in 0x8C5F0's direct callees that the legacy detour also answered.
    static readonly string[] LegacyOnly = { "B7273", "B7394", "C2227", "E7EC1", "EA23B", "181EE0", "181F22", "181F60", "181F9A", "195F4B" };
    // APIShared PR #202 DispatcherCalleeWitness cases (scope DispatcherCalleeBoolean).
    static readonly string[] CalleeScopeSites = { "195F4B" };

    static int originalValue;
    static int callbackFailures;
    static int Original(IntPtr manager, int player, int first, int second, int mode) => originalValue;
    static Action<T, Exception> Failure<T>() => (registration, error) => callbackFailures++;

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

    internal static void Run(Action<bool, string> check)
    {
        string fixturePath = Path.Combine(AppContext.BaseDirectory, "fixtures", "e2610_call_scope_FBCB9319.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(fixturePath));
        JsonElement root = doc.RootElement;
        check(root.GetProperty("sha256").GetString() == ImageSha, "E2610 scope fixture is for another CrusaderDE.dll");
        var sites = root.GetProperty("sites").EnumerateArray().ToList();
        check(sites.Count == 84 && root.GetProperty("directCallSites").GetInt32() == 84, "E2610 direct call count changed");
        var direct = root.GetProperty("dispatcherDirect").EnumerateArray().Select(e => e.GetString()).ToList();
        var callees = root.GetProperty("dispatcherCallees").EnumerateArray().Select(e => e.GetString()).ToList();
        check(direct.SequenceEqual(BrokerWitnesses), "0x8C5F0's direct E2610 calls differ from the broker's eight witnesses");
        check(callees.SequenceEqual(LegacyOnly), "legacy-only callee set changed: " + string.Join(",", callees));
        var legacyScope = new HashSet<string>(direct.Concat(callees));
        foreach (JsonElement s in sites)
            if (s.GetProperty("inDispatcherScope").GetBoolean())
                check(s.GetProperty("booleanConsumer").GetBoolean(), "in-scope E2610 result not consumed as boolean: " + s.GetProperty("returnRva").GetString());
        check(sites.Count(s => !s.GetProperty("booleanConsumer").GetBoolean()) == 1, "expected exactly one non-boolean (component ID) E2610 consumer");

        string game = Environment.GetEnvironmentVariable("NAVAL_GAME_DIR") ?? DefaultGame;
        string legacyList = Environment.GetEnvironmentVariable("NAVAL_APISHARED_LEGACY_DLLS") ??
            Path.Combine(game, @"BepInEx\plugins\APIShared_Serp\APIShared.dll");
        int n = 0;
        foreach (string dll in legacyList.Split(';').Where(p => p.Length > 0))
        {
            Assembly api = LoadApi(dll, game, "legacy-" + n++);
            check(PclBrokerContract.Resolve(api, out string reason) == null && reason.Contains("has no PclReachabilityBroker"),
                "no-broker APIShared bound the broker route: " + dll);
            PclBrokerRoute route = PclBrokerRoute.TryCreate(api, NavalPlugin_Guid, () => null, out string why);
            check(route == null && why == reason, "TryCreate on a no-broker APIShared did not refuse with the same reason");
            Console.WriteLine($"PCL-BROKER fallback: {api.GetName().Name} {api.GetName().Version} -> legacy 0xE2610 entry detour ({why})");
        }

        string brokerList = Environment.GetEnvironmentVariable("NAVAL_APISHARED_BROKER_DLL");
        if (string.IsNullOrEmpty(brokerList))
        {
            Console.WriteLine("PCL-BROKER broker: SKIPPED (set NAVAL_APISHARED_BROKER_DLL to one or more ';'-separated APIShared.dll with PclReachabilityBroker)");
            return;
        }
        int b = 0;
        foreach (string brokerDll in brokerList.Split(';').Where(p => p.Length > 0))
            RunBroker(check, brokerDll, game, "broker-" + b++, sites, legacyScope);
    }

    // One broker-capable APIShared. Without DispatcherCalleeBoolean (develop 0.85.0 at ed0c11c) the
    // production route registers DispatcherBoolean only, as 0.2.9.2 did. With it (APIShared PR #202)
    // the same transform is also registered there and 0x195F4B gets the 0.2.9.1 answer back.
    static void RunBroker(Action<bool, string> check, string brokerDll, string game, string label,
        List<JsonElement> sites, HashSet<string> legacyScope)
    {
        Assembly broker = LoadApi(brokerDll, game, label);
        PclBrokerContract.Binding binding = PclBrokerContract.Resolve(broker, out string bindReason);
        check(binding != null, "broker-capable APIShared did not bind: " + bindReason);
        if (binding == null) return;
        bool hasCallee = binding.DispatcherCalleeBoolean != null;

        // The production entry point: outside the LibraryLoaded patch window the real static
        // broker must refuse without an exception escaping, so Naval falls back.
        PclBrokerRoute refused = PclBrokerRoute.TryCreate(broker, NavalPlugin_Guid, () => null, out string refusal);
        check(refused == null && refusal.Length > 0, "static TryRegister outside LibraryLoaded did not refuse");
        Console.WriteLine($"PCL-BROKER broker: {binding.Describe} contract bound (callee scope {(hasCallee ? "present" : "absent")}); " +
            $"static TryRegister outside LibraryLoaded -> fallback ({refusal})");

        // Naval's production registration logic against the broker's own registry (internal type,
        // same code as the process registry; native install and demand replaced by no-ops).
        Type registryType = broker.GetType("APIShared.Pathfinding.PclReachabilityRegistry", true);
        Type reportType = typeof(Action<,>).MakeGenericType(binding.Registration, typeof(Exception));
        object report = typeof(PclBrokerRouteTests).GetMethod(nameof(Failure), BindingFlags.NonPublic | BindingFlags.Static)
            .MakeGenericMethod(binding.Registration).Invoke(null, null);
        ConstructorInfo registryCtor = registryType.GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null,
            new[] { typeof(Action), typeof(Action<bool>), reportType, typeof(Func<bool>) }, null);
        MethodInfo tryRegister = registryType.GetMethod("TryRegister", BindingFlags.NonPublic | BindingFlags.Instance);
        bool demand = false;
        object NewRegistry() => registryCtor.Invoke(new object[] { (Action)(() => { }), (Action<bool>)(d => demand = d), report, (Func<bool>)(() => true) });

        // 0.2.11 route rule (docs/RECONCILE_0.2.11_PLAN.md section 3): without both scopes the legacy detour keeps
        // the move acknowledgment, unless another owner already holds the broker hook (then DispatcherBoolean only).
        Func<object[], bool> RefuseCallee(object reg) => args =>
        {
            if ((string)args[1] == PclBrokerContract.CalleeRegistrationId) { args[6] = "test refusal"; return false; }
            return (bool)tryRegister.Invoke(reg, args);
        };
        if (hasCallee)
        {
            object refusing = NewRegistry();
            PclBrokerRoute legacy = PclBrokerRoute.TryCreate(binding, NavalPlugin_Guid, () => null, RefuseCallee(refusing),
                out string legacyReason, () => false);
            check(legacy == null && legacyReason.Contains("refused the callee registration: test refusal") &&
                legacyReason.Contains("the legacy route keeps the move acknowledgment"),
                "refused callee registration without another owner did not fall back to the legacy route: " + legacyReason);
            PclBrokerRoute again = PclBrokerRoute.TryCreate(binding, NavalPlugin_Guid, () => null,
                args => (bool)tryRegister.Invoke(refusing, args), out string againReason, () => false);
            check(again != null && again.HasCalleeScope, "the released DispatcherBoolean registration still blocked its id: " + againReason);
            again?.Dispose();

            object shared = NewRegistry();
            PclBrokerRoute partial = PclBrokerRoute.TryCreate(binding, NavalPlugin_Guid, () => null, RefuseCallee(shared),
                out string partialReason, () => true);
            check(partial != null && partialReason.Length == 0 && !partial.HasCalleeScope &&
                partial.CalleeGap.Contains("refused the callee registration: test refusal") &&
                partial.Scopes.Contains("0x195F4B stays native"), "refused callee registration with another owner did not keep the DispatcherBoolean route");
            partial?.Dispose();
        }
        else
        {
            object alone = NewRegistry();
            PclBrokerRoute legacy = PclBrokerRoute.TryCreate(binding, NavalPlugin_Guid, () => null,
                args => (bool)tryRegister.Invoke(alone, args), out string legacyReason, () => false);
            check(legacy == null && legacyReason.Contains("has no " + PclBrokerContract.CalleeScopeMember) &&
                legacyReason.Contains("the legacy route keeps the move acknowledgment"),
                "a broker without the callee scope and without another owner did not keep the legacy route: " + legacyReason);
            check(!demand, "the legacy decision must not register anything");
        }
        check(binding.HasForeignTransform != null, "the broker's HasRegisteredForeignUnrestrictedTransform(string) did not bind");

        object registry = NewRegistry();
        int depth = 0, answer = 0;
        // Coverage: the full route where the broker has the callee scope; the fallback (another owner holds the
        // hook) where it does not.
        PclBrokerRoute route = PclBrokerRoute.TryCreate(binding, NavalPlugin_Guid, () => PclBrokerRoute.Decide(depth, () => answer),
            args => (bool)tryRegister.Invoke(registry, args), out string routeReason, () => !hasCallee);
        check(route != null && routeReason.Length == 0, "broker registry refused Naval's DispatcherBoolean transform: " + routeReason);
        if (route == null) return;
        check(route.HasCalleeScope == hasCallee, $"callee scope registered={route.HasCalleeScope}, broker has it={hasCallee}: {route.CalleeGap}");
        check(!demand, "registrations must start disabled");
        route.Enable();
        check(demand, "enabling Naval's registrations did not raise native demand");

        var expected = new SortedSet<string>(BrokerWitnesses, StringComparer.Ordinal);
        if (hasCallee) expected.UnionWith(CalleeScopeSites);
        MethodInfo invoke = registryType.GetMethod("Invoke", BindingFlags.NonPublic | BindingFlags.Instance);
        Type nativeCall = broker.GetType("APIShared.Pathfinding.PclReachabilityNative+NativeCall", true);
        Delegate original = Delegate.CreateDelegate(nativeCall,
            typeof(PclBrokerRouteTests).GetMethod(nameof(Original), BindingFlags.NonPublic | BindingFlags.Static));
        var admitted = new SortedSet<string>(StringComparer.Ordinal);
        var legacyOnlyObserved = new SortedSet<string>(StringComparer.Ordinal);
        int equalToLegacy = 0, outOfScopeOverrides = 0;
        int failuresBefore = callbackFailures;
        var rvas = sites.Select(s => s.GetProperty("returnRva").GetString()).Append("-1").ToList();
        foreach (string site in rvas)
        {
            int rva = site == "-1" ? -1 : Convert.ToInt32(site, 16);
            foreach (bool inScope in new[] { false, true })
                foreach ((int orig, int ans) in new[] { (0, 1), (1, 0), (7, 1), (7, 0) })
                {
                    depth = inScope ? 1 : 0; answer = ans; originalValue = orig;
                    long before = route.Adapter.Calls;
                    int got = (int)invoke.Invoke(registry, new object[] { IntPtr.Zero, 1, 3, 5, 0, rva, original, false });
                    long calls = route.Adapter.Calls - before;
                    check(calls <= 1, $"Naval's transform ran {calls} times for one query at {site}");
                    if (calls > 0) admitted.Add(site);
                    int legacy = inScope && legacyScope.Contains(site) ? ans : orig;
                    if (!inScope && got != orig) outOfScopeOverrides++;
                    if (got == legacy && legacyScope.Contains(site) && inScope) equalToLegacy++;
                    if (got != legacy) legacyOnlyObserved.Add(site);
                    check(got == (admitted.Contains(site) && inScope ? ans : orig),
                        $"broker result at {site} inScope={inScope} orig={orig} ans={ans} was {got}");
                }
        }
        var gap = new SortedSet<string>(LegacyOnly.Except(expected), StringComparer.Ordinal);
        check(admitted.SetEquals(expected), "transform admitted at: " + string.Join(",", admitted));
        check(equalToLegacy >= expected.Count * 4, "admitted sites do not reproduce the legacy answer");
        check(legacyOnlyObserved.SetEquals(gap), "broker and legacy differ at: " + string.Join(",", legacyOnlyObserved));
        check(outOfScopeOverrides == 0, "broker route changed a result outside Naval's input scope");
        check(callbackFailures == failuresBefore, "broker reported a callback failure");
        string scopes = route.Scopes;
        route.Dispose();
        check(!demand, "disposing Naval's registrations left native demand raised");
        Console.WriteLine($"PCL-BROKER coverage ({binding.Describe}): transform admitted at exactly {admitted.Count} sites [{string.Join(",", admitted)}]; " +
            $"same answer as the 0.2.9.1 detour there; out-of-scope overrides 0; callback failures 0; route: {scopes}");
        Console.WriteLine($"PCL-BROKER gap ({binding.Describe}): the 0.2.9.1 detour also answered {legacyOnlyObserved.Count} boolean calls in 0x8C5F0's direct callees " +
            $"[{string.Join(",", legacyOnlyObserved)}] that this route leaves native" +
            (hasCallee ? "; 0x195F4B (move stager 0x195E30 acknowledgment) is answered" : " (0x195F4B = move stager 0x195E30 acknowledgment)"));
    }

    // NavalPlugin.cs needs Unity and BepInEx; its GUID is restated here and checked by check_pcl_broker_route.py.
    const string NavalPlugin_Guid = "ByzantineNaval";
}
