"""Read-only pinned UI contract for the Fish Market candidate.

This checks the installed game/SE files used by the Fish projection. It does
not execute Noesis or prove a live click reaches the mod's Fish command.
"""

from pathlib import Path
import hashlib
import json
import re
import sys

from PIL import Image


ROOT = Path(__file__).resolve().parents[2]
GAME = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(
    r"C:\Program Files (x86)\Steam\steamapps\common\Stronghold Crusader Definitive Edition"
)
MANAGED = GAME / "Stronghold Crusader Definitive Edition_Data/Managed/Assembly-CSharp.dll"
XAML = GAME / "BepInEx/plugins/000shcdese/Override/Assets/GUI/XAMLResources/HUD_Buildings.xaml"
PINNED = {
    MANAGED: "bc8b6a395f01d48557db413600c8dd8d1fdfd3abdf97bfbbb68a3c56b04fd789",
    XAML: "2fc64ba15eed1db69aeae846379c0d2dff24b1df4dd1c070ab0c24cbd34a90c2",
}
for path, expected in PINNED.items():
    actual = hashlib.sha256(path.read_bytes()).hexdigest()
    assert actual == expected, f"Native UI changed: {path}: {actual}"
xaml = XAML.read_text(encoding="utf-8-sig")
controls = (
    "TradingFoodPanel", "TradingPricesPanel", "TradingTradePanel", "TradeBread", "BreadPrice",
    "TradePrevGood", "TradeNextGood", "TradeBuy", "TradeSell", "Trade_GoTo_Auto",
)
for name in controls:
    assert f'Name="{name}"' in xaml, name
for binding in ("ButtonNewTradeGoodsTypeCommand", "ButtonCycleTradeGoodsTypeCommand", "ButtonBuySellCommand"):
    assert binding in xaml, binding
# FWP-D1-02 (0.2.8): Assembly-CSharp is loaded from memory because the SE KillSwitch preloader
# targets it (its Patch body is empty, SE v2.14.1 KillSwitchPatcher.cs:160; the BepInEx side is
# unverified), so a game type's Assembly.Location is empty in game and 0.2.7 failed with "Path is empty".
# The pin above is for the on-disk Managed file; the panel must hash exactly that file.
for source in sorted((ROOT / "runtime/src").glob("*.cs")):
    assert "Assembly.Location" not in source.read_text(encoding="utf-8"), \
        f"{source.name}: Assembly.Location is empty for an assembly patched in memory"
panel = (ROOT / "runtime/src/FishingMarketPanel.cs").read_text(encoding="utf-8")
assert 'System.IO.Path.Combine(global::BepInEx.Paths.ManagedPath,"Assembly-CSharp.dll")' in panel, \
    "FishingMarketPanel must hash the on-disk Managed/Assembly-CSharp.dll"
normal = ROOT / "runtime/assets/fish_market_normal.png"
hover = ROOT / "runtime/assets/fish_market_hover.png"
with Image.open(normal) as image:
    assert image.size == (48, 32) and image.mode == "RGBA"
with Image.open(hover) as image:
    assert image.size == (48, 32) and image.mode == "RGBA"
for name in ("granary_low_64x32.png", "granary_mid_64x32.png", "granary_full_64x32.png"):
    with Image.open(ROOT / "art/fishing/round10" / name) as image:
        assert image.size == (64, 32), name
version = json.loads((ROOT / "runtime/info.json").read_text())["Version"]
assert version == "0.2.11.3"
print("PASS Fish native UI contract, on-disk assembly hash source, food art dimensions and candidate version; live GUI unverified")
