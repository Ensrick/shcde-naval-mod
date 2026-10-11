"""R13: low-profile Fish stock stages and two trays in one ground row.

Run headless on the packed R10 scene. Preserve R10/R12 source and renders.
"""

from pathlib import Path
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from preview_mackerel_r8 import render, REVIEW


scene = bpy.context.scene
assert scene.name == "MackerelGranaryStack"
originals = [o for o in scene.objects if o.type == "MESH"]
fish = sorted((o for o in originals if o.name.startswith("Granary_European_Mackerel_")),
              key=lambda o: o.name)
assert len(fish) == 26
output = REVIEW / "round13"
output.mkdir(parents=True, exist_ok=True)

camera = scene.camera
old_location = camera.location.copy()
old_rotation = camera.rotation_euler.copy()
old_scale = camera.data.ortho_scale
scene.cycles.filter_width = .45

for name, count in (("sparse_8_96x64.png", 8),
                    ("half_16_96x64.png", 16),
                    ("full_26_96x64.png", 26)):
    for index, item in enumerate(fish):
        item.hide_render = index >= count
    render(scene, output / name, (96, 64), 48)
    render(scene, output / f"{name.split('_')[0]}_{count}_close_256x170.png",
           (256, 170), 24)

for item in fish:
    item.hide_render = False

# Move two complete 26-fish trays along camera-right, not upward. The two
# original flat pallets remain distinct objects at the same ground height.
right = Vector((.83205, .55470, 0))
offset = right * .60
copies = []
for source in originals:
    duplicate = source.copy()
    duplicate.data = source.data
    duplicate.name = "R13_second_" + source.name
    scene.collection.objects.link(duplicate)
    duplicate.location += offset
    copies.append(duplicate)
    source.location -= offset

assert sum(o.name.startswith("R13_second_Granary_European_Mackerel_") for o in copies) == 26
assert all(abs(o.location.z - bpy.data.objects[o.name.removeprefix("R13_second_")].location.z) < 1e-6
           for o in copies)
# 192 pixels across at the same pixels per world-unit as the 96-pixel tile.
camera.data.ortho_scale = old_scale * 2
camera.location = old_location
camera.rotation_euler = old_rotation
render(scene, output / "two_trays_52_192x64.png", (192, 64), 48)

scene.cycles.filter_width = .45
render(scene, output / "two_trays_close_384x128.png", (384, 128), 24)
for source in originals:
    source.location += offset
for item in copies:
    item.hide_render = True
camera.data.ortho_scale = old_scale
camera.location = old_location
camera.rotation_euler = old_rotation
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(output / "mackerel_r13_rows.blend"), compress=True)
print("FISH_R13", "single trays 8/16/26 fish; adjacent double tray 52 fish")
