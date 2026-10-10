"""Replace the fisherman's rigid belt with twine and soften his tunic.

Headless review build from fisherman_land_v5.blend. The hood, hair, face,
pants, boots, and rig are preserved. No sprite or game installation occurs.
"""
from pathlib import Path
from collections import Counter
import math
import os

import bpy
import bmesh
from mathutils import Vector

REVIEW = Path(__file__).resolve().parents[1] / "fishing" / "review"
RIG = bpy.data.objects["Fisherman_CC0_Rig"]
body = bpy.data.objects["Male_Peasant_Body"]


def islands(bm):
    bm.verts.ensure_lookup_table()
    seen = set()
    result = []
    for start in bm.verts:
        if start in seen:
            continue
        stack = [start]
        seen.add(start)
        component = []
        while stack:
            vertex = stack.pop()
            component.append(vertex)
            for edge in vertex.link_edges:
                other = edge.other_vert(vertex)
                if other not in seen:
                    seen.add(other)
                    stack.append(other)
        result.append(component)
    return result


bm = bmesh.new()
bm.from_mesh(body.data)
groups = islands(bm)
counts = Counter(len(group) for group in groups)
if (counts[178], counts[36], counts[10], counts[12]) != (8, 1, 8, 3):
    raise RuntimeError(f"Unexpected belt topology: {counts}")
to_remove = [vertex for group in groups if len(group) in (178, 36, 10) for vertex in group]
if len(to_remove) != 1540:
    raise RuntimeError(f"Belt selection is not 1540 vertices: {len(to_remove)}")
bmesh.ops.delete(bm, geom=to_remove, context="VERTS")
print("FISHERMAN_BELT_REMOVED", len(to_remove))

# The three front tabs are discrete islands but hiding them exposes dark
# source-texture holes. Keep their geometry and give them a soft sewn-cloth
# surface rather than the original near-black rigid fastener finish.
tab_material = bpy.data.materials.new("Fisherman_Sewn_Brown_Cloth_Tabs")
tab_material.use_nodes = True
tab_shader = tab_material.node_tree.nodes.get("Principled BSDF")
tab_shader.inputs["Base Color"].default_value = (0.048, 0.035, 0.023, 1)
tab_shader.inputs["Roughness"].default_value = 0.98
body.data.materials.append(tab_material)
tab_islands = [group for group in islands(bm) if len(group) == 12]
if len(tab_islands) != 3:
    raise RuntimeError("Expected three retained cloth closure tabs")
for group in tab_islands:
    for vertex in group:
        for face in vertex.link_faces:
            face.material_index = 1

# Expand the two continuous garment shells, preserving the shoulders, collar
# and arm attachment. Cinch the shape at rope height, and let the torso and
# hem billow on either side. Small broad folds break the rigid silhouette.
cloth_islands = [group for group in islands(bm) if len(group) > 400]
if sorted(len(group) for group in cloth_islands) != [491, 593]:
    raise RuntimeError("Unexpected tunic-shell islands")
moved = 0
max_shift = 0.0
for group in cloth_islands:
    for vertex in group:
        x, y, z = vertex.co
        if z < 0.86 or z > 1.43:
            continue
        lateral = max(0.0, min(1.0, (0.30 - abs(x)) / 0.10))
        lateral = lateral * lateral * (3 - 2 * lateral)
        upper = 0.110 * math.exp(-((z - 1.23) / 0.18) ** 2)
        lower = 0.120 * math.exp(-((z - 0.93) / 0.13) ** 2)
        cinch = 0.090 * math.exp(-((z - 1.065) / 0.048) ** 2)
        expansion = 1.0 + lateral * (upper + lower - cinch)
        angle = math.atan2(y - 0.015, x + 0.008)
        fold = 0.0045 * math.sin(7 * angle + 2.0 * z) * lateral
        fold *= max(0.0, min(1.0, (1.42 - z) / 0.22))
        new_x = -0.008 + (x + 0.008) * expansion + fold * math.cos(angle)
        new_y = 0.015 + (y - 0.015) * expansion + fold * math.sin(angle)
        shift = math.hypot(new_x - x, new_y - y)
        if shift > 1e-6:
            vertex.co.x = new_x
            vertex.co.y = new_y
            moved += 1
            max_shift = max(max_shift, shift)
bm.to_mesh(body.data)
bm.free()
body.data.update()
print("FISHERMAN_TUNIC_LOOSENED", moved, round(max_shift, 5))

# Retain the donor smock's painted colour and seams, adding only a restrained
# irregular fibre finish. No metal or glossy response is introduced.
fabric = bpy.data.materials["Fisherman_Weathered_Brown_Wool_Smock"]
nodes, links = fabric.node_tree.nodes, fabric.node_tree.links
shader = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
shader.inputs["Roughness"].default_value = 0.98
base_tint = next(node for node in nodes if node.name == "brown weathered smock")
base_tint.inputs[2].default_value = (0.285, 0.225, 0.185, 1)
previous_color = shader.inputs["Base Color"].links[0].from_socket
noise = nodes.new("ShaderNodeTexNoise")
noise.name = "Subtle rough-spun wool fibres"
noise.inputs["Scale"].default_value = 135
noise.inputs["Detail"].default_value = 2.0
color_ramp = nodes.new("ShaderNodeValToRGB")
color_ramp.color_ramp.elements[0].color = (0.88, 0.86, 0.82, 1)
color_ramp.color_ramp.elements[1].color = (1.06, 1.04, 1.00, 1)
mix = nodes.new("ShaderNodeMixRGB")
mix.blend_type = "MULTIPLY"
mix.inputs[0].default_value = 0.75
links.new(previous_color, mix.inputs[1])
links.new(noise.outputs["Fac"], color_ramp.inputs[0])
links.new(color_ramp.outputs["Color"], mix.inputs[2])
links.new(mix.outputs[0], shader.inputs["Base Color"])
bump = nodes.new("ShaderNodeBump")
bump.inputs["Strength"].default_value = 0.13
bump.inputs["Distance"].default_value = 0.0018
links.new(noise.outputs["Fac"], bump.inputs["Height"])
if shader.inputs["Normal"].is_linked:
    links.new(shader.inputs["Normal"].links[0].from_socket, bump.inputs["Normal"])
links.new(bump.outputs["Normal"], shader.inputs["Normal"])


def twine_material(name, dark, light):
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shader = nodes.get("Principled BSDF")
    shader.inputs["Roughness"].default_value = 1.0
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 170
    noise.inputs["Detail"].default_value = 2.0
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (*dark, 1)
    ramp.color_ramp.elements[1].color = (*light, 1)
    links.new(noise.outputs["Fac"], ramp.inputs[0])
    links.new(ramp.outputs["Color"], shader.inputs["Base Color"])
    return material


twine = [
    twine_material("Fisherman_Twine_Fibre_1", (0.023, 0.018, 0.012), (0.085, 0.067, 0.041)),
    twine_material("Fisherman_Twine_Fibre_2", (0.020, 0.016, 0.011), (0.075, 0.060, 0.039)),
    twine_material("Fisherman_Twine_Fibre_3", (0.027, 0.021, 0.014), (0.092, 0.073, 0.046)),
]


def braided_line(name, centers, closed=False, turns=15):
    """Three slender intertwined fibre strands around a path in world space."""
    total = len(centers)
    for strand in range(3):
        curve = bpy.data.curves.new(f"{name}_Strand_{strand+1}", "CURVE")
        curve.dimensions = "3D"
        curve.resolution_u = 16
        curve.bevel_depth = 0.00235
        curve.bevel_resolution = 2
        spline = curve.splines.new("POLY")
        spline.points.add(total - 1)
        spline.use_cyclic_u = closed
        for index, center in enumerate(centers):
            prev = centers[(index - 1) % total] if closed else centers[max(0, index - 1)]
            next_ = centers[(index + 1) % total] if closed else centers[min(total - 1, index + 1)]
            tangent = (next_ - prev).normalized()
            helper = Vector((0, 0, 1)) if abs(tangent.z) < 0.8 else Vector((0, 1, 0))
            normal = tangent.cross(helper).normalized()
            binormal = tangent.cross(normal).normalized()
            phase = 2 * math.pi * (turns * index / total + strand / 3)
            point = center + 0.0035 * (math.cos(phase) * normal + math.sin(phase) * binormal)
            spline.points[index].co = (*point, 1)
        obj = bpy.data.objects.new(curve.name, curve)
        bpy.context.collection.objects.link(obj)
        curve.materials.append(twine[strand])
        world = obj.matrix_world.copy()
        obj.parent = RIG
        obj.parent_type = "BONE"
        obj.parent_bone = "spine_01"
        obj.matrix_world = world


loop = []
for index in range(192):
    t = 2 * math.pi * index / 192
    loop.append(Vector((-0.008 + 0.164 * math.cos(t),
                        0.018 + 0.132 * math.sin(t),
                        1.069 + 0.003 * math.sin(3 * t + 0.3))))
braided_line("Fisherman_Twine_Waist_Wrap", loop, closed=True, turns=30)

# Tie at the front: two modest bow loops and two free ends over the smock.
front_y = -0.126
for side in (-1, 1):
    bow = []
    for index in range(61):
        t = 2 * math.pi * index / 60
        envelope = math.sin(t / 2) ** 2
        bow.append(Vector((-0.012 + side * 0.032 * envelope * math.cos(t),
                           front_y - 0.002 * math.sin(t),
                           1.068 + 0.019 * envelope * math.sin(t))))
    braided_line(f"Fisherman_Twine_Knot_Loop_{side}", bow, turns=5)
    tail = []
    for index in range(49):
        t = index / 48
        tail.append(Vector((-0.012 + side * (0.006 + 0.025 * t) + 0.004 * math.sin(math.pi * t),
                            front_y - 0.003 + 0.005 * t,
                            1.065 - (0.105 if side < 0 else 0.145) * t)))
    braided_line(f"Fisherman_Twine_Free_End_{side}", tail, turns=11)

scene = bpy.context.scene
scene.frame_set(15)
camera = scene.camera
base_scale = camera.data.ortho_scale
views = [
    ("front", (0, -4.2, 1.75), (0, 0, 1.05)),
    ("three_quarter", (3.1, -4.1, 2.0), (0, 0, 1.05)),
    ("side", (4.1, 0, 1.75), (0, 0, 1.05)),
    ("back", (0, 4.2, 1.75), (0, 0, 1.05)),
    ("waist_front", (0, -1.4, 1.15), (0, 0, 1.10)),
    ("waist_side", (1.4, 0, 1.15), (0, 0, 1.10)),
]
requested = set(os.environ.get("FISHERMAN_PREVIEW_VIEWS", ",".join(v[0] for v in views)).split(","))
for label, position, target in views:
    if label not in requested:
        continue
    camera.location = position
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.ortho_scale = 0.72 if label.startswith("waist_") else base_scale
    scene.render.filepath = str(REVIEW / f"fisherman_land_v6_{label}.png")
    bpy.ops.render.render(write_still=True)

for image in bpy.data.images:
    if image.source == "FILE" and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / "fisherman_land_v6.blend"))
