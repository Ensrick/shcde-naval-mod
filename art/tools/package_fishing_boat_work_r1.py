"""Assemble the headless R1 fishing motion PNGs into a review GIF and sheet."""

import os
from pathlib import Path

from PIL import Image, ImageDraw


round_name = os.environ.get("FISHING_BOAT_REVIEW_ROUND", "r1")
assert round_name in {"r1", "r2"}
OUT = Path(__file__).resolve().parents[1] / "fishing" / f"boat_work_{round_name}"
frames = [Image.open(OUT / f"motion_{frame:02d}.png").convert("RGB") for frame in range(0, 65, 4)]
assert len(frames) == 17 and len({im.size for im in frames}) == 1
frames[0].save(OUT / "net_cast_r1.gif", save_all=True, append_images=frames[1:],
               duration=134, loop=0, optimize=True)
samples = [0, 3, 6, 9, 13, 16]
sheet = Image.new("RGB", (frames[0].width * 3, (frames[0].height + 28) * 2), (30, 35, 37))
draw = ImageDraw.Draw(sheet)
for index, sample in enumerate(samples):
    x = index % 3 * frames[0].width
    y = index // 3 * (frames[0].height + 28)
    sheet.paste(frames[sample], (x, y + 28))
    draw.text((x + 12, y + 8), f"Frame {sample * 4:02d} / 64", fill=(237, 227, 205))
sheet.save(OUT / "net_cast_keyframes.png")
print("BOAT_MOTION_PACKAGE", len(frames), "frames", frames[0].size)
