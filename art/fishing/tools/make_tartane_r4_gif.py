"""Make the R4 walk-to-cast review clip from exact headless Cycles frames."""

import sys
from pathlib import Path

from PIL import Image


FRAMES = (0, 4, 8, 12, 16, 20, 24, 26, 28, 30, 31,
          35, 39, 43, 47, 51, 55, 59, 63, 67, 69)


def main():
    source, output = Path(sys.argv[1]), Path(sys.argv[2])
    paths = [source / f"r4_close_{frame:02d}.png" for frame in FRAMES]
    missing = [str(path) for path in paths if not path.is_file()]
    if missing:
        raise FileNotFoundError(f"Missing R4 frames: {missing}")
    images = []
    palette = None
    for path in paths:
        with Image.open(path) as opened:
            rgb = opened.convert("RGB").resize((640, 480), Image.Resampling.LANCZOS)
        if palette is None:
            palette = rgb.quantize(colors=176, method=Image.Quantize.MEDIANCUT)
            images.append(palette)
        else:
            images.append(rgb.quantize(palette=palette, dither=Image.Dither.NONE))
    durations = [180] + [round(1000 * (b - a) / 24) for a, b in zip(FRAMES, FRAMES[1:])]
    durations[-1] = 800
    output.parent.mkdir(parents=True, exist_ok=True)
    images[0].save(output, save_all=True, append_images=images[1:], loop=0,
                   duration=durations, optimize=True, disposal=2)
    with Image.open(output) as check:
        assert check.n_frames == len(FRAMES) and check.size == (640, 480)
    print(f"Wrote {len(FRAMES)} R4 Cycles frames to {output}")


if __name__ == "__main__":
    main()
