"""Build review GIFs/contact sheets from the headless no-basket renders."""
from pathlib import Path
from PIL import Image, ImageDraw

review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
for stem in ('carry_r2_no_basket', 'carry_r2_grounded'):
    frames = [review / f'{stem}_{frame:02d}.png' for frame in range(0, 60, 4)]
    if any(not frame.is_file() for frame in frames):
        continue
    images = [Image.open(path).convert('RGB') for path in frames]
    images[0].save(review / f'{stem}.gif', save_all=True,
                   append_images=images[1:], duration=133, loop=0, optimize=True)
    width, height = images[0].size
    sheet = Image.new('RGB', (width * 5, height * 3), (30, 30, 30))
    draw = ImageDraw.Draw(sheet)
    for index, (image, path) in enumerate(zip(images, frames)):
        x, y = (index % 5) * width, (index // 5) * height
        sheet.paste(image, (x, y))
        draw.text((x + 8, y + 8), path.stem.rsplit('_', 1)[-1], fill='white')
    sheet.save(review / f'{stem}_contact.png')
    print(review / f'{stem}.gif')
