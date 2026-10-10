"""Fit the proposed fisherman hood closer to the existing head and hair.

Build on the round-3 texture-packed review scene. Only hood geometry and its
stitched seams change; the rig, hair, face, clothing, and animations are fixed.
"""
from pathlib import Path
import math
import os

import bpy
from mathutils import Vector

REVIEW = Path(__file__).resolve().parents[1] / "fishing" / "review"
HOOD = bpy.data.objects["Fisherman_Cloth_Fishing_Hood"]
COUNT = 40

# The measured head/hair center is near x=-0.03 rather than the old hood's
# x=-0.01. Narrow the sides, bring the rear opening toward the nape, and lower
# the crown without flattening the soft cloth silhouette.
# (z, width radius, depth radius, y center, front projection)
RINGS = [
    (1.696, 0.117, 0.128, -0.055, 0.023),
    (1.739, 0.112, 0.124, -0.051, 0.020),
    (1.778, 0.095, 0.108, -0.047, 0.014),
    (1.812, 0.067, 0.072, -0.030, 0.008),
    (1.827, 0.021, 0.026, -0.013, 0.003),
]


def point_at(row, theta):
    z, rx, ry, cy, front_projection = RINGS[row]
    front = max(0.0, -math.sin(theta))
    x = -0.029 + rx * math.cos(theta) + 0.003 * math.sin(3 * theta + 0.7)
    y = cy + ry * math.sin(theta) - front_projection * front ** 2
    if row == 0:
        z -= 0.068 * abs(math.cos(theta))
        z -= 0.046 * max(0.0, math.sin(theta))
        z += 0.012 * front
    return Vector((x, y, z))


for row in range(len(RINGS)):
    for index in range(COUNT):
        theta = index * 2 * math.pi / COUNT
        HOOD.data.vertices[row * COUNT + index].co = point_at(row, theta)
HOOD.data.update()

hem = bpy.data.objects["Fisherman_Hood_Stitched_Hem"].data.splines[0]
for index in range(COUNT + 1):
    position = point_at(0, (index % COUNT) * 2 * math.pi / COUNT)
    hem.points[index].co = (*position, 1)

for offset in (-0.54, 0.54):
    name = f"Fisherman_Hood_Front_Panel_Seam_{offset:+.2f}"
    spline = bpy.data.objects[name].data.splines[0]
    theta = -math.pi / 2 + offset
    for row in range(len(RINGS)):
        position = point_at(row, theta)
        position.x += 0.002 * (1 if position.x >= -0.029 else -1)
        position.y -= 0.002
        position.z += 0.0015
        spline.points[row].co = (*position, 1)

# The donor Hair_Long has two oversized forehead locks that intersect the
# lower hood in the front camera. Retain its original mesh and skinning, but
# non-destructively mask only those hidden upper-front triangles in this look.
hair = bpy.data.objects["Fisherman_Quaternius_Hair_Long"]
hair_keep = hair.vertex_groups.new(name="Fisherman_Visible_Hair_Below_Hood")
depsgraph = bpy.context.evaluated_depsgraph_get()
evaluated_hair = hair.evaluated_get(depsgraph)
evaluated_mesh = evaluated_hair.to_mesh()
retained = []
hidden = []
for index, vertex in enumerate(evaluated_mesh.vertices):
    world = evaluated_hair.matrix_world @ vertex.co
    if world.y < -0.09 and world.z > 1.64:
        hidden.append(index)
    else:
        retained.append(index)
evaluated_hair.to_mesh_clear()
hair_keep.add(retained, 1.0, "REPLACE")
hair_mask = hair.modifiers.new("Hide hair tucked beneath hood front", "MASK")
hair_mask.vertex_group = hair_keep.name
print("FISHERMAN_HOOD_HAIR", "retained", len(retained), "hidden", len(hidden))

scene = bpy.context.scene
scene.frame_set(15)
camera = scene.camera
normal_ortho_scale = camera.data.ortho_scale
views = [
    ("front", (0, -4.2, 1.75), (0, 0, 1.05)),
    ("three_quarter", (3.1, -4.1, 2.0), (0, 0, 1.05)),
    ("side", (4.1, 0, 1.75), (0, 0, 1.05)),
    ("back", (0, 4.2, 1.75), (0, 0, 1.05)),
    ("face_front", (0, -1.4, 1.70), (0, 0, 1.69)),
    ("face_side", (1.4, 0, 1.70), (0, 0, 1.69)),
]
requested = set(os.environ.get("FISHERMAN_PREVIEW_VIEWS", ",".join(v[0] for v in views)).split(","))
for label, location, target in views:
    if label not in requested:
        continue
    camera.location = location
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.ortho_scale = 0.72 if label.startswith("face_") else normal_ortho_scale
    scene.render.filepath = str(REVIEW / f"fisherman_land_v4_{label}.png")
    bpy.ops.render.render(write_still=True)

for image in bpy.data.images:
    if image.source == "FILE" and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / "fisherman_land_v4.blend"))
