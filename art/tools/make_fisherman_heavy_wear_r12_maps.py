"""Finish four AI-authored, distance-readable outfit materials for Blender.

The generated images supply the visible broad worn areas. This pass only
resizes, closes opposite tile borders, and derives registered height maps
from the same imagery; it does not invent decorative marks in code.
"""

from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter


materials = Path(__file__).resolve().parents[1] / "fishing" / "materials"
names = ("tunic", "trousers", "hood", "boots")


def close_borders(image, width=72):
    image = image.copy()
    left, right = image[:, 0].copy(), image[:, -1].copy()
    shared = (left + right) * 0.5
    for offset in range(width):
        blend = (1.0 - offset / width) ** 2
        image[:, offset] += (shared - left) * blend
        image[:, -1 - offset] += (shared - right) * blend
    top, bottom = image[0].copy(), image[-1].copy()
    shared = (top + bottom) * 0.5
    for offset in range(width):
        blend = (1.0 - offset / width) ** 2
        image[offset] += (shared - top) * blend
        image[-1 - offset] += (shared - bottom) * blend
    image = np.clip(image, 0, 255)
    assert np.max(np.abs(image[:, 0] - image[:, -1])) < 0.01
    assert np.max(np.abs(image[0] - image[-1])) < 0.01
    return image


for name in names:
    source = materials / f"fisherman_r12_{name}_ai.png"
    albedo_path = materials / f"fisherman_r12_{name}_albedo.png"
    height_path = materials / f"fisherman_r12_{name}_height.png"
    with Image.open(source) as source_image:
        source_image = source_image.convert("RGB").resize((1024, 1024), Image.Resampling.LANCZOS)
    albedo_array = close_borders(np.asarray(source_image, dtype=np.float32))
    albedo = Image.fromarray(albedo_array.astype(np.uint8), "RGB")
    albedo.save(albedo_path, optimize=True)

    # Remove broad color stains from height: the fibre and worn patch borders
    # get relief, whereas a dark dye blotch must not look like a deep dent.
    gray_image = albedo.convert("L")
    gray = np.asarray(gray_image, dtype=np.float32)
    fine = np.asarray(gray_image.filter(ImageFilter.GaussianBlur(2.4)), dtype=np.float32)
    medium = np.asarray(gray_image.filter(ImageFilter.GaussianBlur(17)), dtype=np.float32)
    height_array = close_borders(128 + 1.7 * (gray - fine) + 0.45 * (fine - medium))
    height = Image.fromarray(height_array.astype(np.uint8), "L")
    height.save(height_path, optimize=True)

    for path, image in ((albedo_path, albedo), (height_path, height)):
        data = np.asarray(image, dtype=np.int16)
        assert data.shape[:2] == (1024, 1024)
        assert np.max(np.abs(data[:, 0] - data[:, -1])) <= 1
        assert np.max(np.abs(data[0] - data[-1])) <= 1
        print("HEAVY_WEAR_MAP", path.name, path.stat().st_size, "bytes")
