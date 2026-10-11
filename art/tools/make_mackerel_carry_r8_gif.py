"""Assemble the headless carry review frames without changing their pixels."""
from pathlib import Path

from PIL import Image


review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
frames = [review / f'mackerel_r8_final_{frame:02d}.png' for frame in range(0, 60, 5)]
assert all(path.is_file() for path in frames)
images = [Image.open(path).convert('RGB') for path in frames]
output = review / 'mackerel_r8_carry.gif'
images[0].save(output, save_all=True, append_images=images[1:],
               duration=167, loop=0, optimize=True)
print(output, output.stat().st_size)
