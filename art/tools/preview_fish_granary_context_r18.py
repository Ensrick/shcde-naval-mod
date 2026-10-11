"""Compare equal native food counts with the neat and limp Fish piles.

Firefly sprites are read locally and remain in the ignored review directory.
Only the original Fish asset is tracked; no native art is redistributed.
"""

from __future__ import annotations

import argparse
from pathlib import Path
import re
import sys

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
REVIEW = ROOT / "art" / "fishing" / "review"
sys.path.insert(0, str(REVIEW / "unitypy_deps"))
import UnityPy  # noqa: E402

NATIVE = {
    "Bread": (1, 2, 3, 4),
    "Apples": (153, 154, 155, 156),
    "Cheese": (161, 162, 163, 164),
    "Meat": (177, 178, 179, 180),
}
NEAT_FISH = (
    "fish_1_unit_128x104.png", "fish_2_units_128x119.png",
    "fish_3_units_128x134.png", "fish_4_units_128x157.png",
)
LIMP_FISH = (
    "fish_1_unit_128x104.png", "fish_2_units_128x119.png",
    "fish_3_units_128x134.png", "fish_4_units_128x157.png",
)


def native_frames(game: Path) -> dict[int, Image.Image]:
    asset = game / "Stronghold Crusader Definitive Edition_Data" / "resources.assets"
    wanted = {n for family in NATIVE.values() for n in family}
    found = {}
    for obj in UnityPy.load(str(asset)).objects:
        if obj.type.name != "Sprite":
            continue
        match = re.fullmatch(r"anim_goods\s+(\d+)", obj.peek_name())
        if match and int(match.group(1)) in wanted:
            found[int(match.group(1))] = obj.read().image.convert("RGBA")
    assert set(found) == wanted, sorted(wanted - set(found))
    return found


def place(canvas: Image.Image, art: Image.Image, cx: int, floor: int) -> None:
    canvas.alpha_composite(art, (cx - art.width // 2, floor - art.height))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", type=Path, required=True)
    game = parser.parse_args().game
    native = native_frames(game)
    old = [Image.open(REVIEW / "round17" / name).convert("RGBA") for name in NEAT_FISH]
    new = [Image.open(REVIEW / "round18" / name).convert("RGBA") for name in LIMP_FISH]
    widths = [im.getbbox()[2] - im.getbbox()[0] for im in (old[0], new[0])]
    assert widths == [58, 58], widths

    width, height = 1180, 880
    canvas = Image.new("RGBA", (width, height), (49, 54, 47, 255))
    draw = ImageDraw.Draw(canvas)
    draw.rectangle((0, 0, width - 1, 57), fill=(27, 33, 27))
    draw.text((16, 9), "GRANARY STOCK: EQUAL FOOD UNIT COUNTS AT ACTUAL SPRITE PIXELS",
              fill=(237, 229, 193))
    draw.text((16, 32), "Fish: 26 modeled mackerel per food unit, 13 limp fish in each compact rack.",
              fill=(197, 208, 186))
    centers = (125, 300, 475, 650, 845, 1050)
    labels = (*NATIVE.keys(), "Neat Fish", "Limp Fish")
    for cx, label in zip(centers, labels):
        draw.text((cx - len(label) * 3, 68), label, fill=(236, 229, 200))
    for row in range(4):
        floor = 220 + row * 186
        draw.line((0, floor + 30, width - 1, floor + 30), fill=(83, 91, 76))
        draw.text((12, floor - 20), f"{row + 1} food unit{'s' if row else ''}",
                  fill=(227, 222, 193))
        for cx, frames in zip(centers[:4], NATIVE.values()):
            frame = frames[row]
            place(canvas, native[frame], cx, floor)
            draw.text((cx - 25, floor + 5), f"frame {frame}", fill=(179, 194, 174))
        place(canvas, old[row], centers[4], floor)
        place(canvas, new[row], centers[5], floor)
        draw.text((centers[4] - 28, floor + 5), f"{(row + 1) * 26} fish",
                  fill=(207, 216, 186))
        draw.text((centers[5] - 28, floor + 5), f"{(row + 1) * 26} fish",
                  fill=(207, 216, 186))
    draw.text((16, height - 19),
              "Both Fish variants are 58px wide; the new one has curved bodies and a less orderly heap.",
              fill=(188, 202, 178))
    output = REVIEW / "round18" / "fish_limp_vs_native_equal_units.png"
    canvas.convert("RGB").save(output)
    canvas.resize((width * 2, height * 2), Image.Resampling.NEAREST).convert("RGB").save(
        REVIEW / "round18" / "fish_limp_vs_native_equal_units_2x.png")
    print(output)


if __name__ == "__main__":
    main()
