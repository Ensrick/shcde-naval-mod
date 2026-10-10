"""Combine the 15 sampled carry-review frames into a two-second GIF."""
from pathlib import Path
from PIL import Image, ImageDraw

review = Path(__file__).resolve().parents[1] / "fishing" / "review"
frames = [review / f"carry_r1_basket_{frame:02d}.png" for frame in range(0, 60, 4)]
missing = [path for path in frames if not path.is_file()]
if missing:
    raise FileNotFoundError(f"Missing render frames: {missing}")
images = [Image.open(path).convert("RGB") for path in frames]
output = review / "fisherman_carry_basket_r1.gif"
images[0].save(output, save_all=True, append_images=images[1:], duration=133, loop=0, optimize=True)
print(output, output.stat().st_size, "bytes")

width, height = images[0].size
sheet = Image.new("RGB", (width * 5, height * 3), (30, 30, 30))
draw = ImageDraw.Draw(sheet)
for index, (image, path) in enumerate(zip(images, frames)):
    x, y = (index % 5) * width, (index // 5) * height
    sheet.paste(image, (x, y))
    draw.text((x + 8, y + 8), path.stem.rsplit("_", 1)[-1], fill="white")
sheet.save(review / "fisherman_carry_basket_r1_contact.png")
