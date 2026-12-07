using System;
using System.Linq;
using CrusaderDE;
using UnityEngine;

namespace ByzantineNaval
{
    // Test-only (0.2.9.11, #202 item 2): with -naval-reachability-census on the command line, count every 0xE2610
    // query of the session (the same AllQueries scope census as the movement fixture) and Naval's 0xDB650 hook
    // traffic, so a scenario with AI lords exercises the unrelated reachability callers that the AI-free movement
    // fixture never runs. Without the flag nothing is created and production behavior is unchanged.
    // Lines: REACHABILITY-CENSUS-ROUTE once, REACHABILITY-CENSUS-CONTROL once a simulation runs, and
    // REACHABILITY-CENSUS every 30 s and when the game quits.
    internal sealed class HeadlessReachabilityCensus
    {
        internal const string Flag = "-naval-reachability-census";
        internal const int ControlCalls = 3;
        private readonly ShipNativeNavigation input;
        private readonly BrokerResultObserver census;
        private float nextLog;
        private bool controlDone;
        private int controlSeen = -1, controlChanged = -1;

        internal static HeadlessReachabilityCensus Create(ShipNativeNavigation input)
        {
            if (input == null || !Environment.GetCommandLineArgs().Contains(Flag)) return null;
            return new HeadlessReachabilityCensus(input);
        }

        // Runs inside Naval's LibraryLoaded handler, after APIShared's: the broker accepts the observer only there.
        private HeadlessReachabilityCensus(ShipNativeNavigation navigation)
        {
            input = navigation;
            string reason;
            if (input.ReachabilityRoute.StartsWith("sea reachability route: broker", StringComparison.Ordinal))
            {
                census = BrokerResultObserver.TryCreate(PclBrokerContract.FindLoaded(), NavalPlugin.Guid, BrokerResultObserver.ScopeCensus, out reason);
                census?.Enable();
            }
            else reason = "legacy 0xE2610 route";
            NavalLog.Info($"REACHABILITY-CENSUS-ROUTE bound={(census != null ? "true" : "false reason=" + reason)}");
            Application.quitting += () => Log("quit");
        }

        internal void Tick()
        {
            if (census != null && !controlDone && Director.instance != null && Director.instance.SimRunning) RunControl();
            float now = Time.realtimeSinceStartup;
            if (now < nextLog) return;
            nextLog = now + 30;
            Log("periodic");
        }

        // Direct calls of the patched entry come from managed code, so the broker files them under return RVA -1;
        // natural callers have image RVAs. Concurrent AI queries therefore cannot blur the control count.
        private void RunControl()
        {
            controlDone = true;
            int seenBefore = census.OutsideCountFor(-1), changedBefore = census.OutsideChangedCountFor(-1);
            bool results = true;
            for (int i = 0; i < ControlCalls; i++) results &= input.CallReachabilityEntryForTest(1) == 1;
            controlSeen = census.OutsideCountFor(-1) - seenBefore;
            controlChanged = census.OutsideChangedCountFor(-1) - changedBefore;
            NavalLog.Info($"REACHABILITY-CENSUS-CONTROL direct_calls={ControlCalls} seen={controlSeen} changed={controlChanged} results_ok={results}");
        }

        private void Log(string reason)
        {
            try
            {
                string control = controlSeen < 0 ? "pending" : $"{controlSeen}/{ControlCalls}";
                NavalLog.Info($"REACHABILITY-CENSUS reason={reason} {(census == null ? "bound=false" : census.Census)} " +
                    $"db650_answered={input.GroundRouteChecks} db650_passed_in_input={input.GroundRoutePassInInput} " +
                    $"db650_passed_outside={input.GroundRoutePassOutside} control_seen={control} control_changed={(controlChanged < 0 ? "pending" : controlChanged.ToString())}");
            }
            catch (Exception ex) { NavalLog.Once("reachability-census", "Reachability census line failed: " + ex, true); }
        }
    }
}
