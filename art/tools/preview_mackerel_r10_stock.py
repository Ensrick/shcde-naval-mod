"""Spread the existing 26 mackerel evenly over the R9 salt-lined tray.

Run headless with mackerel_r9_granary.blend. This only repositions its fish;
the tub and previous stock rounds remain untouched.
"""
from pathlib import Path
import math
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from preview_mackerel_r8 import render, REVIEW


scene = bpy.context.scene
assert scene.name == 'MackerelGranaryStack'
fish = sorted((o for o in scene.objects
               if o.name.startswith('Granary_European_Mackerel_')),
              key=lambda o: o.name)
assert len(fish) == 26

# Checked in world space: with the existing R9 rotation, each fish is long on
# tray X and about a tenth of a metre wide on Y. Each row holds a left/right
# pair. Four, four and five rows spread the 26 fish over the whole salt bed.
layers = (
    ((-.180, -.060, .060, .180), (-.170, .170), .182, .365),
    ((-.174, -.058, .058, .174), (-.166, .166), .213, .355),
    ((-.196, -.098, .000, .098, .196), (-.172, .172), .244, .345),
)
index = 0
for layer, (rows_y, columns_x, z, length) in enumerate(layers):
    for row, y in enumerate(rows_y):
        for column, x in enumerate(columns_x):
            item = fish[index]
            # Small offsets keep the stack from looking machine-arranged.
            dx = (.005 if (row + layer) % 2 else -.005) * (1 if column else -1)
            dy = (.004 if (row + column + layer) % 2 else -.004)
            yaw = math.radians((-3, 2, 0, -2, 3)[(row + column + layer) % 5])
            if (row + column + layer) % 2:
                yaw += math.pi  # alternate heads and tails, not the footprint
            item.location = (x + dx, y + dy, z)
            item.rotation_euler = (0, math.pi / 2, -math.pi / 2 + yaw)
            item.scale = (length / 4.552,) * 3
            item.hide_render = False
            item['rack_layer'] = layer
            index += 1
assert index == 26

for level, count in (('low', 8), ('mid', 16), ('full', 26)):
    for number, item in enumerate(fish):
        item.hide_render = number >= count
    render(scene, REVIEW / f'mackerel_r10_granary_{level}_64x32.png',
           (64, 32), 96)
for item in fish:
    item.hide_render = False
render(scene, REVIEW / 'mackerel_r10_granary_preview_512x256.png',
       (512, 256), 96)

# A second proof view makes coverage of the entire rack easy to assess.
camera = scene.camera
old_location = camera.location.copy()
old_rotation = camera.rotation_euler.copy()
old_scale = camera.data.ortho_scale
camera.location = (0, -.001, 4)
camera.rotation_euler = (Vector((0, 0, .17)) - camera.location).to_track_quat('-Z', 'Y').to_euler()
camera.data.ortho_scale = 1.05
render(scene, REVIEW / 'mackerel_r10_granary_topdown_512.png',
       (512, 512), 48)
camera.location = old_location
camera.rotation_euler = old_rotation
camera.data.ortho_scale = old_scale

bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / 'mackerel_r10_granary.blend'), compress=True)
print('MACKEREL_R10_STOCK', len(fish), 'mackerel; layers 8/8/10')
