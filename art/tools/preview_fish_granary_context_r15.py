"""Compare compact vertical R15 Fish trays to native foods, without exporting native art.

The native frame numbers are visual references, not verified food-unit mappings.
The output stays in ignored review/ because it contains read-only Firefly art.
"""

from __future__ import annotations

import argparse
from pathlib import Path
import sys

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "art" / "tools"))
from preview_fish_granary_context_r13 import FAMILIES, native_frames  # noqa: E402

REVIEW = ROOT / "art" / "fishing" / "review" / "round15"
FISH_NAMES = (
    "fish_1_unit_128x104.png",
    "fish_2_units_128x116.png",
    "fish_3_units_128x128.png",
    "fish_4_units_128x148.png",
)


def put(canvas: Image.Image, art: Image.Image, x: int, floor: int) -> None:
    canvas.alpha_composite(art, (x - art.width // 2, floor - art.height))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", type=Path, required=True)
    args = parser.parse_args()
    native = native_frames(args.game)
    fish = [Image.open(REVIEW / name).convert("RGBA") for name in FISH_NAMES]
    width, height = 1100, 865
    canvas = Image.new("RGBA", (width, height), (49, 54, 47, 255))
    draw = ImageDraw.Draw(canvas)
    draw.rectangle((0, 0, width - 1, 57), fill=(27, 33, 27))
    draw.text((14, 10), "GRANARY FISH: ONE COMPLETE 26-MACKEREL TRAY PER FOOD UNIT",
              fill=(234, 229, 196))
    draw.text((14, 32), "Native art shown at actual pixels as a visual reference; stock counts are not equated.",
              fill=(190, 202, 179))
    centers = (132, 300, 468, 636, 894)
    for cx, name in zip(centers, (*FAMILIES.keys(), "Fish candidate")):
        draw.text((cx - len(name) * 3, 67), name, fill=(240, 231, 200))
    for row in range(4):
        floor = 225 + 170 * row
        draw.line((0, floor + 34, width - 1, floor + 34), fill=(79, 87, 74))
        draw.text((12, floor - 18), f"{row + 1} Fish unit{'s' if row else ''}",
                  fill=(234, 228, 197))
        for cx, frames in zip(centers[:4], FAMILIES.values()):
            frame = frames[row]
            put(canvas, native[frame], cx, floor)
            draw.text((cx - 28, floor + 7), f"frame {frame}", fill=(180, 195, 178))
        put(canvas, fish[row], centers[4], floor)
        draw.text((centers[4] - 64, floor + 7),
                  f"{row + 1} tray{'s' if row else ''} / {(row + 1) * 26} fish",
                  fill=(210, 217, 184))
    draw.text((14, height - 35), "Native rows show chosen visual stages only, not matching food quantities.",
              fill=(182, 193, 177))
    draw.text((14, height - 18), "Fish trays are new renders; no game stock art or native files were changed.",
              fill=(182, 193, 177))
    canvas.convert("RGB").save(REVIEW / "fish_vs_native_foods_actual.png")
    canvas.resize((width * 2, height * 2), Image.Resampling.NEAREST).convert("RGB").save(
        REVIEW / "fish_vs_native_foods_2x.png")
    own = Image.new("RGBA", (680, 230), (49, 54, 47, 255))
    od = ImageDraw.Draw(own)
    od.text((15, 10), "FISH STOCK: 26 FISH IN EVERY TRAY, ONE TRAY PER UNIT", fill=(234, 229, 196))
    for cx, art, row in zip((95, 255, 415, 575), fish, range(4)):
        put(own, art, cx, 190)
        od.text((cx - 38, 202), f"{row + 1} unit{'s' if row else ''}", fill=(210, 217, 184))
    own.convert("RGB").save(REVIEW / "fish_units_on_ground.png")
    print(REVIEW / "fish_vs_native_foods_actual.png")


if __name__ == "__main__":
    main()
