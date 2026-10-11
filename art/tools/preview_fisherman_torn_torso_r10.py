"""Cut a few weighted tears into the R9 fisherman's existing tunic hem.

Run headlessly from either R9 standing or R9 carry scene. The source scene is
never overwritten; the armature, rope, hood, limbs, tub and fish are unchanged.
"""

from pathlib import Path
import math
import os

import bpy
import bmesh
from mathutils import Vector


review = Path(__file__).resolve().parents[1] / "fishing" / "review"
body = bpy.data.objects["Male_Peasant_Body"]
assert len(body.data.vertices) == 1120, "R10 expects the preserved R9 torso mesh"
assert body.data.materials[0].name == "Fisherman_R9_Worn_Brown_Tunic"
source_count = len(body.data.vertices)
source_uv = body.data.uv_layers.active.name
source_material_names = [material.name for material in body.data.materials]

# Select by checked local-space midpoints, not arbitrary live edge indices.
# Depths are shallow enough to reveal the darker trousers without shredding
# the whole shirt; the front and rear tears intentionally differ in shape.
notches = (
    ("front_left", (-0.192, -0.071, 0.928), 0.045),
    ("front_mid_left", (-0.098, -0.123, 0.898), 0.029),
    ("front_right", (0.192, -0.069, 0.917), 0.049),
    ("rear_right", (0.165, 0.178, 0.937), 0.038),
    ("rear_left", (-0.158, 0.175, 0.940), 0.048),
)

bm = bmesh.new()
bm.from_mesh(body.data)
deform = bm.verts.layers.deform.active
assert deform is not None, "Cannot create unweighted tears"
inserted_count = 0
for name, midpoint, depth in notches:
    target = Vector(midpoint)
    matches = [edge for edge in bm.edges if edge.is_boundary
               and max(vertex.co.z for vertex in edge.verts) < 1.055
               and ((edge.verts[0].co + edge.verts[1].co) * 0.5 - target).length < 0.011]
    if len(matches) != 1:
        raise RuntimeError(f"{name}: expected one existing hem edge, got {len(matches)}")
    edge = matches[0]
    a, b = (vertex.co.copy() for vertex in edge.verts)
    direction = b - a
    result = bmesh.ops.subdivide_edges(bm, edges=[edge], cuts=4, use_grid_fill=True)
    inserted = [element for element in result["geom_inner"]
                if isinstance(element, bmesh.types.BMVert)]
    if len(inserted) != 4 or not all(any(e.is_boundary for e in vertex.link_edges)
                                       and sum(vertex[deform].values()) > 0.95
                                       for vertex in inserted):
        raise RuntimeError(f"{name}: torn edge lost its boundary or rig weights")
    inserted.sort(key=lambda vertex: (vertex.co - a).dot(direction))
    for vertex, lift in zip(inserted, (0.006, depth * 0.76, depth, -0.005)):
        vertex.co.z += lift
    inserted_count += len(inserted)
    print("TORSO_TEAR", name, "depth_m", depth)

# Wear into both sides of the hanging front opening as well as the bottom hem.
# Pull the split boundary away from its centreline locally; the cloth surface
# remains continuous, and its original fasteners and waist tie are protected.
split_nicks = (
    ("front_split_left", (-0.027, -0.140, 0.925), -1, 0.012),
    ("front_split_right", (0.024, -0.123, 0.948), 1, 0.010),
)
for name, midpoint, side, depth in split_nicks:
    target = Vector(midpoint)
    matches = [edge for edge in bm.edges if edge.is_boundary
               and ((edge.verts[0].co + edge.verts[1].co) * 0.5 - target).length < 0.011]
    if len(matches) != 1:
        raise RuntimeError(f"{name}: expected one front-opening boundary")
    result = bmesh.ops.subdivide_edges(bm, edges=matches, cuts=3, use_grid_fill=True)
    inserted = [element for element in result["geom_inner"]
                if isinstance(element, bmesh.types.BMVert)]
    if len(inserted) != 3 or not all(sum(vertex[deform].values()) > 0.95 for vertex in inserted):
        raise RuntimeError(f"{name}: split nick lost skinned geometry")
    inserted.sort(key=lambda vertex: vertex.co.z)
    for vertex, cut in zip(inserted, (0.002, depth, 0.004)):
        vertex.co.x += side * cut
    inserted_count += len(inserted)
    print("TORSO_SPLIT_NICK", name, "depth_m", depth)

# A few narrow cloth remnants still hang beneath the torn perimeter. Add them
# to the same skinned torso mesh, copying the edge's UVs and bone weights; a
# separate rigid ornament would swing away from the garment during the walk.
flaps = (
    ("front_left_thread", (-0.145, -0.101, 0.915), 0.032, -0.012),
    ("front_right_thread", (0.107, -0.128, 0.904), 0.027, -0.013),
    ("back_thread", (0.039, 0.222, 0.927), 0.034, 0.014),
)
uv_layer = bm.loops.layers.uv.active
assert uv_layer is not None
hem_wear_layer = bm.verts.layers.float.get("Fisherman_R9_Hem_Wear")
for name, midpoint, length, outward_y in flaps:
    target = Vector(midpoint)
    matches = [edge for edge in bm.edges if edge.is_boundary
               and ((edge.verts[0].co + edge.verts[1].co) * 0.5 - target).length < 0.011]
    if len(matches) != 1 or len(matches[0].link_faces) != 1:
        raise RuntimeError(f"{name}: cannot locate a unique weighted hem edge")
    edge = matches[0]
    a, b = edge.verts
    attached_face = edge.link_faces[0]
    tip_co = (a.co + b.co) * 0.5 + Vector((0, outward_y, -length))
    tip = bm.verts.new(tip_co)
    for group in set(a[deform].keys()) | set(b[deform].keys()):
        tip[deform][group] = (a[deform].get(group, 0.0) + b[deform].get(group, 0.0)) * 0.5
    assert sum(tip[deform].values()) > 0.95
    if hem_wear_layer is not None:
        tip[hem_wear_layer] = (a[hem_wear_layer] + b[hem_wear_layer]) * 0.5
    uv_a = next(loop[uv_layer].uv.copy() for loop in attached_face.loops if loop.vert == a)
    uv_b = next(loop[uv_layer].uv.copy() for loop in attached_face.loops if loop.vert == b)
    cloth_face = bm.faces.new((a, b, tip))
    cloth_face.normal_update()
    if cloth_face.normal.dot(attached_face.normal) < 0:
        cloth_face.normal_flip()
    cloth_face.material_index = 0
    for loop in cloth_face.loops:
        if loop.vert == a:
            loop[uv_layer].uv = uv_a
        elif loop.vert == b:
            loop[uv_layer].uv = uv_b
        else:
            loop[uv_layer].uv = (uv_a + uv_b) * 0.5 + Vector((0, -0.015))
    print("TORSO_FLAP", name, "length_m", length)

# Break the long, factory-smooth sections into small uneven cloth fibres.
# This happens after the large notches so those torn shapes stay legible.
fray_edges = [edge for edge in bm.edges if edge.is_boundary
              and max(vertex.co.z for vertex in edge.verts) < 1.03
              and edge.calc_length() > 0.023]
fray = bmesh.ops.subdivide_edges(bm, edges=fray_edges, cuts=1, use_grid_fill=True)
fray_vertices = [element for element in fray["geom_inner"]
                 if isinstance(element, bmesh.types.BMVert)]
assert len(fray_vertices) == len(fray_edges) and len(fray_vertices) >= 12
for vertex in fray_vertices:
    x, y, z = vertex.co
    vertex.co.z += (0.0035 * math.sin(93 * x + 47 * y)
                    + 0.003 * math.sin(161 * y - 57 * x))
    assert sum(vertex[deform].values()) > 0.95

bm.verts.index_update()
new_indices = {vertex.index for vertex in bm.verts if vertex.index >= source_count}
assert inserted_count == 26 and len(new_indices) == 26 + len(fray_vertices) + len(flaps)
bm.to_mesh(body.data)
bm.free()
body.data.update()
assert len(body.data.vertices) == source_count + len(new_indices)
assert body.data.uv_layers.active.name == source_uv
assert [material.name for material in body.data.materials] == source_material_names

# Abraded pale fibres follow the actual new boundary. They are a point-domain
# material mask on the weighted torso mesh, not a sprite overlay or floating
# geometry that could separate from the walking rig.
attribute = body.data.attributes.new("Fisherman_R10_Edge_Fibres", "FLOAT", "POINT")
boundary = set()
from collections import Counter
# Counts come from polygon edge keys because mesh edges do not expose a
# boundary flag outside Edit Mode.
edge_face_counts = Counter(tuple(sorted(key)) for polygon in body.data.polygons
                           for key in polygon.edge_keys)
for (a, b), count in edge_face_counts.items():
    if count == 1:
        boundary.update((a, b))
assert new_indices.issubset(boundary)

adjacent = set()
for edge in body.data.edges:
    a, b = edge.vertices
    if a in boundary:
        adjacent.add(b)
    if b in boundary:
        adjacent.add(a)
for index, vertex in enumerate(body.data.vertices):
    x, y, z = vertex.co
    near_lower_hem = z < 1.065
    near_front_split = abs(x) < 0.04 and y < -0.08 and z < 1.16
    if not (near_lower_hem or near_front_split):
        continue
    if index in new_indices:
        value = 0.8
    elif index in boundary:
        value = 0.47
    elif index in adjacent:
        value = 0.12
    else:
        continue
    attribute.data[index].value = value

material = body.data.materials[0].copy()
material.name = "Fisherman_R10_Frayed_Brown_Tunic"
body.data.materials[0] = material
nodes, links = material.node_tree.nodes, material.node_tree.links
shader = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
previous_color = shader.inputs["Base Color"].links[0].from_socket
fibres = nodes.new("ShaderNodeAttribute")
fibres.attribute_name = "Fisherman_R10_Edge_Fibres"
edge_mix = nodes.new("ShaderNodeMixRGB")
edge_mix.name = "Exposed lighter yarn on torn borders"
edge_mix.blend_type = "MULTIPLY"
edge_mix.inputs[2].default_value = (1.55, 1.40, 1.20, 1)
links.new(fibres.outputs["Fac"], edge_mix.inputs[0])
links.new(previous_color, edge_mix.inputs[1])
links.new(edge_mix.outputs[0], shader.inputs["Base Color"])

scene = bpy.context.scene
camera = scene.camera
scene.render.engine = "CYCLES"
scene.cycles.samples = 24
scene.render.resolution_x = scene.render.resolution_y = 560
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
catch_root = bpy.data.objects.get("Fisherman_Carry_Tub_Root")
catch_objects = (catch_root, *catch_root.children_recursive) if catch_root else ()
hidden = {obj.name: obj.hide_render for obj in catch_objects}
suffix = "carry" if catch_root else "standing"


def render(name, frame, position, target=(0, 0, 1.05), scale=2.5, hide_catch=False):
    selected = os.environ.get("FISHERMAN_R10_VIEWS")
    if selected and name not in selected.split(","):
        return
    for obj in catch_objects:
        obj.hide_render = hide_catch
    scene.frame_set(frame)
    camera.location = position
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.ortho_scale = scale
    scene.render.filepath = str(review / f"fisherman_torn_torso_r10_{suffix}_{name}.png")
    bpy.ops.render.render(write_still=True)


if os.environ.get("FISHERMAN_R10_RENDER", "1") != "0":
    if catch_root:
        render("carry_10", 10, (3.1, -4.1, 2))
        render("carry_30", 30, (3.1, -4.1, 2))
        render("carry_50", 50, (3.1, -4.1, 2))
    else:
        render("front", 15, (0, -4.2, 1.75))
        render("threequarter", 15, (3.1, -4.1, 2))
        render("side", 15, (4.1, 0, 1.75))
        render("back", 15, (0, 4.2, 1.75))
        render("hem_close", 15, (0.8, -1.5, 1.22), target=(0, 0, 0.98), scale=0.9)

for obj in catch_objects:
    obj.hide_render = hidden[obj.name]
scene.frame_set(30 if catch_root else 15)
camera.location = (3.1, -4.1, 2)
camera.rotation_euler = (Vector((0, 0, 1.05)) - camera.location).to_track_quat("-Z", "Y").to_euler()
camera.data.ortho_scale = 2.5
for image in bpy.data.images:
    if image.source == "FILE" and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(review / f"fisherman_torn_torso_r10_{suffix}.blend"), compress=True)
print("TORSO_TORN_R10", "new_weighted_vertices", len(new_indices), "boundary_vertices", len(boundary))
