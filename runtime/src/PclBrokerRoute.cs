using System;
using System.Linq;
using System.Reflection;

namespace ByzantineNaval
{
    // Optional route for the ship sea-reachability answer through APIShared's shared
    // PclReachabilityBroker (APIShared develop 0.85.0, PR #168), scope DispatcherBoolean.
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
        internal const string RegistrationId = "naval-ship-sea-reachability";
        internal const int Order = 0;

        internal sealed class Binding
        {
            internal Assembly Api;
            internal Type Scope, Transform, Result, Registration;
            internal object DispatcherBoolean;
            internal MethodInfo TryRegister, SetEnabled, Dispose;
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
            reason = string.Empty;
            return new Binding {
                Api = api, Scope = scope, Transform = transform, Result = result, Registration = registration,
                DispatcherBoolean = Enum.Parse(scope, ScopeMember), TryRegister = tryRegister,
                SetEnabled = setEnabled, Dispose = dispose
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
        private object registration;
        internal readonly PclTransformAdapter Adapter;

        private PclBrokerRoute(PclBrokerContract.Binding binding, object registration, PclTransformAdapter adapter)
        {
            this.binding = binding; this.registration = registration; Adapter = adapter;
        }

        internal string Describe => binding.Describe;

        // The ship answer. Outside Naval's own input scope (inputDepth 0) the broker's current
        // result stands. Inside it, the same cached answer the legacy detour returned.
        internal static int? Decide(int inputDepth, Func<long> inputScopeReachable) =>
            inputDepth > 0 ? (int)inputScopeReachable() : (int?)null;

        // Registers the initially disabled transform. Must run on the Unity thread inside the
        // LibraryLoaded run, after APIShared's handler (its startup patch window).
        // Returns null with a reason for every refusal or failure; never throws.
        internal static PclBrokerRoute TryCreate(Assembly api, string ownerGuid, Func<int?> decide, out string reason)
        {
            try
            {
                PclBrokerContract.Binding binding = PclBrokerContract.Resolve(api, out reason);
                if (binding == null) return null;
                var adapter = new PclTransformAdapter(decide);
                Delegate transform = PclBrokerContract.CreateTransform(binding, adapter);
                object[] args = { ownerGuid, PclBrokerContract.RegistrationId, PclBrokerContract.Order,
                    binding.DispatcherBoolean, transform, null, null };
                bool ok = (bool)binding.TryRegister.Invoke(null, args);
                if (!ok || args[5] == null)
                {
                    reason = binding.Describe + " refused the registration: " + (args[6] as string ?? "no reason");
                    return null;
                }
                reason = string.Empty;
                return new PclBrokerRoute(binding, args[5], adapter);
            }
            catch (Exception ex)
            {
                Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                reason = "broker binding failed: " + inner.GetType().Name + ": " + inner.Message;
                return null;
            }
        }

        internal void Enable() => binding.SetEnabled.Invoke(registration, new object[] { true });

        public void Dispose()
        {
            object current = registration;
            registration = null;
            if (current == null) return;
            try { binding.Dispose.Invoke(current, null); }
            catch { /* the broker keeps its native entry; disposal only leaves future snapshots */ }
        }
    }
}
