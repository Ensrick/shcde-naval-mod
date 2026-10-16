"""Build a compact GIF from the coordinated five-crew Cycles review frames."""

import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


FRAMES = tuple(range(0, 101, 4))


def main():
    source, destination = Path(sys.argv[1]), Path(sys.argv[2])
    paths = [source / f"crew_cast_{frame:03d}.png" for frame in FRAMES]
    missing = [str(path) for path in paths if not path.is_file()]
    if missing:
        raise FileNotFoundError(f"Missing coordinated cast frames: {missing}")
    try:
        font = ImageFont.truetype("arial.ttf", 18)
    except OSError:
        font = ImageFont.load_default()
    palette = None
    images = []
    for frame, path in zip(FRAMES, paths):
        with Image.open(path) as loaded:
            rgb = loaded.convert("RGB").resize((640, 480), Image.Resampling.LANCZOS)
        draw = ImageDraw.Draw(rgb)
        label = "Five sailors · staggered net casts"
        width = draw.textbbox((0, 0), label, font=font)[2]
        draw.rectangle((0, 0, width + 24, 36), fill=(27, 36, 41))
        draw.text((12, 7), label, font=font, fill=(255, 244, 219))
        if palette is None:
            palette = rgb.quantize(colors=144, method=Image.Quantize.MEDIANCUT)
            images.append(palette)
        else:
            images.append(rgb.quantize(palette=palette, dither=Image.Dither.NONE))
    durations = [170] + [round(1000 * (b - a) / 24)
                         for a, b in zip(FRAMES, FRAMES[1:])]
    durations[-1] = 1200
    destination.parent.mkdir(parents=True, exist_ok=True)
    images[0].save(destination, save_all=True, append_images=images[1:],
                   loop=0, duration=durations, optimize=True, disposal=2)
    with Image.open(destination) as check:
        assert check.n_frames == len(FRAMES) and check.size == (640, 480)
    print(f"Wrote {len(FRAMES)} coordinated Cycles frames: {destination} "
          f"({destination.stat().st_size} bytes)")


if __name__ == "__main__":
    main()
