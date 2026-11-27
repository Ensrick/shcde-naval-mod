"""Read-only source check for N-15: ordinary arrows deal no damage to ships.

    py -3 runtime/tests/check_ship_arrow_guard.py [<repo root to check>]

RED on 0.2.9 and earlier (no projectile-damage subscription). GREEN when ShipController subscribes
UnitR3EventHooks.OnUnitTakeProjectileDamageEx, its handler acts only in the Pre phase on a registered
ship (TryGetShip) outside multiplayer, decides through ShipArrowGuard.Blocks and writes 0 only after
that decision, and ShipArrowGuard matches only SE ProjectileType.ArcherArrow (0x1).
"""
from pathlib import Path
import re
import sys

ROOT = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else Path(__file__).resolve().parents[2]
SRC = ROOT / "runtime/src"
failures = []
controller = (SRC / "ShipController.cs").read_text(encoding="utf-8")
if "UnitR3EventHooks.OnUnitTakeProjectileDamageEx.Observable.Subscribe" not in controller:
    failures.append("ShipController does not subscribe OnUnitTakeProjectileDamageEx")
m = re.search(r"private void OnShipProjectileDamage\(UnitTakeDamageByProjectileExEventArgs args\)\s*\{(.*?)\n        \}", controller, re.S)
if not m:
    failures.append("OnShipProjectileDamage handler missing")
else:
    body = m.group(1)
    order = [body.find(s) for s in ("EventHookPhase.Pre", "TryGetShip(", "IsMultiplayerGame()", "ShipArrowGuard.Blocks(", "args.Damage = 0;")]
    if -1 in order or order != sorted(order):
        failures.append("handler must check Pre, ship, multiplayer and the guard before writing 0: " + str(order))
    if body.count("args.Damage =") != 1:
        failures.append("handler writes Damage more than once")
guard = SRC / "ShipArrowGuard.cs"
if not guard.is_file():
    failures.append("ShipArrowGuard.cs missing")
else:
    g = guard.read_text(encoding="utf-8")
    if not re.search(r"ArcherArrow\s*=\s*0x1;", g) or "projectileType == ArcherArrow" not in g:
        failures.append("ShipArrowGuard must match only ProjectileType.ArcherArrow (0x1)")
for f in failures:
    print("FAIL " + f)
print(("PASS" if not failures else "FAIL") + " N-15 ship arrow guard source check: " + str(ROOT))
sys.exit(0 if not failures else 1)
