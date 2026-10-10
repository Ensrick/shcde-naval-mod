"""Fit Quaternius hair under the fisherman hood without cutting hair strands.

Starts from the round-4 packed Blender scene. Only the upper side/back region
of the donor hair is reshaped; the original front-bang visibility mask stays.
The script selects the gentlest bounded radial fit that removes evaluated
hair/hood polygon intersections in the review pose, then renders a turnaround.
"""
from pathlib import Path
import math
import os

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

REVIEW = Path(__file__).resolve().parents[1] / "fishing" / "review"
scene = bpy.context.scene
scene.frame_set(15)
hair = bpy.data.objects["Fisherman_Quaternius_Hair_Long"]
hood = bpy.data.objects["Fisherman_Cloth_Fishing_Hood"]
rig = bpy.data.objects["Fisherman_CC0_Rig"]

# Match the actual round-4 sewn opening; the front lock exclusion remains
# deliberately deeper, keeping the original correction to the brow.
def brim_height(world):
    angle = math.atan2((world.y + 0.055) / 0.128, (world.x + 0.029) / 0.117)
    return (1.696
            - 0.068 * abs(math.cos(angle))
            - 0.046 * max(0.0, math.sin(angle))
            + 0.012 * max(0.0, -math.sin(angle)))


# All donor hair vertices are weighted 1.0 to Head. The measured armature
# deformation matrix maps source mesh coordinates into the review pose; use
# its inverse so the fitted geometry still follows later Head-bone rotation.
head = rig.pose.bones["Head"]
source_to_world = hair.matrix_world @ head.matrix @ head.bone.matrix_local.inverted()
world_to_source = source_to_world.inverted()
source_vertices = [vertex.co.copy() for vertex in hair.data.vertices]
world_hair = [source_to_world @ vertex for vertex in source_vertices]
if any(not any(hair.vertex_groups[group.group].name == "Head" and abs(group.weight - 1) < 1e-6
               for group in vertex.groups)
       for vertex in hair.data.vertices):
    raise RuntimeError("Donor hair weights differ from the measured Head-only fit")


def mesh_tree(obj):
    evaluated = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = evaluated.to_mesh()
    points = [evaluated.matrix_world @ vertex.co for vertex in mesh.vertices]
    faces = [tuple(poly.vertices) for poly in mesh.polygons]
    tree = BVHTree.FromPolygons(points, faces, all_triangles=False, epsilon=0.00005)
    evaluated.to_mesh_clear()
    return tree


def overlap_count():
    return len(mesh_tree(hair).overlap(mesh_tree(hood)))


selected = None
for target_radius, taper_depth in ((0.90, 0.06), (0.85, 0.06),
                                   (0.80, 0.06), (0.75, 0.06),
                                   (0.75, 0.08), (0.70, 0.08)):
    moved = 0
    max_shift = 0.0
    for vertex, world, source in zip(hair.data.vertices, world_hair, source_vertices):
        changed = world.copy()
        if world.y >= -0.095:
            height = brim_height(world)
            progress = max(0.0, min(1.0, (world.z - height + taper_depth) / taper_depth))
            influence = progress * progress * (3 - 2 * progress)
            dx = world.x + 0.029
            dy = world.y + 0.055
            radial = math.sqrt((dx / 0.117) ** 2 + (dy / 0.128) ** 2)
            if radial > target_radius and influence > 0:
                new_radial = radial - (radial - target_radius) * influence
                changed.x = -0.029 + dx * new_radial / radial
                changed.y = -0.055 + dy * new_radial / radial
                moved += 1
                max_shift = max(max_shift, (changed - world).length)
        vertex.co = world_to_source @ changed if changed != world else source
    hair.data.update()
    bpy.context.view_layer.update()
    overlaps = overlap_count()
    print("FISHERMAN_HOOD_FIT", target_radius, taper_depth, moved,
          round(max_shift, 5), overlaps)
    if overlaps == 0:
        selected = (target_radius, taper_depth, moved, round(max_shift, 5))
        break
if selected is None:
    raise RuntimeError("Hair still crosses hood after bounded contour fit")
print("FISHERMAN_HOOD_FIT_SELECTED", *selected, overlap_count())

# Both the fitted strands and cloth are Head-attached. Verify that the mesh
# intersection result survives simple rigid head turns and nods, then restore
# the exact review pose before rendering/saving.
original_basis = head.matrix_basis.copy()
original_mode = head.rotation_mode
head.rotation_mode = "XYZ"
for pitch, yaw in ((0, -20), (0, 20), (-12, 0), (12, 0), (10, 15)):
    head.rotation_euler = (math.radians(pitch), 0.0, math.radians(yaw))
    bpy.context.view_layer.update()
    overlaps = overlap_count()
    print("FISHERMAN_HOOD_HEAD_POSE", pitch, yaw, overlaps)
    if overlaps:
        raise RuntimeError(f"Hair clips hood in head pose {pitch}, {yaw}")
head.matrix_basis = original_basis
head.rotation_mode = original_mode
bpy.context.view_layer.update()

camera = scene.camera
base_scale = camera.data.ortho_scale
views = [
    ("front", (0, -4.2, 1.75), (0, 0, 1.05)),
    ("three_quarter", (3.1, -4.1, 2.0), (0, 0, 1.05)),
    ("side", (4.1, 0, 1.75), (0, 0, 1.05)),
    ("back", (0, 4.2, 1.75), (0, 0, 1.05)),
    ("face_front", (0, -1.4, 1.70), (0, 0, 1.69)),
    ("face_side", (1.4, 0, 1.70), (0, 0, 1.69)),
    ("face_back", (0, 1.4, 1.70), (0, 0, 1.69)),
]
requested = set(os.environ.get("FISHERMAN_PREVIEW_VIEWS", ",".join(v[0] for v in views)).split(","))
for label, location, target in views:
    if label not in requested:
        continue
    camera.location = location
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.ortho_scale = 0.72 if label.startswith("face_") else base_scale
    scene.render.filepath = str(REVIEW / f"fisherman_land_v5_{label}.png")
    bpy.ops.render.render(write_still=True)

for image in bpy.data.images:
    if image.source == "FILE" and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / "fisherman_land_v5.blend"))
