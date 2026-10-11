"""Read-only native food-stage comparison for low-profile R13 Fish art.

Firefly sprites are read locally from the installed game. The comparison
containing them stays in ignored art/fishing/review/; only our Fish art ships.
"""

from __future__ import annotations

import argparse
from pathlib import Path
import re
import sys

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
REVIEW = ROOT / "art" / "fishing" / "review" / "round13"
sys.path.insert(0, str(ROOT / "art" / "fishing" / "review" / "unitypy_deps"))
import UnityPy  # noqa: E402

FAMILIES = {
    "Bread": (1, 11, 22, 32),
    "Apples": (153, 155, 157, 160),
    "Cheese": (161, 166, 171, 176),
    "Meat": (177, 182, 187, 192),
}
FISH = (
    ("sparse_8_96x64.png", "8 modeled fish"),
    ("half_16_96x64.png", "16 modeled fish"),
    ("full_26_96x64.png", "26 modeled fish"),
    ("two_trays_52_192x64.png", "2 trays / 52 fish"),
)
ROW_NAMES = ("Low", "Growing", "High", "Abundant")
CENTERS = (160, 310, 460, 610, 808)
WIDTH, HEIGHT = 930, 800


def native_frames(game: Path) -> dict[int, Image.Image]:
    asset = game / "Stronghold Crusader Definitive Edition_Data" / "resources.assets"
    if not asset.is_file():
        raise FileNotFoundError(asset)
    wanted = {n for family in FAMILIES.values() for n in family}
    found = {}
    for obj in UnityPy.load(str(asset)).objects:
        if obj.type.name != "Sprite":
            continue
        match = re.fullmatch(r"anim_goods\s+(\d+)", obj.peek_name())
        if match and int(match.group(1)) in wanted:
            found[int(match.group(1))] = obj.read().image.convert("RGBA")
    if set(found) != wanted:
        raise RuntimeError(f"Missing food stages: {sorted(wanted - set(found))}")
    return found


def put(canvas: Image.Image, d: ImageDraw.ImageDraw, image: Image.Image,
        cx: int, floor: int, caption: str) -> None:
    canvas.alpha_composite(image, (cx - image.width // 2, floor - image.height))
    d.text((cx - len(caption) * 3, floor + 6), caption, fill=(189, 198, 176))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", type=Path, required=True)
    args = parser.parse_args()
    native = native_frames(args.game)
    fish = [Image.open(REVIEW / name).convert("RGBA") for name, _ in FISH]
    assert [im.size for im in fish] == [(96, 64)] * 3 + [(192, 64)]

    canvas = Image.new("RGBA", (WIDTH, HEIGHT), (51, 56, 48, 255))
    d = ImageDraw.Draw(canvas)
    d.rectangle((0, 0, WIDTH - 1, 55), fill=(28, 34, 28))
    d.text((15, 10), "GRANARY FOOD: FOUR VISUAL FILL TIERS AT ACTUAL SPRITE PIXELS",
           fill=(233, 227, 196))
    d.text((15, 30), "Native sprite families versus proposed low-profile Fish rows",
           fill=(190, 202, 178))
    for cx, name in zip(CENTERS, (*FAMILIES.keys(), "Fish candidate")):
        d.text((cx - len(name) * 3, 66), name, fill=(239, 231, 197))

    for row, label in enumerate(ROW_NAMES):
        floor = 220 + 160 * row
        d.line((0, floor + 31, WIDTH - 1, floor + 31), fill=(85, 91, 75))
        d.text((14, floor - 17), label, fill=(223, 221, 194))
        for cx, (_, frames) in zip(CENTERS[:4], FAMILIES.items()):
            number = frames[row]
            put(canvas, d, native[number], cx, floor, f"native frame {number}")
        put(canvas, d, fish[row], CENTERS[4], floor, FISH[row][1])

    d.text((14, 758), "Rows compare visual fill, not proven equal gameplay stock counts.",
           fill=(185, 195, 177))
    d.text((14, 776), "Native frames read locally; Fish trays are new 3D renders on the ground.",
           fill=(185, 195, 177))
    REVIEW.mkdir(parents=True, exist_ok=True)
    canvas.convert("RGB").save(REVIEW / "fish_vs_native_food_tiers_actual.png")
    canvas.resize((WIDTH * 2, HEIGHT * 2), Image.Resampling.NEAREST).convert("RGB").save(
        REVIEW / "fish_vs_native_food_tiers_2x.png")

    own = Image.new("RGBA", (930, 150), (51, 56, 48, 255))
    od = ImageDraw.Draw(own)
    od.text((14, 10), "FISH STOCK ON THE GROUND - 8 / 16 / 26 / 52 MODELED FISH",
            fill=(233, 227, 196))
    for cx, image, (_, caption) in zip((125, 335, 545, 785), fish, FISH):
        put(own, od, image, cx, 105, caption)
    own.resize((1860, 300), Image.Resampling.NEAREST).convert("RGB").save(
        REVIEW / "fish_ground_rows_r13.png")
    print(REVIEW / "fish_vs_native_food_tiers_actual.png")


if __name__ == "__main__":
    main()
