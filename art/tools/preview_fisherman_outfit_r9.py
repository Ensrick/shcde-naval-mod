"""Loosen and weather the Quaternius fisherman's smock for author review.

Run headlessly with art/fishing/review/fisherman_carry_r8_mackerel.blend open.
The accepted hood, hair, beard, rope, legs, boots, rig, carry keys and catch
are left intact. No game files are written.
"""

from pathlib import Path
import math
import os

import bpy
from mathutils import Vector


review = Path(__file__).resolve().parents[1] / "fishing" / "review"
body = bpy.data.objects["Male_Peasant_Body"]
assert len(body.data.vertices) == 1120, "Unexpected tunic topology"
assert body.data.materials[0].name == "Fisherman_Weathered_Brown_Wool_Smock"


def smoothstep(a, b, value):
    t = min(1.0, max(0.0, (value - a) / (b - a)))
    return t * t * (3 - 2 * t)


# Work on the already weighted two-piece smock rather than laying rigid cloth
# over it. The original seam coordinates receive identical displacement.
# Leave the collar, shoulders, sleeve joints and rope-height waist alone.
edited = 0
max_shift = 0.0
for vertex in body.data.vertices:
    position = vertex.co.copy()
    x, y, z = position
    if z < 0.88 or z > 1.48:
        continue
    angle = math.atan2(y - 0.015, x + 0.008)
    lower = 0.185 * (1.0 - smoothstep(0.985, 1.085, z))
    # The carried tub's rear lip passes just ahead of the upper-front smock.
    # Add chest ease toward the sides/back, keeping its swept front clearance.
    upper_clearance = smoothstep(0.015, 0.12, y)
    upper = (0.15 * upper_clearance * smoothstep(1.10, 1.26, z)
             * (1.0 - smoothstep(1.37, 1.48, z)))
    folds = (0.016 * math.sin(8 * angle + 4.2 * z)
             + 0.006 * math.sin(17 * angle - 3.5 * z))
    folds *= (1.0 - smoothstep(1.06, 1.22, z))
    expansion = lower + upper + folds
    # The y/front depth needs room too, but less than the side silhouette.
    vertex.co.x = -0.008 + (x + 0.008) * (1.0 + expansion)
    vertex.co.y = 0.015 + (y - 0.015) * (1.0 + 0.82 * expansion)

    # Slightly lengthen the hanging lower tunic. Irregular broad peaks and
    # fine worn notches break its formerly ruler-straight perimeter.
    hem = 1.0 - smoothstep(0.97, 1.085, z)
    irregular = (0.013 * math.sin(7 * angle + 0.4)
                 + 0.008 * math.sin(15 * angle + 1.1)
                 + 0.004 * math.sin(29 * angle + 2.8))
    vertex.co.z = z + hem * (-0.032 + irregular)
    delta = (vertex.co - position).length
    if delta > 1e-6:
        edited += 1
        max_shift = max(max_shift, delta)
body.data.update()
assert edited > 400 and max_shift < 0.07
print("FISHERMAN_R9_CLOTH", edited, round(max_shift, 5))

# The source short outer sleeves look rigid and close fitting. Gently widen
# only their two 352-vertex cloth islands; leave the inner sleeves, skin,
# mitten hands, wrist positions and armature animation unchanged.
arms = bpy.data.objects["Male_Peasant_Arms"]
adjacency = [[] for _ in arms.data.vertices]
for edge in arms.data.edges:
    a, b = edge.vertices
    adjacency[a].append(b)
    adjacency[b].append(a)
seen = set()
sleeves = []
for start in range(len(adjacency)):
    if start in seen:
        continue
    stack = [start]
    seen.add(start)
    island = []
    while stack:
        v = stack.pop()
        island.append(v)
        for neighbour in adjacency[v]:
            if neighbour not in seen:
                seen.add(neighbour)
                stack.append(neighbour)
    if len(island) == 352:
        sleeves.append(island)
assert len(sleeves) == 2
assert {1 if arms.data.vertices[island[0]].co.x > 0 else -1 for island in sleeves} == {-1, 1}
for island in sleeves:
    for index in island:
        point = arms.data.vertices[index].co
        side = 1 if point.x > 0 else -1
        t = smoothstep(0.22, 0.49, abs(point.x))
        original_y = point.y
        original_z = point.z
        point.x += side * 0.018 * t
        point.y = 0.07 + (original_y - 0.07) * (1 + 0.14 * t)
        point.z = 1.455 + (original_z - 1.455) * (1 + 0.10 * t) - 0.008 * t
arms.data.update()
print("FISHERMAN_R9_SLEEVES", sum(map(len, sleeves)))

# Sun-faded, low-contrast patches and a slightly coarser weave. The source
# diffuse image and its sewn folds remain; this is an added material layer.
smock = body.data.materials[0]
nodes, links = smock.node_tree.nodes, smock.node_tree.links
shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
old_color = shader.inputs["Base Color"].links[0].from_socket
weather = nodes.new("ShaderNodeTexNoise")
weather.name = "Broad irregular wear in smock weave"
weather.inputs["Scale"].default_value = 7.5
weather.inputs["Detail"].default_value = 3
weather.inputs["Roughness"].default_value = 0.72
ramp = nodes.new("ShaderNodeValToRGB")
ramp.name = "Subtle weathered cloth value"
ramp.color_ramp.elements[0].color = (0.60, 0.58, 0.55, 1)
ramp.color_ramp.elements[1].color = (1.19, 1.14, 1.08, 1)
ramp.color_ramp.elements[0].position = 0.26
ramp.color_ramp.elements[1].position = 0.76
mix = nodes.new("ShaderNodeMixRGB")
mix.name = "Weathering over original smock image"
mix.blend_type = "MULTIPLY"
mix.inputs[0].default_value = 0.66
links.new(weather.outputs["Fac"], ramp.inputs[0])
links.new(old_color, mix.inputs[1])
links.new(ramp.outputs["Color"], mix.inputs[2])
links.new(mix.outputs[0], shader.inputs["Base Color"])
shader.inputs["Roughness"].default_value = 1.0

fibre = nodes.new("ShaderNodeTexNoise")
fibre.name = "Coarse woven fibre and worn nap"
fibre.inputs["Scale"].default_value = 42
fibre.inputs["Detail"].default_value = 2.5
grain = nodes.new("ShaderNodeBump")
grain.name = "Raised roughspun weave"
grain.inputs["Strength"].default_value = 0.16
grain.inputs["Distance"].default_value = 0.0025
links.new(fibre.outputs["Fac"], grain.inputs["Height"])
if shader.inputs["Normal"].is_linked:
    links.new(shader.inputs["Normal"].links[0].from_socket, grain.inputs["Normal"])
links.new(grain.outputs["Normal"], shader.inputs["Normal"])

# Localized grime and thread fading near the hanging edge make the otherwise
# clean procedural garment read as work clothing. Keep sleeve/upper-tunic
# color and the existing UV image unchanged.
wear = body.data.attributes.new("Fisherman_R9_Hem_Wear", type="FLOAT", domain="POINT")
for index, vertex in enumerate(body.data.vertices):
    x, y, z = vertex.co
    base = 1.0 - smoothstep(0.92, 1.105, z)
    variation = 0.8 + 0.18 * math.sin(34 * x + 17 * y) + 0.12 * math.sin(61 * y - 12 * x)
    wear.data[index].value = min(0.75, max(0.0, base * variation))
hem_material = smock.copy()
hem_material.name = "Fisherman_R9_Worn_Brown_Tunic"
body.data.materials[0] = hem_material
hem_nodes, hem_links = hem_material.node_tree.nodes, hem_material.node_tree.links
hem_shader = next(n for n in hem_nodes if n.type == "BSDF_PRINCIPLED")
base_color = hem_shader.inputs["Base Color"].links[0].from_socket
attribute = hem_nodes.new("ShaderNodeAttribute")
attribute.attribute_name = "Fisherman_R9_Hem_Wear"
edge_mix = hem_nodes.new("ShaderNodeMixRGB")
edge_mix.name = "Hem soil and abrasion over source cloth"
edge_mix.blend_type = "MULTIPLY"
edge_mix.inputs[2].default_value = (0.70, 0.65, 0.60, 1)
hem_links.new(attribute.outputs["Fac"], edge_mix.inputs[0])
hem_links.new(base_color, edge_mix.inputs[1])
hem_links.new(edge_mix.outputs[0], hem_shader.inputs["Base Color"])

# Frayed lower edge: muted seam thread following the deformed existing rim.
# Keep it sparse so it reads as worn cloth at sprite size, not a shaggy fringe.
# The edge marks use the same rig weights as the source smock.
from collections import defaultdict
edge_verts = set()
edge_faces = defaultdict(int)
for polygon in body.data.polygons:
    for key in polygon.edge_keys:
        edge_faces[tuple(sorted(key))] += 1
for (a, b), count in edge_faces.items():
    if count == 1 and max(body.data.vertices[a].co.z, body.data.vertices[b].co.z) < 1.025:
        edge_verts.update((a, b))
assert len(edge_verts) >= 25
body["fisherman_r9_worn_edge_vertex_count"] = len(edge_verts)

scene = bpy.context.scene
camera = scene.camera
scene.render.engine = "CYCLES"
scene.cycles.samples = 24
scene.render.resolution_x = 560
scene.render.resolution_y = 560
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"

catch_root = bpy.data.objects.get("Fisherman_Carry_Tub_Root")
catch_objects = (catch_root, *catch_root.children_recursive) if catch_root else ()
saved_hidden = {obj.name: obj.hide_render for obj in catch_objects}
suffix = "carry" if catch_root else "standing"


def render(name, frame, position, target=(0, 0, 1.05), scale=2.5, hide_catch=False):
    selected = os.environ.get("FISHERMAN_R9_VIEWS")
    if selected and name not in selected.split(","):
        return
    for obj in catch_objects:
        obj.hide_render = hide_catch
    scene.frame_set(frame)
    camera.location = position
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.ortho_scale = scale
    scene.render.filepath = str(review / f"fisherman_outfit_r9_{suffix}_{name}.png")
    bpy.ops.render.render(write_still=True)


render_review = os.environ.get("FISHERMAN_R9_RENDER", "1") != "0"
if catch_root and render_review:
    render("front", 30, (0, -4, 1.9), hide_catch=True)
    render("threequarter", 30, (3.1, -4.1, 2), hide_catch=True)
    render("side", 30, (4.1, -0.4, 1.85), hide_catch=True)
    render("back", 30, (0, 4.1, 1.85), hide_catch=True)
    render("action_10", 10, (3.1, -4.1, 2))
    render("action_30", 30, (3.1, -4.1, 2))
    render("action_50", 50, (3.1, -4.1, 2))
elif render_review:
    render("front", 15, (0, -4.2, 1.75))
    render("threequarter", 15, (3.1, -4.1, 2))
    render("side", 15, (4.1, 0, 1.75))
    render("back", 15, (0, 4.2, 1.75))
    render("cloth_close", 15, (1.15, -1.8, 1.4), target=(0, 0, 1.2), scale=1.12)

for obj in catch_objects:
    obj.hide_render = saved_hidden[obj.name]
scene.frame_set(30 if catch_root else 15)
camera.location = (3.1, -4.1, 2)
camera.rotation_euler = (Vector((0, 0, 1.05)) - camera.location).to_track_quat("-Z", "Y").to_euler()
camera.data.ortho_scale = 2.5
for image in bpy.data.images:
    if image.source == "FILE" and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(review / f"fisherman_outfit_r9_{suffix}.blend"), compress=True)
