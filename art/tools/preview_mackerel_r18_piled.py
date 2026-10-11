"""Turn the compact R17 fish racks into two irregular, limp 13-fish piles.

Run headless against the ignored R17 review .blend. Every source fish keeps
its physical scale and texture; unique mesh copies get a small body curve and
end droop. Repeated food-unit racks reuse those 26 poses.
"""

from pathlib import Path
import math
import random
import sys

import bpy
from mathutils import Quaternion, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from preview_mackerel_r8 import render, REVIEW


scene = bpy.context.scene
assert scene.name == "MackerelGranaryStack"
camera = scene.camera
assert camera and camera.data.type == "ORTHO"
old_camera_location = camera.location.copy()
old_camera_rotation = camera.rotation_euler.copy()
old_camera_scale = camera.data.ortho_scale
source = sorted((o for o in scene.objects if o.name.startswith("Granary_European_Mackerel_")),
                key=lambda o: o.name)
assert len(source) == 26
assert {side: sum(o.get("fish_rack_side") == side for o in source)
        for side in ("left", "right")} == {"left": 13, "right": 13}

scene.cycles.use_animated_seed = False
scene.cycles.seed = 18
scene.cycles.use_denoising = False
for layer in scene.view_layers:
    layer.cycles.use_denoising = False
scene.cycles.filter_width = .20
scene.render.image_settings.color_mode = "RGBA"

randomizer = random.Random(1805)
centers = {"left": -.145, "right": .145}
rise = .405
record = []
side_index = {"left": 0, "right": 0}
# Position, angle, roll and vertical offset for each member of a 13-fish heap.
# Fish cross over one another, with no exposed rows of parallel bodies.
heap = (
    (-.012, -.058, -17, -12, -.007),
    (.014, .027, 25, 10, .003),
    (-.019, .054, 19, -22, -.003),
    (.020, -.029, -29, 14, .008),
    (.011, -.054, 32, -13, -.002),
    (-.016, .007, -27, 20, .009),
    (.019, .052, -32, -10, .001),
    (-.006, -.016, 36, 23, .011),
    (-.012, -.027, -42, 10, .010),
    (.020, .039, 39, -20, .005),
    (0, .008, -36, 25, .020),
    (.010, -.022, 53, -24, .025),
    (-.008, .025, -51, 18, .021),
)

for number, fish in enumerate(source):
    side = fish["fish_rack_side"]
    cx = centers[side]
    heap_index = side_index[side]
    side_index[side] += 1
    base_scale = tuple(fish.scale)
    layer = int(fish["fish_rack_layer"])
    sign = -1 if number % 2 else 1
    bend = randomizer.uniform(.80, 1.16)
    original_mesh = fish.data
    mesh = original_mesh.copy()
    mesh.name = f"R18_limp_{fish.name}"
    y_min = min(v.co.y for v in mesh.vertices)
    y_max = max(v.co.y for v in mesh.vertices)
    y_mid = (y_min + y_max) / 2
    y_half = (y_max - y_min) / 2
    for vertex in mesh.vertices:
        t = (vertex.co.y - y_mid) / y_half
        # In this fish rig, local Z is horizontal across the rack and local X
        # points downward after the existing fish rotation. Curve both ends,
        # with extra give at one end, and let the ends sag into the pile.
        vertex.co.z += sign * bend * (.66 * t * t + .16 * t * t * t)
        vertex.co.x += bend * (.31 * abs(t) ** 2.3 + .11 * max(0, t) ** 2)
    mesh.update()
    fish.data = mesh

    # Uneven placement and slight crossing replace the stacked rows. Keep
    # the rotation small enough that a whole fish stays inside each rack.
    hx, hy, angle, roll, hz = heap[heap_index]
    yaw = math.radians(angle * (-1 if side == "right" else 1) + randomizer.uniform(-2, 2))
    dx = hx - (fish.location.x - cx) + randomizer.uniform(-.004, .004)
    dy = hy - fish.location.y + randomizer.uniform(-.006, .006)
    dz = hz
    fish.rotation_euler.z += yaw
    base_rotation = fish.rotation_euler.to_quaternion()
    fish.rotation_mode = "QUATERNION"
    fish.rotation_quaternion = base_rotation @ Quaternion((0, 1, 0), math.radians(roll))
    fish.location += Vector((dx, dy, dz))
    fish["fish_pose"] = "limp_pile"
    fish["fish_bend"] = round(bend, 4)
    assert tuple(fish.scale) == base_scale
    assert int(fish["fish_rack_layer"]) == layer

    for unit in range(2, 5):
        duplicate = bpy.data.objects.get(f"R17_unit{unit}_{fish.name}")
        assert duplicate is not None, (unit, fish.name)
        duplicate.data = mesh
        duplicate.rotation_mode = "QUATERNION"
        duplicate.rotation_quaternion = fish.rotation_quaternion.copy()
        duplicate.location = fish.location + Vector((0, 0, rise * (unit - 1)))
        duplicate["fish_pose"] = "limp_pile"
        assert tuple(duplicate.scale) == base_scale
    record.append((fish.name, side, layer, bend))

bpy.context.view_layer.update()
for fish in source:
    cx = centers[fish["fish_rack_side"]]
    corners = [fish.matrix_world @ Vector(corner) for corner in fish.bound_box]
    minimum = min(v.z for v in corners)
    resting_level = .126 + .030 * int(fish["fish_rack_layer"])
    if minimum < resting_level:
        lift = resting_level - minimum
        fish.location.z += lift
        for unit in range(2, 5):
            bpy.data.objects[f"R17_unit{unit}_{fish.name}"].location.z += lift
        bpy.context.view_layer.update()
        corners = [fish.matrix_world @ Vector(corner) for corner in fish.bound_box]
    assert max(abs(v.x - cx) for v in corners) < .205, fish.name
    assert max(abs(v.y) for v in corners) < .330, fish.name
    assert min(v.z for v in corners) >= resting_level - .0001, fish.name

output = REVIEW / "round18"
output.mkdir(parents=True, exist_ok=True)
names = (
    "fish_1_unit_128x104.png",
    "fish_2_units_128x119.png",
    "fish_3_units_128x134.png",
    "fish_4_units_128x157.png",
)
for units, name in enumerate(names, 1):
    for unit in range(2, 5):
        visible = unit <= units
        for obj in scene.objects:
            if obj.name.startswith(f"R17_unit{unit}_"):
                obj.hide_render = not visible
    page = (128, 104 + 15 * (units - 1) + (8 if units == 4 else 0))
    camera.data.ortho_scale = old_camera_scale * max(1, page[1] / page[0])
    elevation = rise * (units - 1) / 2
    camera.location = old_camera_location + Vector((0, 0, elevation))
    target = Vector((0, 0, .16 + elevation))
    camera.rotation_euler = (target - camera.location).to_track_quat("-Z", "Y").to_euler()
    render(scene, output / name, page, 192)
    print("FISH_R18", units, "units", units * 26, "fish; 13 left + 13 right", name, flush=True)

for unit in range(2, 5):
    for obj in scene.objects:
        if obj.name.startswith(f"R17_unit{unit}_"):
            obj.hide_render = True
camera.location = old_camera_location
camera.rotation_euler = old_camera_rotation
camera.data.ortho_scale = old_camera_scale
render(scene, output / "fish_limp_pile_preview_512x416.png", (512, 416), 96)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(output / "mackerel_r18_limp_pile.blend"), compress=True)
print("R18_PILE_AUDIT", len(record), "fish with independently deformed meshes")
