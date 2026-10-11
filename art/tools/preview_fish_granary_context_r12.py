"""Compare R12 Fish stock and stack stages against locally read native food art.

Native Firefly sprites and composites remain ignored under art/fishing/review/.
No game launch, modification, or art replacement is performed.
"""

from __future__ import annotations

import argparse
from pathlib import Path
import sys

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "art" / "tools"))
from preview_fish_granary_context import native_foods  # noqa: E402

REVIEW = ROOT / "art" / "fishing" / "review" / "round12"


def load(name: str) -> Image.Image:
    image = Image.open(REVIEW / name).convert("RGBA")
    assert image.getbbox(), name
    return image


def draw_sprite(canvas: Image.Image, d: ImageDraw.ImageDraw, cx: int,
                floor: int, label: str, sprite: Image.Image) -> None:
    d.ellipse((cx - 42, floor - 9, cx + 42, floor + 3), fill=(35, 40, 35),
              outline=(78, 80, 67))
    canvas.alpha_composite(sprite, (cx - sprite.width // 2, floor - sprite.height))
    d.text((cx - len(label) * 3, floor + 14), label, fill=(232, 227, 204))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", type=Path, required=True)
    args = parser.parse_args()
    native = native_foods(args.game)
    old = Image.open(ROOT / "art/fishing/round10/granary_full_64x32.png").convert("RGBA")
    single = load("single_sharp_96x64.png")
    double = load("double_sharp_96x100.png")
    triple = load("triple_sharp_96x136.png")

    # Every sprite is composited at its exact file dimensions. A second 2x
    # nearest-neighbour copy is for screen reading only; it changes no art.
    canvas = Image.new("RGBA", (930, 410), (51, 56, 48, 255))
    d = ImageDraw.Draw(canvas)
    d.rectangle((0, 0, 929, 29), fill=(29, 34, 29))
    d.text((15, 9), "GRANARY FOOD PILES - ACTUAL SPRITE PIXELS - LOCAL MOCKUP", fill=(231, 224, 195))
    d.text((15, 41), "Native foods", fill=(218, 213, 180))
    d.text((540, 41), "Fish before / proposed larger Fish", fill=(218, 213, 180))
    for cx, label, sprite in (
        (86, "Bread", native[3]),
        (202, "Apples", native[155]),
        (318, "Cheese", native[163]),
        (434, "Meat", native[184]),
        (575, "R10", old),
        (697, "R12 1 tray", single),
        (839, "R12 3 trays", triple),
    ):
        draw_sprite(canvas, d, cx, 204, label, sprite)
    d.line((0, 240, 929, 240), fill=(29, 34, 29), width=2)
    d.text((15, 253), "Fish visual stock stages - same native pixel density", fill=(218, 213, 180))
    for cx, label, sprite in (
        (335, "1 tray / 26 fish", single),
        (476, "2 trays / 52 fish", double),
        (617, "3 trays / 78 fish", triple),
    ):
        draw_sprite(canvas, d, cx, 371, label, sprite)
    d.text((15, 398), "Concept preview: stock thresholds and native world-pile integration are still open.", fill=(171, 184, 162))
    path = REVIEW / "fish_granary_context_r12_actual.png"
    canvas.convert("RGB").save(path)
    canvas.resize((1860, 820), Image.Resampling.NEAREST).convert("RGB").save(
        REVIEW / "fish_granary_context_r12_2x.png")

    stages = Image.new("RGBA", (440, 230), (50, 56, 48, 255))
    sd = ImageDraw.Draw(stages)
    sd.text((15, 12), "FISH GRANARY STOCK - PROPOSED 1 / 2 / 3 TRAY STAGES", fill=(230, 224, 195))
    for cx, label, sprite in (
        (95, "26 fish", single), (220, "52 fish", double), (345, "78 fish", triple),
    ):
        draw_sprite(stages, sd, cx, 190, label, sprite)
    stages.resize((880, 460), Image.Resampling.NEAREST).convert("RGB").save(
        REVIEW / "fish_stock_stages_r12.png")
    print(path)


if __name__ == "__main__":
    main()
