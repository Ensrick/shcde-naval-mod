"""Validate R13 Fish fill stages and the flat two-tray layout."""

from pathlib import Path

from PIL import Image, ImageChops

ROOT = Path(__file__).resolve().parents[2]
REVIEW = ROOT / "art" / "fishing" / "review" / "round13"
NAMES = ("sparse_8_96x64.png", "half_16_96x64.png",
         "full_26_96x64.png", "two_trays_52_192x64.png")


def changed_pixels(first: Image.Image, second: Image.Image) -> int:
    a = first.convert("RGB")
    b = second.convert("RGB")
    diff = ImageChops.difference(a, b).load()
    return sum(max(diff[x, y]) > 20 for y in range(a.height) for x in range(a.width))


def main() -> None:
    stages = [Image.open(REVIEW / name).convert("RGBA") for name in NAMES]
    assert [im.size for im in stages] == [(96, 64)] * 3 + [(192, 64)]
    boxes = [im.getbbox() for im in stages]
    assert all(box is not None and box[0] > 4 and box[1] > 4 and
               box[2] < im.width - 4 and box[3] < im.height - 4
               for im, box in zip(stages, boxes)), boxes
    widths = [box[2] - box[0] for box in boxes]
    heights = [box[3] - box[1] for box in boxes]
    assert widths[:3] == [70, 70, 70] and 130 <= widths[3] <= 145, widths
    assert len(set(heights)) == 1, heights  # second tray grows outward, not up
    differences = [changed_pixels(stages[i], stages[i + 1]) for i in (0, 1)]
    assert min(differences) > 200, differences
    assert changed_pixels(stages[0], stages[2]) > 300
    print("R13 PASS", "widths", widths, "heights", heights,
          "visible color changes", differences, "no clipping")


if __name__ == "__main__":
    main()
