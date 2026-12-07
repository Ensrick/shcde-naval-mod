"""Source check for FWP-COINST-01 (0.2.9.2, 0.2.9.3): the 0xE2610 entry detour exists only on the legacy route,
and the broker route also registers scope DispatcherCalleeBoolean when the loaded APIShared has it.

RED on 0.2.9.1 (51139a4: unconditional AddDetour at 0xE2610, no broker route) and on 0.2.9.2 (461af8b: no callee
scope), GREEN on 0.2.9.3 and later.
Usage: py -3 runtime/tests/check_pcl_broker_route.py
"""
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
nav = (ROOT / "src/ShipNativeNavigation.cs").read_text(encoding="utf-8")
plugin = (ROOT / "src/NavalPlugin.cs").read_text(encoding="utf-8")
route = (ROOT / "src/PclBrokerRoute.cs").read_text(encoding="utf-8") if (ROOT / "src/PclBrokerRoute.cs").exists() else ""
project = (ROOT / "ByzantineNaval.csproj").read_text(encoding="utf-8")
tests = (ROOT / "tests/PclBrokerRouteTests.cs").read_text(encoding="utf-8") if (ROOT / "tests/PclBrokerRouteTests.cs").exists() else ""
failures = []


def need(ok, text):
    if not ok:
        failures.append(text)


detours = re.findall(r"^(.*)\n(.*AddDetour\(connected, HookTarget\.FromRva\(0xE2610\).*)$", nav, re.M)
need(len(detours) == 1 and detours[0][0].strip() == "if (brokerRoute == null)",
     "0xE2610 AddDetour must be the single statement under `if (brokerRoute == null)`")
verifies = re.findall(r"^(.*)\n(.*Verify\(0xE2610,.*)$", nav, re.M)
need(len(verifies) == 1 and verifies[0][0].strip() == "if (brokerRoute == null)",
     "0xE2610 prologue Verify must run only on the legacy route")
need("brokerRoute?.Enable();" in nav and nav.index("Commit()") < nav.index("brokerRoute?.Enable();"),
     "broker registration must be enabled only after the hook transaction commits")
need("brokerRoute?.Dispose(); throw;" in nav, "a failed transaction must dispose the broker registration")
need('NavalLog.Info(ReachabilityRoute);' in nav and '"sea reachability route: broker (' in nav and
     '"sea reachability route: legacy 0xE2610 entry detour (broker unavailable: ' in nav,
     "one route line naming the active route must be logged")
need("native navigation extension: cursor target + scoped sea reachability; original input dispatcher retained" in nav,
     "the existing navigation line (rig acceptance grep) must stay unchanged")
for rva in ("0x459D0", "0x8C5F0", "0xDB650"):
    need(f"transaction.AddDetour(" in nav and f"HookTarget.FromRva({rva})" in nav, f"{rva} detour must remain")
need('[BepInDependency("APIShared_Serp", "0.85.0")]' in plugin,
     "the APIShared_Serp dependency (0.85.0+: Sol's versioned Fish saves read VersionedSaveLoad.MissionSessionId) also orders LibraryLoaded")
need("Pathfinding_Serp" not in re.sub(r"//[^\n]*", "", plugin),
     "0.2.11.1: no load-order dependency on SerpsMods Pathfinding (it moved Pathfinding ahead of Landscape themes, 0xD90D0)")
need('ContainsKey("Pathfinding_Serp")' in nav and 'EnumerateFiles(BepInEx.Paths.PluginPath, "Pathfinding.dll"' in nav and "PathfindingInstalled);" in nav and "otherOwnerInstalled" in route,
     "0.2.11.1: an installed SerpsMods Pathfinding counts as another broker owner without forcing the load order")
need('public const string Guid = "ByzantineNaval";' in plugin and 'NavalPlugin_Guid = "ByzantineNaval"' in tests,
     "plugin GUID and the test's restated owner GUID must match")
# Sol's Fish saves reference APIShared at compile time (0.85.0+); the broker route itself stays reflection-only, so
# an APIShared without PclReachabilityBroker still loads Naval on the legacy route.
for name, text in (("PclBrokerRoute.cs", route), ("ShipNativeNavigation.cs", nav)):
    code = re.sub(r'"[^"\n]*"', '""', re.sub(r"//[^\n]*", "", text))
    need("APIShared.Pathfinding" not in code and "using APIShared" not in code,
         name + " must bind the broker by reflection only (no compile-time APIShared.Pathfinding use)")
need('ScopeMember = "DispatcherBoolean"' in route and "AllQueries" not in route,
     "the broker route must register scope DispatcherBoolean and never AllQueries")
need('CalleeScopeMember = "DispatcherCalleeBoolean"' in route and
     'CalleeRegistrationId = "naval-ship-sea-reachability-callee"' in route and
     "binding.DispatcherCalleeBoolean, transform" in route,
     "the broker route must also register the same transform in scope DispatcherCalleeBoolean when present")
need("brokerRoute.Scopes" in nav, "the route line must name the registered scopes")
# 0.2.11 route rule and fallback warning (docs/RECONCILE_0.2.11_PLAN.md section 3, decided 2026-12-04).
need("if (binding.DispatcherCalleeBoolean == null && !foreign)" in route and "if (callee == null && !foreign)" in route
     and '"HasRegisteredForeignUnrestrictedTransform"' in route,
     "without both scopes the legacy route runs unless another owner holds the broker hook")
need('NavalLog.Warn("sea reachability FALLBACK: "' in nav and "refusal speech" in nav and "if (brokerRoute != null && !brokerRoute.HasCalleeScope)" in nav,
     "the DispatcherBoolean-only fallback logs a startup warning naming the speech regression")
version = json.loads((ROOT / "info.json").read_text(encoding="utf-8"))["Version"]
need(version == "0.2.11.4" and "<Version>0.2.11.4</Version>" in project and 'Version = "0.2.11.4"' in plugin,
     "version pins must all be 0.2.11.4")
if failures:
    print("FAIL check_pcl_broker_route:\n  " + "\n  ".join(failures))
    raise SystemExit(1)
print("PASS check_pcl_broker_route: 0xE2610 detour and prologue check only on the legacy route; broker scope DispatcherBoolean "
      "plus DispatcherCalleeBoolean when present; reflection-only broker binding; APIShared 0.85.0+ and Pathfinding load order; 0.2.11 fallback rule; route line logged; "
      "version 0.2.11.4")
