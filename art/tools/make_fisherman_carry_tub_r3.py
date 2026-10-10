"""Package the 15-frame carry-tub preview and three fixed-angle stills."""
from pathlib import Path
from PIL import Image, ImageDraw

review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
frames = [review / f'carry_r3_tub_{frame:02d}.png' for frame in range(0, 60, 4)]
missing = [path for path in frames if not path.is_file()]
if missing:
    raise FileNotFoundError(f'Missing rendered frames: {missing}')

images = [Image.open(path).convert('RGB') for path in frames]
gif_path = review / 'carry_r3_tub.gif'
images[0].save(gif_path, save_all=True, append_images=images[1:],
               duration=133, loop=0, optimize=True)
width, height = images[0].size
sheet = Image.new('RGB', (width*5, height*3), (30, 30, 30))
draw = ImageDraw.Draw(sheet)
for i, (image, path) in enumerate(zip(images, frames)):
    x, y = (i%5)*width, (i//5)*height
    sheet.paste(image, (x,y))
    draw.text((x+8,y+8), path.stem.rsplit('_',1)[-1], fill='white')
sheet.save(review / 'carry_r3_tub_contact.png')

angles = ['front','side','rear']
views = [Image.open(review/f'carry_r3_tub_{name}_30.png').convert('RGB')
         for name in angles]
view_sheet = Image.new('RGB', (width*3,height), (30,30,30))
view_draw = ImageDraw.Draw(view_sheet)
for i, (name, image) in enumerate(zip(angles, views)):
    view_sheet.paste(image, (i*width,0))
    view_draw.text((i*width+8,8), name, fill='white')
view_sheet.save(review / 'carry_r3_tub_views.png')
print(gif_path, gif_path.stat().st_size, 'bytes')
