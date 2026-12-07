using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace ByzantineNaval
{
    // Test-only observation for the native movement fixture (HeadlessMovementTest, 0.2.9.4, FWP-COINST-01).
    // Bound by reflection only: ByzantineNaval keeps no APIShared reference. Never replaces audio,
    // suppresses refusal, changes a reachability result or manufactures an acknowledgment.
    // No Unity or Script Extender types here: the offline tests link this file.
    internal enum SpeechKind { Other, Accepted, Refused }

    internal static class SpeechClassifier
    {
        // APIShared.Audio.UnitVoiceSituation names (APIShared src/Audio/UnitVoices/UnitVoiceContracts.cs).
        internal static SpeechKind FromSituation(string name) =>
            name == "Move" || name == "MoveDistant" ? SpeechKind.Accepted :
            name == "MoveUnreachable" ? SpeechKind.Refused : SpeechKind.Other;

        // Native generator categories that the 0.2.9.3 and earlier observer counted on the Preview route.
        internal static SpeechKind FromCategory(int category) =>
            category == 6 || category == 10 ? SpeechKind.Accepted :
            category == 9 ? SpeechKind.Refused : SpeechKind.Other;
    }

    // Append-only record of observed unit speech; windows are sequence ranges set by the fixture.
    internal sealed class SpeechLedger
    {
        internal readonly struct Entry
        {
            internal Entry(long seq, int type, SpeechKind kind, string label) { Seq = seq; Type = type; Kind = kind; Label = label; }
            internal long Seq { get; }
            internal int Type { get; }
            internal SpeechKind Kind { get; }
            internal string Label { get; }
        }

        internal readonly struct Counts
        {
            internal Counts(int accepted, int refused, int other) { Accepted = accepted; Refused = refused; Other = other; }
            internal int Accepted { get; }
            internal int Refused { get; }
            internal int Other { get; }
            internal int Total => Accepted + Refused + Other;
            public override string ToString() => $"accepted={Accepted} refused={Refused} other={Other}";
        }

        private const int Capacity = 4096;
        private readonly object sync = new object();
        private readonly List<Entry> entries = new List<Entry>();
        private long seq;
        internal long Dropped;

        // The sequence number of the latest entry; Count(since: Mark) covers only later speech.
        internal long Mark { get { lock (sync) return seq; } }

        internal void Add(int type, SpeechKind kind, string label)
        {
            lock (sync)
            {
                seq++;
                if (entries.Count < Capacity) entries.Add(new Entry(seq, type, kind, label));
                else Dropped++;
            }
        }

        internal Counts Count(long since, int? type)
        {
            int a = 0, r = 0, o = 0;
            lock (sync)
                foreach (Entry e in entries)
                {
                    if (e.Seq <= since || type.HasValue && e.Type != type.Value) continue;
                    if (e.Kind == SpeechKind.Accepted) a++;
                    else if (e.Kind == SpeechKind.Refused) r++;
                    else o++;
                }
            return new Counts(a, r, o);
        }

        // "type:label=count" for every entry after since, for diagnosing a different requested type.
        internal string Histogram(long since)
        {
            lock (sync)
                return string.Join(",", entries.Where(e => e.Seq > since).GroupBy(e => e.Type + ":" + e.Label)
                    .OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + "=" + g.Count()));
        }
    }

    // Post-only registration in APIShared.Audio.UnitVoiceEvents. Post runs on the Unity thread after
    // the playback rules; it records the request, it never proves audible output.
    internal sealed class UnitVoiceObserverBinding
    {
        internal const string EventsTypeName = "APIShared.Audio.UnitVoiceEvents";
        internal const string PreTypeName = "APIShared.Audio.UnitVoicePreEventArgs";
        internal const string PostTypeName = "APIShared.Audio.UnitVoicePostEventArgs";
        internal const string RegistrationTypeName = "APIShared.Audio.UnitVoiceRegistration";
        internal const string RegistrationId = "naval-test-speech-observer";

        private readonly Action<int, string> record;
        private readonly Type eventsType;
        private PropertyInfo context, source, requestedType, situation;
        internal object Registration;
        internal string Describe { get; private set; }
        internal long Calls;

        private UnitVoiceObserverBinding(Type events, Action<int, string> onSpeech)
        {
            eventsType = events; record = onSpeech;
        }

        internal bool Available => eventsType.GetProperty("Available", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as bool? == true;
        internal string Diagnostic => eventsType.GetProperty("Diagnostic", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string ?? "no Diagnostic";

        // onSpeech(requestedUnitType or -1, situation name). Returns null with a reason when the
        // loaded APIShared has no compatible UnitVoiceEvents or refuses the registration.
        internal static UnitVoiceObserverBinding TryCreate(Assembly api, string ownerGuid, Action<int, string> onSpeech, out string reason)
            => TryCreate(api, ownerGuid, onSpeech, (method, args) => (bool)method.Invoke(null, args), out reason);

        // register receives the resolved static TryRegister and its seven arguments (owner, id, pre, post,
        // out registration, out reason, order); the offline test checks them without the live runtime.
        internal static UnitVoiceObserverBinding TryCreate(Assembly api, string ownerGuid, Action<int, string> onSpeech,
            Func<MethodInfo, object[], bool> register, out string reason)
        {
            try
            {
                if (api == null) { reason = "APIShared is not loaded"; return null; }
                string version = $"{api.GetName().Name} {api.GetName().Version}";
                Type events = api.GetType(EventsTypeName, false), pre = api.GetType(PreTypeName, false),
                    post = api.GetType(PostTypeName, false), registration = api.GetType(RegistrationTypeName, false);
                if (events == null || pre == null || post == null || registration == null)
                { reason = version + " has no UnitVoiceEvents"; return null; }
                MethodInfo tryRegister = events.GetMethod("TryRegister", BindingFlags.Public | BindingFlags.Static, null,
                    new[] { typeof(string), typeof(string), typeof(Action<>).MakeGenericType(pre), typeof(Action<>).MakeGenericType(post),
                        registration.MakeByRefType(), typeof(string).MakeByRefType(), typeof(int) }, null);
                if (tryRegister == null || tryRegister.ReturnType != typeof(bool))
                { reason = version + ": UnitVoiceEvents.TryRegister signature differs"; return null; }
                var binding = new UnitVoiceObserverBinding(events, onSpeech) { Describe = "APIShared UnitVoiceEvents (" + version + ")" };
                binding.context = post.GetProperty("Context");
                binding.source = binding.context?.PropertyType.GetProperty("Source");
                binding.requestedType = binding.source?.PropertyType.GetProperty("RequestedUnitType");
                binding.situation = binding.source?.PropertyType.GetProperty("Situation");
                if (binding.requestedType == null || binding.situation == null || binding.requestedType.PropertyType != typeof(int?))
                { reason = version + ": UnitVoicePostEventArgs.Context.Source shape differs"; return null; }
                Delegate callback = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(post), binding,
                    typeof(UnitVoiceObserverBinding).GetMethod(nameof(OnPost), BindingFlags.NonPublic | BindingFlags.Instance).MakeGenericMethod(post));
                binding.Callback = callback;
                object[] args = { ownerGuid, RegistrationId, null, callback, null, null, 0 };
                if (!register(tryRegister, args) || args[4] == null)
                { reason = version + " refused the speech observer: " + (args[5] as string ?? "no reason"); return null; }
                binding.Registration = args[4];
                reason = string.Empty;
                return binding;
            }
            catch (Exception ex)
            {
                Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                reason = "speech observer binding failed: " + inner.GetType().Name + ": " + inner.Message;
                return null;
            }
        }

        internal Delegate Callback { get; private set; }

        private void OnPost<T>(T args) where T : class
        {
            Interlocked.Increment(ref Calls);
            object src = source.GetValue(context.GetValue(args));
            int? type = (int?)requestedType.GetValue(src);
            record(type ?? -1, situation.GetValue(src)?.ToString() ?? "null");
        }

        internal void SetEnabled(bool value) =>
            Registration?.GetType().GetMethod("SetEnabled", new[] { typeof(bool) })?.Invoke(Registration, new object[] { value });
    }

    // AllQueries observer of APIShared's PclReachabilityBroker, filtered to one native return RVA.
    // AllQueries (not DispatcherCalleeBoolean) so the same fixture also reads 0x195F4B on a broker
    // without the callee scope (the A/B negative control). Observers never change the result and do
    // not count as a foreign unrestricted transform.
    internal sealed class BrokerResultObserver
    {
        internal const string ObserverTypeName = "APIShared.Pathfinding.PclReachabilityObserver";
        internal const string RegistrationId = "naval-test-195f4b-observer";
        // One registration per observed site; the broker keys registrations by (owner, id, order).
        internal static string IdFor(int rva) => rva == 0x195F4B ? RegistrationId
            : rva == AnyRva ? "naval-test-any-observer" : rva == ScopeCensus ? "naval-test-scope-census"
            : "naval-test-" + rva.ToString("x") + "-observer";
        // AnyRva: a trail of every query (return RVA, original > final) while Record(true) is on; nothing otherwise.
        internal const int AnyRva = -1;
        // ScopeCensus (0.2.9.9): every query of the run, split into Naval's witness sites (the broker's dispatcher
        // and dispatcher-callee boolean flags) and all other callers; for the others, how many final results
        // differ from the native result, by return RVA.
        internal const int ScopeCensus = -2;
        internal long WitnessQueries, WitnessChanged, OutsideQueries, OutsideChanged;
        private readonly System.Collections.Concurrent.ConcurrentDictionary<int, int> outsideByRva = new System.Collections.Concurrent.ConcurrentDictionary<int, int>();
        private readonly System.Collections.Concurrent.ConcurrentDictionary<int, int> outsideChangedByRva = new System.Collections.Concurrent.ConcurrentDictionary<int, int>();
        internal const int TrailLimit = 48;
        private volatile bool recording;
        private int trailCount;
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> trail = new System.Collections.Concurrent.ConcurrentQueue<string>();
        internal delegate int IntGetter<T>(ref T self);
        internal delegate bool BoolGetter<T>(ref T self);

        private readonly PclBrokerContract.Binding binding;
        internal readonly int Rva;
        internal object Registration;
        internal long Calls, Ones, Zeros, Others, CalleeFlagged;
        internal int LastOriginal = int.MinValue, LastCurrent = int.MinValue;
        // Arguments of the last observed query at the site: player (movement class), first, second, mode.
        internal int LastPlayer = int.MinValue, LastFirst = int.MinValue, LastSecond = int.MinValue, LastMode = int.MinValue;
        internal bool HasCalleeFlag { get; private set; }
        internal string Describe => binding.Describe;

        private BrokerResultObserver(PclBrokerContract.Binding binding, int rva) { this.binding = binding; Rva = rva; }

        internal static BrokerResultObserver TryCreate(Assembly api, string ownerGuid, int rva, out string reason)
        {
            PclBrokerContract.Binding binding;
            try { binding = PclBrokerContract.Resolve(api, out reason); }
            catch (Exception ex) { reason = "broker binding failed: " + ex.GetType().Name + ": " + ex.Message; return null; }
            if (binding == null) return null;
            MethodInfo tryObserve = binding.TryRegister.DeclaringType.GetMethod("TryObserve", BindingFlags.Public | BindingFlags.Static);
            if (tryObserve == null) { reason = binding.Describe + " has no PclReachabilityBroker.TryObserve"; return null; }
            return TryCreate(binding, ownerGuid, rva, args => (bool)tryObserve.Invoke(null, args), out reason);
        }

        // register receives TryObserve's seven arguments (owner, id, order, scope, observer, out registration,
        // out reason); production passes the static broker, the offline test the broker's own registry.
        internal static BrokerResultObserver TryCreate(PclBrokerContract.Binding binding, string ownerGuid, int rva,
            Func<object[], bool> register, out string reason)
        {
            try
            {
                Type observerType = binding.Api.GetType(ObserverTypeName, false);
                if (observerType == null) { reason = binding.Describe + " has no PclReachabilityObserver"; return null; }
                var observer = new BrokerResultObserver(binding, rva);
                observer.HasCalleeFlag = binding.Result.GetProperty("IsDispatcherCalleeBoolean") != null;
                Delegate callback = Delegate.CreateDelegate(observerType, observer,
                    typeof(BrokerResultObserver).GetMethod(nameof(Observe), BindingFlags.NonPublic | BindingFlags.Instance).MakeGenericMethod(binding.Result));
                object allQueries = Enum.Parse(binding.Scope, "AllQueries");
                object[] args = { ownerGuid, IdFor(rva), int.MaxValue, allQueries, callback, null, null };
                if (!register(args) || args[5] == null)
                { reason = binding.Describe + " refused the 0x" + rva.ToString("X") + " observer: " + (args[6] as string ?? "no reason"); return null; }
                observer.Registration = args[5];
                reason = string.Empty;
                return observer;
            }
            catch (Exception ex)
            {
                Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                reason = "broker observer binding failed: " + inner.GetType().Name + ": " + inner.Message;
                return null;
            }
        }

        private static class Getters<T>
        {
            internal static readonly IntGetter<T> ReturnRva = Int("NativeReturnRva");
            internal static readonly IntGetter<T> Original = Int("OriginalResult");
            internal static readonly IntGetter<T> Current = Int("CurrentResult");
            internal static readonly IntGetter<T> Player = Int("Player");
            internal static readonly IntGetter<T> First = Int("FirstComponent");
            internal static readonly IntGetter<T> Second = Int("SecondComponent");
            internal static readonly IntGetter<T> Mode = Int("Mode");
            internal static readonly BoolGetter<T> Callee = Bool("IsDispatcherCalleeBoolean");
            internal static readonly BoolGetter<T> Dispatcher = Bool("IsDispatcherBoolean");
            private static IntGetter<T> Int(string name) =>
                (IntGetter<T>)Delegate.CreateDelegate(typeof(IntGetter<T>), typeof(T).GetProperty(name).GetGetMethod());
            private static BoolGetter<T> Bool(string name)
            {
                MethodInfo getter = typeof(T).GetProperty(name)?.GetGetMethod();
                return getter == null ? null : (BoolGetter<T>)Delegate.CreateDelegate(typeof(BoolGetter<T>), getter);
            }
        }

        // Runs on the native query thread for every query; no allocation outside the target RVA.
        private void Observe<T>(ref T query) where T : struct
        {
            int returnRva = Getters<T>.ReturnRva(ref query);
            if (Rva == AnyRva)
            {
                if (!recording) return;
                if (Interlocked.Increment(ref trailCount) <= TrailLimit)
                    trail.Enqueue($"{returnRva:X}:{Getters<T>.Original(ref query)}>{Getters<T>.Current(ref query)}");
                return;
            }
            if (Rva == ScopeCensus)
            {
                bool witness = (Getters<T>.Dispatcher != null && Getters<T>.Dispatcher(ref query)) || (Getters<T>.Callee != null && Getters<T>.Callee(ref query));
                bool changed = Getters<T>.Current(ref query) != Getters<T>.Original(ref query);
                if (witness)
                {
                    Interlocked.Increment(ref WitnessQueries);
                    if (changed) Interlocked.Increment(ref WitnessChanged);
                    return;
                }
                Interlocked.Increment(ref OutsideQueries);
                outsideByRva.AddOrUpdate(returnRva, 1, (k, v) => v + 1);
                if (!changed) return;
                Interlocked.Increment(ref OutsideChanged);
                outsideChangedByRva.AddOrUpdate(returnRva, 1, (k, v) => v + 1);
                return;
            }
            if (returnRva != Rva) return;
            int current = Getters<T>.Current(ref query);
            Interlocked.Increment(ref Calls);
            if (current == 1) Interlocked.Increment(ref Ones);
            else if (current == 0) Interlocked.Increment(ref Zeros);
            else Interlocked.Increment(ref Others);
            if (Getters<T>.Callee != null && Getters<T>.Callee(ref query)) Interlocked.Increment(ref CalleeFlagged);
            Volatile.Write(ref LastOriginal, Getters<T>.Original(ref query));
            Volatile.Write(ref LastCurrent, current);
            Volatile.Write(ref LastPlayer, Getters<T>.Player(ref query));
            Volatile.Write(ref LastFirst, Getters<T>.First(ref query));
            Volatile.Write(ref LastSecond, Getters<T>.Second(ref query));
            Volatile.Write(ref LastMode, Getters<T>.Mode(ref query));
        }

        internal void Reset()
        {
            Interlocked.Exchange(ref Calls, 0); Interlocked.Exchange(ref Ones, 0); Interlocked.Exchange(ref Zeros, 0);
            Interlocked.Exchange(ref Others, 0); Interlocked.Exchange(ref CalleeFlagged, 0);
            Volatile.Write(ref LastOriginal, int.MinValue); Volatile.Write(ref LastCurrent, int.MinValue);
            Volatile.Write(ref LastPlayer, int.MinValue); Volatile.Write(ref LastFirst, int.MinValue);
            Volatile.Write(ref LastSecond, int.MinValue); Volatile.Write(ref LastMode, int.MinValue);
        }

        // AnyRva observers only: start (clearing the trail) or stop recording.
        internal void Record(bool on)
        {
            if (on) { while (trail.TryDequeue(out _)) { } Interlocked.Exchange(ref trailCount, 0); }
            recording = on;
        }

        // 0.2.11.4: per-RVA snapshots of the outside counts, so a fixture window reports only its own callers.
        internal System.Collections.Generic.Dictionary<int, int> OutsideSnapshot(bool changedOnly) =>
            new System.Collections.Generic.Dictionary<int, int>(changedOnly ? outsideChangedByRva : outsideByRva);
        // Natural callers (image return RVAs; -1 is the managed direct-call control) that grew between two snapshots.
        internal static System.Collections.Generic.Dictionary<int, int> NaturalDelta(
            System.Collections.Generic.Dictionary<int, int> before, System.Collections.Generic.Dictionary<int, int> after)
        {
            var delta = new System.Collections.Generic.Dictionary<int, int>();
            foreach (var e in after)
            {
                if (e.Key == AnyRva) continue;
                int grown = e.Value - (before.TryGetValue(e.Key, out int b) ? b : 0);
                if (grown > 0) delta[e.Key] = grown;
            }
            return delta;
        }
        internal static string Format(System.Collections.Generic.Dictionary<int, int> map) =>
            map.Count == 0 ? "none" : string.Join(",", map.OrderByDescending(e => e.Value).ThenBy(e => e.Key).Select(e => $"{e.Key:X}:{e.Value}"));
        internal int OutsideCountFor(int rva) => outsideByRva.TryGetValue(rva, out int n) ? n : 0;
        internal int OutsideChangedCountFor(int rva) => outsideChangedByRva.TryGetValue(rva, out int n) ? n : 0;

        internal string Census
        {
            get
            {
                string Top(System.Collections.Concurrent.ConcurrentDictionary<int, int> map) =>
                    map.IsEmpty ? "none" : string.Join(",", map.OrderByDescending(e => e.Value).ThenBy(e => e.Key).Take(8).Select(e => $"{e.Key:X}:{e.Value}"));
                return $"witness={Interlocked.Read(ref WitnessQueries)} witness_changed={Interlocked.Read(ref WitnessChanged)} " +
                    $"outside={Interlocked.Read(ref OutsideQueries)} outside_changed={Interlocked.Read(ref OutsideChanged)} " +
                    $"outside_top={Top(outsideByRva)} outside_changed_top={Top(outsideChangedByRva)}";
            }
        }

        internal string Trail
        {
            get
            {
                int count = Volatile.Read(ref trailCount);
                if (count == 0) return "none";
                return string.Join(",", trail) + (count > TrailLimit ? $",+{count - TrailLimit}" : "");
            }
        }

        internal void Enable() => binding.SetEnabled.Invoke(Registration, new object[] { true });

        // Compact window counts for diagnostic lines: calls/ones/zeros/others last=original/current.
        internal string Counts =>
            $"{Interlocked.Read(ref Calls)}/{Interlocked.Read(ref Ones)}/{Interlocked.Read(ref Zeros)}/{Interlocked.Read(ref Others)}" +
            $" last={Volatile.Read(ref LastOriginal)}/{Volatile.Read(ref LastCurrent)}";

        internal string Summary(string verdict) =>
            $"BROKER-{Rva:X} bound=true calls={Interlocked.Read(ref Calls)} ones={Interlocked.Read(ref Ones)} zeros={Interlocked.Read(ref Zeros)} " +
            $"others={Interlocked.Read(ref Others)} last={Volatile.Read(ref LastOriginal)}/{Volatile.Read(ref LastCurrent)} " +
            $"args={Volatile.Read(ref LastPlayer)}/{Volatile.Read(ref LastFirst)}/{Volatile.Read(ref LastSecond)}/{Volatile.Read(ref LastMode)} " +
            $"callee={(HasCalleeFlag ? Interlocked.Read(ref CalleeFlagged).ToString() : "n/a")} verdict={verdict}";

        // PASS: every observed query in the window returned 1. FAIL: any 0. NOT-REACHED: none observed.
        internal string Verdict()
        {
            if (Interlocked.Read(ref Calls) == 0) return "NOT-REACHED";
            return Interlocked.Read(ref Zeros) == 0 && Interlocked.Read(ref Others) == 0 ? "PASS" : "FAIL";
        }
    }
}
