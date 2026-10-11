"""Check R12 stock-stage sizing, clipping, transparency and sharper filtering."""

from pathlib import Path

from PIL import Image, ImageChops, ImageFilter


ROOT = Path(__file__).resolve().parents[2]
REVIEW = ROOT / "art" / "fishing" / "review" / "round12"
NAMES = (
    "single_sharp_96x64.png",
    "double_sharp_96x100.png",
    "triple_sharp_96x136.png",
)


def edge_energy(image: Image.Image) -> float:
    rgb = image.convert("RGB")
    diff = ImageChops.difference(rgb, rgb.filter(ImageFilter.GaussianBlur(.8))).convert("L")
    alpha_pixels = image.getchannel("A").load()
    detail_pixels = diff.load()
    values = [detail_pixels[x, y] for y in range(image.height) for x in range(image.width)
              if alpha_pixels[x, y] > 128]
    return sum(values) / len(values)


def main() -> None:
    images = [Image.open(REVIEW / name).convert("RGBA") for name in NAMES]
    bounds = [image.getbbox() for image in images]
    assert [image.size for image in images] == [(96, 64), (96, 100), (96, 136)]
    assert all(box and box[0] >= 4 and box[2] <= 92 and
               box[1] >= 4 and box[3] <= image.height - 4
               for box, image in zip(bounds, images)), bounds
    widths = [box[2] - box[0] for box in bounds]
    heights = [box[3] - box[1] for box in bounds]
    assert max(widths) - min(widths) <= 2, widths
    assert heights[0] < heights[1] < heights[2], heights

    soft = Image.open(REVIEW / "single_soft_96x64.png").convert("RGBA")
    sharp = images[0]
    soft_energy, sharp_energy = edge_energy(soft), edge_energy(sharp)
    assert sharp_energy >= soft_energy * 1.05, (soft_energy, sharp_energy)
    original = Image.open(ROOT / "art/fishing/round10/granary_full_64x32.png")
    original_width = original.getbbox()[2] - original.getbbox()[0]
    assert widths[0] > original_width * 1.4, (original_width, widths[0])

    print("R12 PASS", "R10/R12 widths", original_width, widths,
          "R12 heights", heights,
          "edge energy", round(soft_energy, 2), round(sharp_energy, 2),
          "all stages inside canvas")


if __name__ == "__main__":
    main()
