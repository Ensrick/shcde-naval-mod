using System;
using System.Linq;
using System.Reflection;

namespace ByzantineNaval
{
    // Optional route for the ship sea-reachability answer through APIShared's shared
    // PclReachabilityBroker (APIShared develop 0.85.0, PR #168), scope DispatcherBoolean, plus
    // scope DispatcherCalleeBoolean when the loaded APIShared has it (APIShared PR #202, 0.2.9.3):
    // that scope admits the move stager's acknowledgment check (return 0x195F4B).
    // Bound only by reflection: ByzantineNaval keeps no APIShared reference, so it still loads
    // and passes AbiCheck with APIShared 0.73.4 and 0.84.0, which have no broker. When the
    // contract below is missing or the broker refuses the registration, ShipNativeNavigation
    // keeps its own 0xE2610 entry detour exactly as in 0.2.9.1 (FWP-COINST-01).
    // No Unity or Script Extender types here: the offline tests link this file.
    internal static class PclBrokerContract
    {
        internal const string AssemblyName = "APIShared";
        internal const string BrokerTypeName = "APIShared.Pathfinding.PclReachabilityBroker";
        internal const string ScopeTypeName = "APIShared.Pathfinding.PclReachabilityScope";
        internal const string TransformTypeName = "APIShared.Pathfinding.PclReachabilityTransform";
        internal const string ResultTypeName = "APIShared.Pathfinding.PclReachabilityResult";
        internal const string RegistrationTypeName = "APIShared.Pathfinding.PclReachabilityRegistration";
        internal const string ScopeMember = "DispatcherBoolean";
        internal const string CalleeScopeMember = "DispatcherCalleeBoolean";
        internal const string RegistrationId = "naval-ship-sea-reachability";
        internal const string CalleeRegistrationId = "naval-ship-sea-reachability-callee";
        internal const int Order = 0;

        internal sealed class Binding
        {
            internal Assembly Api;
            internal Type Scope, Transform, Result, Registration;
            internal object DispatcherBoolean;
            // Null when the loaded APIShared predates the callee scope (develop 0.85.0 at ed0c11c).
            internal object DispatcherCalleeBoolean;
            internal MethodInfo TryRegister, SetEnabled, Dispose;
            // PclReachabilityBroker.HasRegisteredForeignUnrestrictedTransform(string): another owner (SerpsMods
            // Pathfinding) already holds the 0xE2610 broker hook. Null when the loaded APIShared lacks it.
            internal MethodInfo HasForeignTransform;
            internal string Describe => $"{Api.GetName().Name} {Api.GetName().Version}";
        }

        // APIShared loads before this plugin (soft BepInDependency); never load it from here.
        internal static Assembly FindLoaded() =>
            AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == AssemblyName);

        // Exact public contract of APIShared develop src/Pathfinding/Reachability/PclReachabilityBroker.cs.
        // Any difference refuses the broker route; the legacy route then runs.
        internal static Binding Resolve(Assembly api, out string reason)
        {
            if (api == null) { reason = "APIShared is not loaded"; return null; }
            string version = $"{api.GetName().Name} {api.GetName().Version}";
            Type broker = api.GetType(BrokerTypeName, false);
            if (broker == null) { reason = version + " has no PclReachabilityBroker"; return null; }
            Type scope = api.GetType(ScopeTypeName, false), transform = api.GetType(TransformTypeName, false),
                result = api.GetType(ResultTypeName, false), registration = api.GetType(RegistrationTypeName, false);
            if (scope == null || !scope.IsEnum || transform == null || result == null || !result.IsValueType || registration == null)
            { reason = version + ": broker contract types differ"; return null; }
            if (!Enum.GetNames(scope).Contains(ScopeMember))
            { reason = version + ": PclReachabilityScope has no " + ScopeMember; return null; }
            MethodInfo invoke = typeof(MulticastDelegate).IsAssignableFrom(transform) ? transform.GetMethod("Invoke") : null;
            ParameterInfo[] parameters = invoke?.GetParameters();
            if (invoke == null || invoke.ReturnType != typeof(int?) || parameters.Length != 1 ||
                parameters[0].ParameterType != result.MakeByRefType())
            { reason = version + ": PclReachabilityTransform signature differs"; return null; }
            MethodInfo tryRegister = broker.GetMethod("TryRegister", BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(string), typeof(string), typeof(int), scope, transform,
                    registration.MakeByRefType(), typeof(string).MakeByRefType() }, null);
            MethodInfo setEnabled = registration.GetMethod("SetEnabled", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(bool) }, null);
            MethodInfo dispose = registration.GetMethod("Dispose", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            if (tryRegister == null || tryRegister.ReturnType != typeof(bool) || setEnabled == null || dispose == null)
            { reason = version + ": TryRegister/SetEnabled/Dispose signature differs"; return null; }
            MethodInfo foreign = broker.GetMethod("HasRegisteredForeignUnrestrictedTransform", BindingFlags.Public | BindingFlags.Static,
                null, new[] { typeof(string) }, null);
            if (foreign != null && foreign.ReturnType != typeof(bool)) foreign = null;
            reason = string.Empty;
            return new Binding {
                HasForeignTransform = foreign,
                Api = api, Scope = scope, Transform = transform, Result = result, Registration = registration,
                DispatcherBoolean = Enum.Parse(scope, ScopeMember),
                DispatcherCalleeBoolean = Enum.GetNames(scope).Contains(CalleeScopeMember) ? Enum.Parse(scope, CalleeScopeMember) : null,
                TryRegister = tryRegister, SetEnabled = setEnabled, Dispose = dispose
            };
        }

        // One generic adapter method closes over the broker's by-ref result struct, so no
        // compile-time APIShared type is needed. The broker passes the struct by reference;
        // Naval never reads or retains it (its decision is its own input-scope state).
        internal static Delegate CreateTransform(Binding binding, PclTransformAdapter adapter)
        {
            MethodInfo method = typeof(PclTransformAdapter).GetMethod(nameof(PclTransformAdapter.Transform))
                .MakeGenericMethod(binding.Result);
            return Delegate.CreateDelegate(binding.Transform, adapter, method);
        }
    }

    internal sealed class PclTransformAdapter
    {
        private readonly Func<int?> decide;
        internal long Calls;
        internal PclTransformAdapter(Func<int?> decide) { this.decide = decide; }
        public int? Transform<T>(ref T query) where T : struct { Calls++; return decide(); }
    }

    internal sealed class PclBrokerRoute : IDisposable
    {
        private readonly PclBrokerContract.Binding binding;
        private object registration, calleeRegistration;
        internal readonly PclTransformAdapter Adapter;
        // Empty when both scopes are registered. Otherwise why 0x195F4B stays native (0.2.9.2 behavior).
        internal readonly string CalleeGap;

        private PclBrokerRoute(PclBrokerContract.Binding binding, object registration, object calleeRegistration,
            PclTransformAdapter adapter, string calleeGap)
        {
            this.binding = binding; this.registration = registration; this.calleeRegistration = calleeRegistration;
            Adapter = adapter; CalleeGap = calleeGap;
        }

        internal string Describe => binding.Describe;
        internal bool HasCalleeScope => calleeRegistration != null;
        internal string Scopes => HasCalleeScope
            ? $"scopes {PclBrokerContract.ScopeMember} + {PclBrokerContract.CalleeScopeMember}, ids {PclBrokerContract.RegistrationId} + {PclBrokerContract.CalleeRegistrationId}"
            : $"scope {PclBrokerContract.ScopeMember} only, id {PclBrokerContract.RegistrationId}; move acknowledgment 0x195F4B stays native: {CalleeGap}";

        // The ship answer. Outside Naval's own input scope (inputDepth 0) the broker's current
        // result stands. Inside it, the same cached answer the legacy detour returned.
        internal static int? Decide(int inputDepth, Func<long> inputScopeReachable) =>
            inputDepth > 0 ? (int)inputScopeReachable() : (int?)null;

        // Registers the initially disabled transforms. Must run on the Unity thread inside the
        // LibraryLoaded run, after APIShared's handler (its startup patch window).
        // Returns null with a reason for every refusal or failure; never throws.
        // otherOwnerInstalled (0.2.11.1): a known other broker owner is installed but may register after Naval, because
        // Naval no longer forces the plugin load order (the 0.2.11 soft dependency on Pathfinding_Serp moved Pathfinding
        // ahead of Landscape themes, which then lost native 0xD90D0; rig run-20261204-073226).
        internal static PclBrokerRoute TryCreate(Assembly api, string ownerGuid, Func<int?> decide, out string reason,
            Func<bool> otherOwnerInstalled = null)
        {
            PclBrokerContract.Binding binding;
            try { binding = PclBrokerContract.Resolve(api, out reason); }
            catch (Exception ex) { reason = Failure(ex); return null; }
            if (binding == null) return null;
            return TryCreate(binding, ownerGuid, decide, args => (bool)binding.TryRegister.Invoke(null, args), out reason,
                () => (binding.HasForeignTransform != null && (bool)binding.HasForeignTransform.Invoke(null, new object[] { ownerGuid })) ||
                    otherOwnerInstalled?.Invoke() == true);
        }

        // register receives TryRegister's seven arguments (owner, id, order, scope, transform, out
        // registration, out reason); production passes the static broker, the offline test the
        // broker's own registry.
        // 0.2.11 route rule (docs/RECONCILE_0.2.11_PLAN.md section 3): the broker route needs both scopes. Without
        // DispatcherCalleeBoolean (an APIShared without #202), or when the callee registration is refused, the
        // legacy 0xE2610 detour keeps the move acknowledgment, unless another owner already holds the broker
        // hook (foreignOwner). Only then does Naval stay on DispatcherBoolean alone, the 0.2.9.2 route, which
        // can give refusal speech for valid ship orders on natural sea (rig run-20261204-050938); the caller
        // logs that warning. Decision: team-lead 2026-12-04.
        internal static PclBrokerRoute TryCreate(PclBrokerContract.Binding binding, string ownerGuid, Func<int?> decide,
            Func<object[], bool> register, out string reason, Func<bool> foreignOwner = null)
        {
            bool foreign;
            try { foreign = foreignOwner?.Invoke() == true; }
            catch { foreign = false; }
            if (binding.DispatcherCalleeBoolean == null && !foreign)
            {
                reason = binding.Describe + " has no " + PclBrokerContract.CalleeScopeMember +
                    " and no other owner holds the 0xE2610 broker hook; the legacy route keeps the move acknowledgment";
                return null;
            }
            object first;
            PclTransformAdapter adapter;
            Delegate transform;
            try
            {
                adapter = new PclTransformAdapter(decide);
                transform = PclBrokerContract.CreateTransform(binding, adapter);
                object[] args = { ownerGuid, PclBrokerContract.RegistrationId, PclBrokerContract.Order,
                    binding.DispatcherBoolean, transform, null, null };
                if (!register(args) || args[5] == null)
                {
                    reason = binding.Describe + " refused the registration: " + (args[6] as string ?? "no reason");
                    return null;
                }
                first = args[5];
            }
            catch (Exception ex) { reason = Failure(ex); return null; }

            object callee = null;
            string gap;
            if (binding.DispatcherCalleeBoolean == null) gap = binding.Describe + " has no " + PclBrokerContract.CalleeScopeMember;
            else
            {
                try
                {
                    object[] args = { ownerGuid, PclBrokerContract.CalleeRegistrationId, PclBrokerContract.Order,
                        binding.DispatcherCalleeBoolean, transform, null, null };
                    if (register(args) && args[5] != null) { callee = args[5]; gap = string.Empty; }
                    else gap = binding.Describe + " refused the callee registration: " + (args[6] as string ?? "no reason");
                }
                catch (Exception ex) { gap = Failure(ex); }
                if (callee == null && !foreign)
                {
                    // Nobody else needs the broker hook: release the DispatcherBoolean registration (still
                    // disabled, so no native demand) and keep the legacy detour with its move acknowledgment.
                    try { binding.Dispose.Invoke(first, null); }
                    catch (Exception ex) { reason = gap + "; releasing the DispatcherBoolean registration failed: " + Failure(ex); return null; }
                    reason = gap + "; no other owner holds the 0xE2610 broker hook, so the legacy route keeps the move acknowledgment";
                    return null;
                }
            }
            reason = string.Empty;
            return new PclBrokerRoute(binding, first, callee, adapter, gap);
        }

        private static string Failure(Exception ex)
        {
            Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
            return "broker binding failed: " + inner.GetType().Name + ": " + inner.Message;
        }

        internal void Enable()
        {
            binding.SetEnabled.Invoke(registration, new object[] { true });
            if (calleeRegistration != null) binding.SetEnabled.Invoke(calleeRegistration, new object[] { true });
        }

        public void Dispose()
        {
            Release(ref calleeRegistration);
            Release(ref registration);
        }

        private void Release(ref object handle)
        {
            object current = handle;
            handle = null;
            if (current == null) return;
            try { binding.Dispose.Invoke(current, null); }
            catch { /* the broker keeps its native entry; disposal only leaves future snapshots */ }
        }
    }
}
