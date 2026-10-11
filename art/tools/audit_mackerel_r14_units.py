"""Check R14 complete-tray counts, transparent bounds, and pixel detail."""

from pathlib import Path
import re

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
REVIEW = ROOT / "art" / "fishing" / "review" / "round14"
NAMES = (
    "fish_1_unit_128x104.png",
    "fish_2_units_128x104.png",
    "fish_3_units_256x104.png",
    "fish_4_units_256x104.png",
)


def edge_energy(im: Image.Image) -> tuple[float, int]:
    pixels = im.convert("RGBA").load()
    width, height = im.size
    total = 0.0
    count = 0
    for y in range(1, height - 1):
        for x in range(1, width - 1):
            if min(pixels[x, y][3], pixels[x + 1, y][3], pixels[x, y + 1][3]) <= 245:
                continue
            at, across, below = pixels[x, y], pixels[x + 1, y], pixels[x, y + 1]
            total += sum(abs(at[k] - across[k]) + abs(at[k] - below[k]) for k in range(3)) / 6
            count += 1
    return total / count, count


def main() -> None:
    log = (REVIEW / "r14_render.log").read_text(errors="replace")
    counts = re.findall(r"FISH_R14 (\d+) units (\d+) fish", log)
    assert counts == [(str(n), str(26 * n)) for n in range(1, 5)], counts
    images = [Image.open(REVIEW / name).convert("RGBA") for name in NAMES]
    assert [im.size for im in images] == [(128, 104)] * 2 + [(256, 104)] * 2
    boxes = [im.getbbox() for im in images]
    assert all(box and min(box[0], box[1], im.width - box[2], im.height - box[3]) >= 10
               for im, box in zip(images, boxes)), boxes
    widths = [box[2] - box[0] for box in boxes]
    heights = [box[3] - box[1] for box in boxes]
    assert 85 <= widths[0] <= 100 and 45 <= heights[0] <= 55, (widths, heights)
    assert heights[1] > heights[0] and widths[2] > widths[1] and heights[3] == heights[2], (widths, heights)
    old = Image.open(ROOT / "art" / "fishing" / "round13" / "full_26_96x64.png")
    old_energy, _ = edge_energy(old)
    new_energy, opaque_pairs = edge_energy(images[0])
    assert new_energy > old_energy * 1.25 and opaque_pairs > 2500, (old_energy, new_energy, opaque_pairs)
    print("R14 PASS: 26 fish/tray; 1,2,3,4 trays; alpha bounds", boxes)
    print("Occupied width/height", list(zip(widths, heights)))
    print(f"Mean opaque RGB neighbor difference R13 {old_energy:.2f}, R14 {new_energy:.2f}; "
          "different native render sizes, so this is a detail indicator, not in-game QA")


if __name__ == "__main__":
    main()
