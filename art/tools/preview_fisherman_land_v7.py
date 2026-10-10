"""Remove the Quaternius upper-sleeve straps from the round-6 fisherman.

Run headlessly with fisherman_land_v6.blend. This edits only two disconnected
strap islands on each shoulder; the cloth sleeve and rig remain untouched.
"""
from pathlib import Path
import os

import bpy
import bmesh
from mathutils import Vector


REVIEW = Path(__file__).resolve().parents[1] / "fishing" / "review"
body = bpy.data.objects["Male_Peasant_Body"]
before_count = len(body.data.vertices)
bm = bmesh.new()
bm.from_mesh(body.data)
seen = set()
strap_groups = []
for start in bm.verts:
    if start in seen:
        continue
    seen.add(start)
    stack = [start]
    group = []
    while stack:
        vertex = stack.pop()
        group.append(vertex)
        for edge in vertex.link_edges:
            other = edge.other_vert(vertex)
            if other not in seen:
                seen.add(other)
                stack.append(other)
    if len(group) not in (27, 66):
        continue
    xs = [vertex.co.x for vertex in group]
    zs = [vertex.co.z for vertex in group]
    if not (max(abs(x) for x in xs) < 0.4 and min(abs(x) for x in xs) > 0.23
            and min(zs) > 1.5 and max(zs) < 1.56):
        raise RuntimeError("Candidate strap island is outside the upper sleeve")
    strap_groups.append(group)

if sorted(len(group) for group in strap_groups) != [27, 27, 66, 66]:
    raise RuntimeError(f"Unexpected sleeve strap topology: {[len(g) for g in strap_groups]}")
for side in (-1, 1):
    if sorted(len(group) for group in strap_groups if group[0].co.x * side > 0) != [27, 66]:
        raise RuntimeError(f"Missing or duplicated sleeve strap on side {side}")
to_remove = [vertex for group in strap_groups for vertex in group]
bmesh.ops.delete(bm, geom=to_remove, context="VERTS")
bm.to_mesh(body.data)
bm.free()
body.data.update()
if len(body.data.vertices) != before_count - 186:
    raise RuntimeError("Only the intended 186 strap vertices should have changed")
print("FISHERMAN_R7_SLEEVE_STRAPS_REMOVED", len(to_remove))

scene = bpy.context.scene
scene.frame_set(15)
camera = scene.camera
# Round 6 saves with the last waist-detail camera active (0.72). Reapply the
# original full-body camera scale so saved-state framing cannot leak in here.
base_scale = 2.52
views = [
    ("front", (0, -4.2, 1.75), (0, 0, 1.05), base_scale),
    ("three_quarter", (3.1, -4.1, 2.0), (0, 0, 1.05), base_scale),
    ("side", (4.1, 0, 1.75), (0, 0, 1.05), base_scale),
    ("back", (0, 4.2, 1.75), (0, 0, 1.05), base_scale),
    ("sleeves_front", (0, -2.1, 1.65), (0, 0, 1.37), 1.25),
    ("sleeves_back", (0, 2.1, 1.65), (0, 0, 1.37), 1.25),
]
requested = set(os.environ.get("FISHERMAN_PREVIEW_VIEWS", ",".join(v[0] for v in views)).split(","))
for label, position, target, scale in views:
    if label not in requested:
        continue
    camera.location = position
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.ortho_scale = scale
    scene.render.filepath = str(REVIEW / f"fisherman_land_v7_{label}.png")
    bpy.ops.render.render(write_still=True)

# Leave the editable scene on the standard full-figure front view.
camera.location = (0, -4.2, 1.75)
camera.rotation_euler = (Vector((0, 0, 1.05)) - camera.location).to_track_quat("-Z", "Y").to_euler()
camera.data.ortho_scale = base_scale
for image in bpy.data.images:
    if image.source == "FILE" and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / "fisherman_land_v7.blend"))
