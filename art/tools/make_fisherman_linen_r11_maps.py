"""Turn the AI linen scan into matching repeatable albedo and height maps.

The image model supplies the material detail. This deterministic finishing pass
closes the generated scan's non-matching borders and derives bump from the same
weave, so raised fibres remain registered to their colors.
"""

from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter


materials = Path(__file__).resolve().parents[1] / "fishing" / "materials"
source = materials / "fisherman_worn_linen_r11_ai_source.png"
albedo = materials / "fisherman_worn_linen_r11_albedo.png"
height = materials / "fisherman_worn_linen_r11_height.png"
wear = materials / "fisherman_worn_linen_r11_wear.png"

with Image.open(source) as scan:
    scan = scan.convert("RGB").resize((1024, 1024), Image.Resampling.LANCZOS)
    pixels = np.asarray(scan, dtype=np.float32).copy()


def close_borders(image: np.ndarray, width: int = 72) -> np.ndarray:
    """Feather each opposite edge to their shared seam color."""
    image = image.copy()
    left, right = image[:, 0].copy(), image[:, -1].copy()
    common = (left + right) * 0.5
    for i in range(width):
        weight = (1.0 - i / width) ** 2
        image[:, i] += (common - left) * weight
        image[:, -1 - i] += (common - right) * weight
    top, bottom = image[0].copy(), image[-1].copy()
    common = (top + bottom) * 0.5
    for i in range(width):
        weight = (1.0 - i / width) ** 2
        image[i] += (common - top) * weight
        image[-1 - i] += (common - bottom) * weight
    image = np.clip(image, 0, 255)
    assert np.max(np.abs(image[:, 0] - image[:, -1])) < 0.01
    assert np.max(np.abs(image[0] - image[-1])) < 0.01
    return image


pixels = close_borders(pixels)
albedo_image = Image.fromarray(pixels.astype(np.uint8), "RGB")
albedo_image.save(albedo, optimize=True)

# Coarse fibres and the smaller uneven yarn remain in register with color.
# Broad lighting-like variation is removed so bump responds to weave, not stains.
gray = np.asarray(albedo_image.convert("L"), dtype=np.float32)
blur_fine = np.asarray(albedo_image.convert("L").filter(ImageFilter.GaussianBlur(2.2)), dtype=np.float32)
blur_broad = np.asarray(albedo_image.convert("L").filter(ImageFilter.GaussianBlur(22)), dtype=np.float32)
micro = gray - blur_fine
medium = blur_fine - blur_broad
bump = np.clip(128 + 2.0 * micro + 0.48 * medium, 16, 239)
bump = close_borders(bump)
height_image = Image.fromarray(bump.astype(np.uint8), "L")
height_image.save(height, optimize=True)

# Large faded/abraded areas from the same AI scan, separated from individual
# threads so the shirt reads as worn even when the weave is below sprite size.
soft = np.asarray(albedo_image.convert("L").filter(ImageFilter.GaussianBlur(42)), dtype=np.float32)
wear_pixels = np.clip(128 + (soft - np.median(soft)) * 15.0, 12, 244)
wear_pixels = close_borders(wear_pixels)
wear_image = Image.fromarray(wear_pixels.astype(np.uint8), "L")
wear_image.save(wear, optimize=True)

for path, image in ((albedo, albedo_image), (height, height_image), (wear, wear_image)):
    data = np.asarray(image, dtype=np.int16)
    assert data.shape[:2] == (1024, 1024)
    assert np.max(np.abs(data[:, 0] - data[:, -1])) <= 1
    assert np.max(np.abs(data[0] - data[-1])) <= 1
    print("LINEN_MAP", path.name, path.stat().st_size, "bytes")
