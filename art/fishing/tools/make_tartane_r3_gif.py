"""Assemble the headless Blender R3 close renders into a stable-palette GIF.

Usage: py -3 art/fishing/tools/make_tartane_r3_gif.py INPUT_DIR OUTPUT.gif
No source render is altered.
"""

import sys
from pathlib import Path

from PIL import Image


def main():
    source = Path(sys.argv[1])
    output = Path(sys.argv[2])
    frames = list(range(0, 39, 2))
    paths = [source / f"cast_close_{frame:02d}.png" for frame in frames]
    missing = [str(path) for path in paths if not path.is_file()]
    if missing:
        raise FileNotFoundError(f"Missing {len(missing)} R3 cast frames: {missing}")
    images = []
    palette = None
    for path in paths:
        with Image.open(path) as opened:
            image = opened.convert("RGB").resize((640, 480), Image.Resampling.LANCZOS)
        if palette is None:
            palette = image.quantize(colors=160, method=Image.Quantize.MEDIANCUT)
            images.append(palette)
        else:
            images.append(image.quantize(palette=palette, dither=Image.Dither.NONE))
    duration = [160] + [83] * (len(images) - 2) + [340]
    output.parent.mkdir(parents=True, exist_ok=True)
    images[0].save(
        output, save_all=True, append_images=images[1:],
        loop=0, duration=duration, optimize=True, disposal=2,
    )
    with Image.open(output) as check:
        assert check.n_frames == len(frames) and check.size == (640, 480)
    print(f"Wrote {output} with {len(frames)} exact Blender frames")


if __name__ == "__main__":
    main()
