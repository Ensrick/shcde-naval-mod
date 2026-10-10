"""Package the R4 forearm-cradle walk and fixed-angle review images."""
from pathlib import Path
from PIL import Image, ImageDraw

review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
frames = [review / f'carry_r4_cradle_{frame:02d}.png' for frame in range(0, 60, 4)]
missing = [path for path in frames if not path.is_file()]
if missing:
    raise FileNotFoundError(missing)
images = [Image.open(path).convert('RGB') for path in frames]
gif = review / 'carry_r4_cradle.gif'
images[0].save(gif, save_all=True, append_images=images[1:],
               duration=133, loop=0, optimize=True)
width, height = images[0].size
sheet = Image.new('RGB', (width*5, height*3), (30,30,30))
draw = ImageDraw.Draw(sheet)
for index, image in enumerate(images):
    x, y = (index%5)*width, (index//5)*height
    sheet.paste(image, (x,y))
    draw.text((x+8,y+8), f'{index*4:02d}', fill='white')
sheet.save(review / 'carry_r4_cradle_contact.png')

angles = ['front', 'side', 'rear']
views = [Image.open(review / f'carry_r4_cradle_{name}_30.png').convert('RGB')
         for name in angles]
view_sheet = Image.new('RGB', (width*3, height), (30,30,30))
view_draw = ImageDraw.Draw(view_sheet)
for index, (name, image) in enumerate(zip(angles, views)):
    view_sheet.paste(image, (index*width,0))
    view_draw.text((index*width+8,8), name, fill='white')
view_sheet.save(review / 'carry_r4_cradle_views.png')
print(gif, gif.stat().st_size)
