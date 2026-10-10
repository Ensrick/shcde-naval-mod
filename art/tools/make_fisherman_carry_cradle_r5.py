"""Package the R5 larger palm-and-chest cradle walk and review images."""
from pathlib import Path
from PIL import Image, ImageDraw

review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
frames = [review / f'carry_r5_cradle_{frame:02d}.png' for frame in range(0, 60, 4)]
missing = [path for path in frames if not path.is_file()]
if missing:
    raise FileNotFoundError(missing)
images = [Image.open(path).convert('RGB') for path in frames]
gif = review / 'carry_r5_cradle.gif'
images[0].save(gif, save_all=True, append_images=images[1:],
               duration=133, loop=0, optimize=True)
width, height = images[0].size
sheet = Image.new('RGB', (width*5, height*3), (30,30,30))
draw = ImageDraw.Draw(sheet)
for index, image in enumerate(images):
    x, y = (index%5)*width, (index//5)*height
    sheet.paste(image, (x,y))
    draw.text((x+8,y+8), f'{index*4:02d}', fill='white')
sheet.save(review / 'carry_r5_cradle_contact.png')

angles = ['front', 'side', 'rear']
views = [Image.open(review / f'carry_r5_cradle_{name}_30.png').convert('RGB')
         for name in angles]
view_sheet = Image.new('RGB', (width*3, height), (30,30,30))
view_draw = ImageDraw.Draw(view_sheet)
for index, (name, image) in enumerate(zip(angles, views)):
    view_sheet.paste(image, (index*width,0))
    view_draw.text((index*width+8,8), name, fill='white')
view_sheet.save(review / 'carry_r5_cradle_views.png')

before_after = Image.new('RGB', (width*4, height), (30,30,30))
ba_draw = ImageDraw.Draw(before_after)
for index, (round_name, angle) in enumerate((
    ('r4','front'), ('r5','front'), ('r4','side'), ('r5','side'))):
    before = review / f'carry_{round_name}_cradle_{angle}_30.png'
    if not before.is_file():
        raise FileNotFoundError(before)
    comparison = Image.open(before).convert('RGB')
    if comparison.size != (width,height):
        comparison = comparison.resize((width,height), Image.Resampling.LANCZOS)
    before_after.paste(comparison, (index*width,0))
    ba_draw.text((index*width+8,8), f'{round_name.upper()} {angle}', fill='white')
before_after.save(review / 'carry_r5_vs_r4.png')
print(gif, gif.stat().st_size)
