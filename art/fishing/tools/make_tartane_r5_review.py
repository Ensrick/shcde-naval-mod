"""Package exact R5 Cycles frames as a labelled five-station review."""

import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


FRAMES = (0, 8, 16, 24, 30, 35, 43, 52, 61, 69)
LABELS = (
    "1 / 5  Stern · port",
    "2 / 5  Aft-mid · starboard",
    "3 / 5  Midship · port",
    "4 / 5  Forward-mid · starboard",
    "5 / 5  Bow · port",
)


def font(size):
    try:
        return ImageFont.truetype("arial.ttf", size)
    except OSError:
        return ImageFont.load_default()


def labelled(path, station, size):
    with Image.open(path) as source:
        image = source.convert("RGB").resize(size, Image.Resampling.LANCZOS)
    draw = ImageDraw.Draw(image)
    label = LABELS[station - 1]
    box = draw.textbbox((0, 0), label, font=font(18))
    draw.rectangle((0, 0, box[2] + 26, 36), fill=(27, 36, 41))
    draw.text((12, 7), label, fill=(255, 244, 219), font=font(18))
    return image


def main():
    source, output = Path(sys.argv[1]), Path(sys.argv[2])
    output.mkdir(parents=True, exist_ok=True)
    paths = [source / f"r5_overview_station{station}_{frame:02d}.png"
             for station in range(1, 6) for frame in FRAMES]
    missing = [str(path) for path in paths if not path.is_file()]
    if missing:
        raise FileNotFoundError(f"Missing R5 frames: {missing}")

    palette = None
    gif_frames = []
    durations = []
    for station in range(1, 6):
        for index, frame in enumerate(FRAMES):
            rgb = labelled(source / f"r5_overview_station{station}_{frame:02d}.png",
                           station, (640, 480))
            if palette is None:
                palette = rgb.quantize(colors=144, method=Image.Quantize.MEDIANCUT)
                gif_frames.append(palette)
            else:
                gif_frames.append(rgb.quantize(palette=palette, dither=Image.Dither.NONE))
            if index == len(FRAMES) - 1:
                durations.append(800)
            elif index == 0:
                durations.append(200)
            else:
                durations.append(round(1000 * (FRAMES[index + 1] - frame) / 24))
    gif_path = output / "five_casting_stations.gif"
    gif_frames[0].save(gif_path, save_all=True, append_images=gif_frames[1:],
                       loop=0, duration=durations, optimize=True, disposal=2)
    with Image.open(gif_path) as check:
        assert check.n_frames == 5 * len(FRAMES) and check.size == (640, 480)

    contact = Image.new("RGB", (1440, 720), (38, 50, 56))
    for station in range(1, 6):
        frame = labelled(source / f"r5_overview_station{station}_61.png",
                         station, (480, 360))
        contact.paste(frame, (((station - 1) % 3) * 480,
                              ((station - 1) // 3) * 360))
    ImageDraw.Draw(contact).text((1020, 380),
                                 "One station per sailor\nThree port · two starboard\nCasts shown one at a time",
                                 fill=(255, 244, 219), font=font(22), spacing=12)
    contact_path = output / "five_casting_stations.png"
    contact.save(contact_path, optimize=True)
    print(f"R5 review: {gif_path} ({gif_path.stat().st_size} bytes), {contact_path}")


if __name__ == "__main__":
    main()
