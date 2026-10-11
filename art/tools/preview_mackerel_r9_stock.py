"""Add eight mackerel to the R8 salt-lined stock tray, for 26 at full stock.

Run headless with the R8 stock .blend as the input. This saves a separate R9
scene and never edits the R8 checkpoint or the unchanged carried tub.
"""
from pathlib import Path
import math
import sys

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
from preview_mackerel_r8 import fish_copy, render, REVIEW


scene = bpy.context.scene
assert scene.name == 'MackerelGranaryStack'
mesh = bpy.data.meshes['Randibu_Scomber_scombrus_mesh']
names = (
    [f'Granary_European_Mackerel_{row}_{col}' for row in range(3) for col in range(2)]
    + [f'Granary_European_Mackerel_Middle_{i}' for i in range(5)]
    + [f'Granary_European_Mackerel_Upper_{i}' for i in range(4)]
    + [f'Granary_European_Mackerel_Crown_{i}' for i in range(3)]
)
fish = [bpy.data.objects[name] for name in names]
assert len(fish) == 18 and all(item.data is mesh for item in fish)

# The original tray has 6+5+4+3 fish. Add a tapered 4+3+1 crown so the
# final count is exactly 26 while the visible salt border remains exposed.
layers = (
    (.283, .318, ((-.140, .012, -19), (-.045, -.038, 16),
                   (.052, .040, -12), (.140, -.018, 17))),
    (.306, .300, ((-.095, -.012, 12), (.000, .034, -16),
                   (.096, -.004, 15))),
    (.328, .288, ((.000, .006, -10),)),
)
for layer, (height, length, places) in enumerate(layers):
    for index, (x, y, angle) in enumerate(places):
        fish.append(fish_copy(
            mesh, f'Granary_European_Mackerel_R9_{layer}_{index}',
            scene.collection, pos=(x, y, height), length=length,
            azimuth=-math.pi / 2 + math.radians(angle), roll=math.pi / 2))
assert len(fish) == 26

for level, count in (('low', 8), ('mid', 17), ('full', 26)):
    for index, item in enumerate(fish):
        item.hide_render = index >= count
    render(scene, REVIEW / f'mackerel_r9_granary_{level}_64x32.png', (64, 32), 96)
for item in fish:
    item.hide_render = False
render(scene, REVIEW / 'mackerel_r9_granary_preview_512x256.png', (512, 256), 96)
for image in bpy.data.images:
    if image.source == 'FILE' and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / 'mackerel_r9_granary.blend'), compress=True)
print('MACKEREL_R9_STOCK', len(fish), 'mackerel; low/mid/full 8/17/26')
