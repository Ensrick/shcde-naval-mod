"""Local visual mockup of the Fish stock tile beside installed Granary foods.

The native sprites are read from the author's installed game at run time.  The
composite stays under ignored art/fishing/review/; never ship Firefly artwork.
Requires Pillow and UnityPy (local review dependencies), and does not open game.
"""

from __future__ import annotations

import argparse
from pathlib import Path
import re
import sys

from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[2]
REVIEW = ROOT / "art" / "fishing" / "review"
sys.path.insert(0, str(REVIEW / "unitypy_deps"))
import UnityPy  # noqa: E402


def native_foods(game: Path) -> dict[int, Image.Image]:
    asset = game / "Stronghold Crusader Definitive Edition_Data" / "resources.assets"
    if not asset.is_file():
        raise FileNotFoundError(asset)
    wanted = {3, 155, 163, 184}  # Bread, apples, cheese, meat in anim_goods.
    found = {}
    for obj in UnityPy.load(str(asset)).objects:
        if obj.type.name != "Sprite":
            continue
        match = re.fullmatch(r"anim_goods\s+(\d+)", obj.peek_name())
        if match and int(match.group(1)) in wanted:
            found[int(match.group(1))] = obj.read().image.convert("RGBA")
    if set(found) != wanted:
        raise RuntimeError(f"Installed food sprite set changed: {sorted(found)}")
    return found


def draw() -> Path:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", type=Path, required=True)
    args = parser.parse_args()
    native = native_foods(args.game)
    fish = Image.open(ROOT / "art/fishing/round10/granary_full_64x32.png").convert("RGBA")
    low = Image.open(ROOT / "art/fishing/round10/granary_low_64x32.png").convert("RGBA")
    mid = Image.open(ROOT / "art/fishing/round10/granary_mid_64x32.png").convert("RGBA")
    if (fish.size, low.size, mid.size) != ((64, 32),) * 3:
        raise RuntimeError("Fish stock tile dimensions changed")

    # Simple neutral ground makes relative native-pixel dimensions readable;
    # this is deliberately not presented as a game screenshot.
    canvas = Image.new("RGBA", (600, 254), (52, 56, 48, 255))
    d = ImageDraw.Draw(canvas)
    d.rectangle((0, 0, 599, 27), fill=(28, 33, 29))
    d.text((12, 8), "GRANARY STOCK • ACTUAL SPRITE PIXELS / VISUAL MOCKUP", fill=(226, 222, 194))
    d.line((0, 198, 599, 198), fill=(31, 35, 30), width=2)
    piles = [
        ("Bread", native[3]),
        ("Apples", native[155]),
        ("Cheese", native[163]),
        ("Meat", native[184]),
        ("Fish", fish),
    ]
    for i, (name, sprite) in enumerate(piles):
        cx = 70 + i * 115
        # All bottoms share the same floor datum; no rescaling of source art.
        d.ellipse((cx - 37, 178, cx + 37, 199), fill=(36, 40, 35), outline=(76, 78, 65))
        canvas.alpha_composite(sprite, (cx - sprite.width // 2, 190 - sprite.height))
        d.text((cx - 22, 210), name, fill=(238, 236, 217))
    d.text((12, 237), "Fish: 26 mackerel on the approved salt-lined tray; native foods read locally from game assets.", fill=(177, 186, 165))

    output = REVIEW / "fish_granary_native_comparison.png"
    output.parent.mkdir(parents=True, exist_ok=True)
    canvas.resize((1200, 508), Image.Resampling.NEAREST).convert("RGB").save(output)
    return output


if __name__ == "__main__":
    print(draw())
