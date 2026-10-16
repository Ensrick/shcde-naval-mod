"""Package the R6 five-crew deck approach into a compact motion review."""

import re
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


def frame_number(path):
    match = re.search(r"crew_cast_r6_(\d+)\.png$", path.name)
    if not match:
        raise ValueError(path)
    return int(match.group(1))


def annotate(path, number, font):
    with Image.open(path) as source:
        rgb = source.convert("RGB").resize((640, 480), Image.Resampling.LANCZOS)
    draw = ImageDraw.Draw(rgb)
    label = f"Five deckhands: turn into the rail | frame {number:03d}"
    draw.rectangle((0, 0, draw.textbbox((0, 0), label, font=font)[2] + 24, 36),
                   fill=(27, 36, 41))
    draw.text((12, 7), label, font=font, fill=(255, 244, 219))
    return rgb


def main():
    overview, close, destination = (Path(p) for p in sys.argv[1:4])
    destination.mkdir(parents=True, exist_ok=True)
    paths = sorted(overview.glob("crew_cast_r6_*.png"), key=frame_number)
    assert len(paths) >= 20, f"Only {len(paths)} overview frames"
    try:
        font = ImageFont.truetype("arial.ttf", 18)
    except OSError:
        font = ImageFont.load_default()
    palette = None
    images = []
    numbers = [frame_number(path) for path in paths]
    for path, number in zip(paths, numbers):
        rgb = annotate(path, number, font)
        if palette is None:
            palette = rgb.quantize(colors=144, method=Image.Quantize.MEDIANCUT)
            images.append(palette)
        else:
            images.append(rgb.quantize(palette=palette, dither=Image.Dither.NONE))
    durations = [180] + [round(1000 * (b-a) / 24) for a, b in zip(numbers, numbers[1:])]
    durations[-1] = 1100
    gif_path = destination / "five_crew_walk_turn_cast.gif"
    images[0].save(gif_path, save_all=True, append_images=images[1:],
                   loop=0, duration=durations, optimize=True, disposal=2)
    with Image.open(gif_path) as check:
        assert check.n_frames == len(paths) and check.size == (640, 480)
    close_numbers = tuple(range(20, 89, 4))
    close_images = []
    close_palette = None
    for number in close_numbers:
        path = close / f"crew_cast_r6_{number:03d}.png"
        if not path.is_file():
            raise FileNotFoundError(path)
        rgb = annotate(path, number, font)
        if close_palette is None:
            close_palette = rgb.quantize(colors=144, method=Image.Quantize.MEDIANCUT)
            close_images.append(close_palette)
        else:
            close_images.append(rgb.quantize(palette=close_palette,
                                             dither=Image.Dither.NONE))
    close_gif = destination / "deck_walk_turn_close.gif"
    close_durations = [170] + [round(1000*(b-a)/24)
                               for a, b in zip(close_numbers, close_numbers[1:])]
    close_durations[-1] = 900
    close_images[0].save(close_gif, save_all=True,
                         append_images=close_images[1:], loop=0,
                         duration=close_durations, optimize=True, disposal=2)
    with Image.open(close_gif) as check:
        assert check.n_frames == len(close_numbers) and check.size == (640, 480)
    # Human-scale detail sheet covers the approach, railward turn and cast entry.
    wanted = (20, 32, 44, 56, 62, 68, 74, 80, 88)
    detail = []
    for number in wanted:
        path = close / f"crew_cast_r6_{number:03d}.png"
        if not path.is_file():
            raise FileNotFoundError(path)
        detail.append(annotate(path, number, font))
    sheet = Image.new("RGB", (640*3, 480*3), (34, 44, 50))
    for i, still in enumerate(detail):
        sheet.paste(still, ((i % 3)*640, (i // 3)*480))
    sheet.save(destination / "walk_turn_cast_detail.jpg", quality=89, subsampling=0)
    print("R6_REVIEW", len(paths), gif_path.stat().st_size,
          close_gif.stat().st_size,
          (destination / "walk_turn_cast_detail.jpg").stat().st_size)


if __name__ == "__main__":
    main()
