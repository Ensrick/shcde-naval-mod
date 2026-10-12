"""Read-only source check for U-37: a ship is never placed for a player the local client is not.

    py -3 runtime/tests/check_ship_spawn_owner.py [<repo root to check>]

0.2.8 (runtime/src/ShipPlacement.cs:187) clamped with Math.Max(1, GetLocalPlayerId()), so a local id
of -1 (SE: no local slot) spawned a ship owned by player 1. ShipPlacement.TrySpawn must resolve the
owner through ShipSpawnOwner.TryResolve and return before CreateUnitWorld when that fails. The rules
themselves are tested in ShipSpawnOwnerTests.cs (offline suite). Also pins the player range to SE
v2.14.1 and lists every GetLocalPlayerId caller, so a new caller has to be reviewed for -1.
"""

from pathlib import Path
import re
import subprocess
import sys


ROOT = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else Path(__file__).resolve().parents[2]
SRC = ROOT / "runtime/src"
SE_REPO = Path(__file__).resolve().parents[3] / "shcde-script-extender"


def body(text, signature):
    start = text.index(signature)
    i = text.index("{", start)
    depth = 0
    for j in range(i, len(text)):
        depth += {"{": 1, "}": -1}.get(text[j], 0)
        if depth == 0:
            return text[i:j + 1]
    raise AssertionError("unbalanced braces after " + signature)


spawn = body((SRC / "ShipPlacement.cs").read_text(encoding="utf-8"), "private void TrySpawn(")
assert "Math.Max" not in spawn, "TrySpawn clamps the owner (Math.Max): local id -1 becomes player 1 (U-37)"
resolve = re.search(r"if\s*\(\s*!\s*ShipSpawnOwner\.TryResolve\(\s*player\s*,\s*local\s*,\s*out\s+int\s+owner\s*\)\s*\)\s*\{(?P<b>.*?\breturn\s*;)\s*\}", spawn, re.S)
assert resolve, "TrySpawn must refuse through ShipSpawnOwner.TryResolve(player, local, out int owner)"
assert re.search(r"NavalLog\.\w+\(", resolve["b"]) and re.search(r"\breturn\s*;", resolve["b"]), \
    "the refusal must log one line and return"
create = spawn.index("CreateUnitWorld(")
assert resolve.start() < create, "the owner must be resolved before CreateUnitWorld"
assigns = re.findall(r"\bplayer\s*=(?!=)\s*([^;]+);", spawn)
assert assigns == ["owner"], f"player may only be set from the resolved owner, found {assigns}"
local = re.search(r"int\s+local\s*=\s*ShipSpawnOwner\.IsPlayer\(\s*player\s*\)\s*\?\s*player\s*:\s*"
                  r"GamePlayerManagerAPI\.Instance\.GetLocalPlayerId\(\)\s*;", spawn)
assert local and local.start() < resolve.start(), "local must be the requested player or the SE local id"

owner = (SRC / "ShipSpawnOwner.cs").read_text(encoding="utf-8")
assert re.search(r"FirstPlayer\s*=\s*1\s*,\s*LastPlayer\s*=\s*8\s*;", owner), "ShipSpawnOwner range is not 1..8"
se = subprocess.run(["git", "-C", str(SE_REPO), "show", "v2.14.1:src/SHCDESE.BepInEx/API/GamePlayerManagerAPI.cs"],
                    capture_output=True)
assert se.returncode == 0, "SE tag v2.14.1 not readable; run git fetch upstream --tags in " + str(SE_REPO)
se_text = se.stdout.decode("utf-8-sig")
assert "public const int MAX_PLAYERS = 8;" in se_text and "return playerId > 0 && playerId <= MAX_PLAYERS;" in se_text, \
    "SE v2.14.1 IsPlayerIdValid no longer means 1..8"

# Every caller as reviewed for U-37 (2026-10-11): range-checked, compared with a unit or event owner,
# or (ShipPlacement) resolved by ShipSpawnOwner. A new caller fails here until it is reviewed.
REVIEWED = {
    "FishingBuildButton.cs": 1,      # CanAfford range-checks 1..8 (FishingPlacementAction.cs)
    "FishingGranaryPanel.cs": 1,     # range check on the next line
    "FishingMarketPanel.cs": 1,      # Available() range check
    "FishingPlacementAction.cs": 3,  # Begin -> CanAfford range; two event owner comparisons
    "ShipCommands.cs": 1,            # range check on the next line
    "ShipNativeNavigation.cs": 1,    # compared with each selected ship's owner
    "ShipPlacement.cs": 2,           # hotkey passes it to TrySpawn, which resolves it (above)
}
found = {}
for source in sorted(SRC.glob("*.cs")):
    n = source.read_text(encoding="utf-8").count("GetLocalPlayerId(")
    if n:
        found[source.name] = n
assert found == REVIEWED, f"GetLocalPlayerId callers changed; review each for -1, then update REVIEWED: {found}"
print("PASS ship spawn owner: no clamp, refusal before CreateUnitWorld, SE v2.14.1 range 1..8, "
      f"{sum(found.values())} GetLocalPlayerId callers in {len(found)} files as reviewed; live hotkey unverified")
