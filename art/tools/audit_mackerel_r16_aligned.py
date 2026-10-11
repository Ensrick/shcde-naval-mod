"""Check R16 aligned trays, 26-fish counts, transparent bounds, and footprint."""

from pathlib import Path
import re

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
REVIEW = ROOT / "art" / "fishing" / "review" / "round16"
NAMES = (
    "fish_1_unit_128x104.png",
    "fish_2_units_128x116.png",
    "fish_3_units_128x128.png",
    "fish_4_units_128x148.png",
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
    log = (REVIEW / "r16_render.log").read_text(errors="replace")
    counts = re.findall(r"FISH_R16 (\d+) units (\d+) fish", log)
    assert counts == [(str(n), str(26 * n)) for n in range(1, 5)], counts
    images = [Image.open(REVIEW / name).convert("RGBA") for name in NAMES]
    assert [im.size for im in images] == [(128, 104), (128, 116), (128, 128), (128, 148)]
    boxes = [im.getbbox() for im in images]
    assert all(box and min(box[0], box[1], im.width - box[2], im.height - box[3]) >= 10
               for im, box in zip(images, boxes)), boxes
    widths = [box[2] - box[0] for box in boxes]
    heights = [box[3] - box[1] for box in boxes]
    assert 85 <= widths[0] <= 100 and 45 <= heights[0] <= 55, (widths, heights)
    assert heights == sorted(heights) and len(set(heights)) == 4, (widths, heights)
    assert [box[0] for box in boxes] == [boxes[0][0]] * 4, boxes
    assert widths == [widths[0]] * 4, widths  # no stair-step drift or wider ground footprint
    assert widths[3] <= 110, widths  # stay in one bin-sized footprint
    previous = Image.open(ROOT / "art" / "fishing" / "round14" / "fish_4_units_256x104.png")
    previous_box = previous.getbbox()
    assert widths[3] < (previous_box[2] - previous_box[0]) * .65
    old = Image.open(ROOT / "art" / "fishing" / "round13" / "full_26_96x64.png")
    old_energy, _ = edge_energy(old)
    new_energy, opaque_pairs = edge_energy(images[0])
    assert new_energy > old_energy * 1.25 and opaque_pairs > 2500, (old_energy, new_energy, opaque_pairs)
    print("R16 PASS: 26 fish/tray; 1,2,3,4 aligned trays; alpha bounds", boxes)
    print("Occupied width/height", list(zip(widths, heights)))
    print(f"Mean opaque RGB neighbor difference R13 {old_energy:.2f}, R16 {new_energy:.2f}; "
          "different native render sizes, so this is a detail indicator, not in-game QA")


if __name__ == "__main__":
    main()
