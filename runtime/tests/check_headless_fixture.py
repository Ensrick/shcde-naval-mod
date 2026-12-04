"""Source check for the native movement fixture (0.2.9.4, FWP-COINST-01 / APIShared #200 acceptance).

RED on 0.2.9.3 (392e429: Preview-only speech hook, direct Start-Process launch), GREEN on 0.2.9.4.
Usage: py -3 runtime/tests/check_headless_fixture.py
"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(rel):
    path = ROOT / rel
    return path.read_text(encoding="utf-8") if path.exists() else ""


launcher = read("test-headless.ps1")
speech = read("src/HeadlessSpeechObserver.cs")
bindings = read("src/HeadlessObserverBindings.cs")
fixture = read("src/HeadlessMovementTest.cs")
failures = []


def need(ok, text):
    if not ok:
        failures.append(text)


code = re.sub(r"<#.*?#>", "", launcher, flags=re.S)
need("Start-Process" not in code and "-batchmode" not in code,
     "test-headless.ps1 must not start the game itself (CONVENTIONS section 10)")
need("tools\\selftest\\run_headless.ps1" in code and "'-Scenario', 'N1'" in code and "'-GamePath'" in code,
     "the movement fixture must be delegated to the maintained runner's N1 scenario with -GamePath")
need("[string]$GameDir" in code, "test-headless.ps1 must take -GameDir")
need(speech.index("UnitVoiceObserverBinding.TryCreate") < speech.index("new Hook(") if "new Hook(" in speech and
     "UnitVoiceObserverBinding.TryCreate" in speech else False,
     "speech observer: UnitVoiceEvents first, the Preview GenerateSpeech hook only as fallback")
need("if (voices != null)" in speech and "return;" in speech.split("if (voices != null)")[1].split("}")[0],
     "with UnitVoiceEvents bound the Preview hook must not be installed")
need("object[] args = { ownerGuid, RegistrationId, null, callback, null, null, 0 };" in bindings,
     "UnitVoiceEvents registration must be Post-only (null Pre)")
need('Enum.Parse(binding.Scope, "AllQueries")' in bindings and "Getters<T>.ReturnRva(ref query) != Rva" in bindings,
     "broker observer: AllQueries, filtered to the target return RVA")
need(not re.search(r"Observe<T>\(ref T query\)[^}]*return\s+[^;]", bindings, re.S),
     "the broker observer returns nothing (cannot change a result)")
need("MoveStagerReturnRva = 0x195F4B" in fixture, "fixture targets the move stager return 0x195F4B")
stages = [fixture.find(f"if (stage == {n})") for n in (10, 30, 31, 32, 33, 2, 3)]
need(all(i >= 0 for i in stages) and stages == sorted(stages),
     "speech controls (stages 30-33) must run between the spawn (10) and the first ship order (2)")
need("stage = 30;" in fixture and "stage = 2; next = now + 2; return;" in fixture.split("if (stage == 33)")[1].split("if (stage == 2)")[0],
     "the spawn stage must go to the controls, and the controls back to the ship order")
for line in ("SPEECH-ROUTE", "SPEECH-CONTROL unit=archer", "SPEECH-CONTROL unit=catapult", "SPEECH-OBSERVABLE",
             "SPEECH-SHIP-ORDER", "SPEECH-LAND-ORDER", "BROKER-ROUTE"):
    need(line in fixture, "machine-readable trace line missing: " + line)
need("speech.Accepted" not in fixture, "the 0.2.9.3 Preview-only speech counters must be gone")
need("if (harnessDriven)" in fixture and "else Application.Quit();" in fixture,
     "under the harness the driver, not the fixture, ends the game")
need('ReachabilityRoute.StartsWith("sea reachability route: broker"' in fixture,
     "the broker observer may register only on Naval's broker route")
if failures:
    print("FAIL check_headless_fixture:\n  " + "\n  ".join(failures))
    raise SystemExit(1)
print("PASS check_headless_fixture: launch only through run_headless.ps1 N1 with -GameDir; UnitVoiceEvents Post-only "
      "speech observer with Preview fallback; AllQueries 0x195F4B broker observer; stock speech controls before the ship "
      "order; SPEECH-/BROKER- trace lines; harness-owned exit")
