"""Draw a small original placeholder Fish icon for the granary readout."""
from pathlib import Path
from PIL import Image, ImageDraw

dest = Path(__file__).resolve().parents[1] / 'out' / 'packed' / 'assets' / 'fish_placeholder.png'
dest.parent.mkdir(parents=True, exist_ok=True)
im = Image.new('RGBA', (48, 32), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
d.polygon([(32,16),(46,6),(43,16),(46,26)], fill=(58,77,83,255), outline=(28,36,40,255))
d.ellipse((5,8,35,24), fill=(116,146,151,255), outline=(26,38,43,255), width=2)
d.polygon([(19,9),(25,2),(26,10)], fill=(75,100,109,255), outline=(28,36,40,255))
d.polygon([(18,23),(25,30),(29,23)], fill=(71,95,103,255), outline=(28,36,40,255))
d.arc((8,9,30,23), 195, 345, fill=(187,206,202,255), width=2)
d.arc((7,10,30,24), 20, 170, fill=(44,69,76,255), width=2)
d.ellipse((10,12,13,15), fill=(21,32,36,255))
d.arc((14,10,21,22), 95, 270, fill=(48,70,74,255), width=1)
im.save(dest)
print(dest)
