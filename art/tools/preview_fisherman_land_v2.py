"""Second, non-destructive Quaternius fisherman outfit review.

Open fisherman_land_v1.blend with headless Blender. R1 remains untouched.
The source peasant mesh and rig provide the tunic, arms, legs, and footwear.
"""
from pathlib import Path
import os
import bpy
import bmesh
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1] / "fishing" / "review"
RIG = bpy.data.objects["Fisherman_CC0_Rig"]


def cloth_material(name, dark, light, grain=75, roughness=0.9, bump=0.006):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness
    coord = nodes.new("ShaderNodeTexCoord")
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = grain
    noise.inputs["Detail"].default_value = 2.5
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.22
    ramp.color_ramp.elements[0].color = (*dark, 1)
    ramp.color_ramp.elements[1].position = 0.78
    ramp.color_ramp.elements[1].color = (*light, 1)
    normal = nodes.new("ShaderNodeBump")
    normal.inputs["Strength"].default_value = 0.20
    normal.inputs["Distance"].default_value = bump
    links.new(coord.outputs["Generated"], noise.inputs["Vector"])
    links.new(noise.outputs["Fac"], ramp.inputs[0])
    links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    links.new(noise.outputs["Fac"], normal.inputs["Height"])
    links.new(normal.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def isolate_surface(source, name, keep, material, offset):
    """Duplicate only vertices of an existing weighted Quaternius mesh."""
    copy = source.copy()
    copy.data = source.data.copy()
    bpy.context.collection.objects.link(copy)
    copy.name = name
    mesh = copy.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.index not in keep], context="VERTS")
    bm.to_mesh(mesh)
    bm.free()
    for v in mesh.vertices:
        v.co += v.normal * offset
    mesh.materials.clear()
    mesh.materials.append(material)
    return copy


def weighted_head_points():
    head = bpy.data.objects["SuperHero_Male"]
    evaluated = head.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = evaluated.to_mesh()
    points = [head.matrix_world @ v.co for v in mesh.vertices]
    evaluated.to_mesh_clear()
    return head, points


# Retain R1's fitted hat mesh. A fine irregular grain reads as woven fibre
# without the pronounced chevrons that projected cross-bands make on a dome.
hat = bpy.data.objects["Fisherman_Woven_Sun_Hat"]
weave = cloth_material("Fisherman_Deep_Brown_Woven_Hat", (0.026, 0.012, 0.005), (0.14, 0.065, 0.023), 145, 0.92, 0.006)
hat.data.materials.clear()
hat.data.materials.append(weave)
bpy.data.objects["Fisherman_Hat_Band"].data.materials.clear()
bpy.data.objects["Fisherman_Hat_Band"].data.materials.append(
    cloth_material("Fisherman_Dark_Brown_Hat_Band", (0.022, 0.010, 0.005), (0.065, 0.028, 0.011), 35)
)

# Quaternius's painted facial texture is preserved; the beard/hair are fitted
# surface copies with the same original vertex weights, not floating spheres.
head, points = weighted_head_points()
hair_mat = cloth_material("Fisherman_Dark_Chestnut_Hair", (0.020, 0.009, 0.004), (0.09, 0.038, 0.014), 110)
old_hair = bpy.data.objects.get("Fisherman_Quaternius_Head_Geometry_Short_Hair")
if old_hair:
    bpy.data.objects.remove(old_hair, do_unlink=True)
hair_indices = {
    i for i, p in enumerate(points)
    if (p.z > 1.685 or (p.z > 1.635 and p.y > -0.025) or
        (p.z > 1.625 and abs(p.x) > 0.077 and p.y < -0.015))
}
hair = isolate_surface(head, "Fisherman_Quaternius_Fitted_Short_Hair", hair_indices, hair_mat, 0.008)
print("R2_HAIR", len(hair.data.vertices))

# The base face UV is mapped intact. Add a soft dark beard only to the lower
# jaw region (measured from the Quaternius UVs); it will deform with the face
# and cannot detach at the neck like an overlaid polygon shell.
face_mat = head.data.materials[0]
nodes, links = face_mat.node_tree.nodes, face_mat.node_tree.links
bsdf = nodes.get("Principled BSDF")
base_color = bsdf.inputs["Base Color"].links[0].from_socket
texcoord = nodes.new("ShaderNodeTexCoord")
separate = nodes.new("ShaderNodeSeparateXYZ")
links.new(texcoord.outputs["UV"], separate.inputs[0])
elliptic_terms = []
for socket, center, radius in ((separate.outputs["X"], 0.225, 0.112),
                               (separate.outputs["Y"], 0.715, 0.062)):
    subtract = nodes.new("ShaderNodeMath")
    subtract.operation = "SUBTRACT"
    subtract.inputs[1].default_value = center
    links.new(socket, subtract.inputs[0])
    divide = nodes.new("ShaderNodeMath")
    divide.operation = "DIVIDE"
    divide.inputs[1].default_value = radius
    links.new(subtract.outputs[0], divide.inputs[0])
    power = nodes.new("ShaderNodeMath")
    power.operation = "MULTIPLY"
    links.new(divide.outputs[0], power.inputs[0])
    links.new(divide.outputs[0], power.inputs[1])
    elliptic_terms.append(power.outputs[0])
sum_terms = nodes.new("ShaderNodeMath")
sum_terms.operation = "ADD"
links.new(elliptic_terms[0], sum_terms.inputs[0])
links.new(elliptic_terms[1], sum_terms.inputs[1])
fade = nodes.new("ShaderNodeMapRange")
fade.clamp = True
fade.inputs["From Min"].default_value = 0.40
fade.inputs["From Max"].default_value = 1.05
fade.inputs["To Min"].default_value = 0.96
fade.inputs["To Max"].default_value = 0.0
links.new(sum_terms.outputs[0], fade.inputs["Value"])
beard_mix = nodes.new("ShaderNodeMixRGB")
beard_mix.blend_type = "MIX"
beard_mix.inputs[2].default_value = (0.034, 0.015, 0.006, 1)
links.new(fade.outputs[0], beard_mix.inputs[0])
links.new(base_color, beard_mix.inputs[1])
links.new(beard_mix.outputs[0], bsdf.inputs["Base Color"])

# Remove only the two tiny, free-standing diamond sleeve plates. Each is a
# 57-vertex Quaternius mesh island; the cloth sleeve and glove remain.
arms = bpy.data.objects["Male_Peasant_Arms"]
mesh = arms.data
bm = bmesh.new()
bm.from_mesh(mesh)
bm.verts.ensure_lookup_table()
seen = set()
plates = []
for vertex in bm.verts:
    if vertex in seen:
        continue
    stack = [vertex]
    seen.add(vertex)
    island = []
    while stack:
        v = stack.pop()
        island.append(v)
        for edge in v.link_edges:
            other = edge.other_vert(v)
            if other not in seen:
                seen.add(other)
                stack.append(other)
    if len(island) == 57:
        plates.extend(island)
assert len(plates) == 114, f"Expected two 57-vertex sleeve plates, got {len(plates)} vertices"
bmesh.ops.delete(bm, geom=plates, context="VERTS")
bm.to_mesh(mesh)
bm.free()
print("R2_SLEEVE_PLATES_REMOVED", len(plates))

# The tiny bright studs on the leather shoulder tabs are separate islands in
# the tunic body, not in the arm mesh. Remove those four-per-side accents too.
body = bpy.data.objects["Male_Peasant_Body"]
bm = bmesh.new()
bm.from_mesh(body.data)
bm.verts.ensure_lookup_table()
seen = set()
studs = []
for vertex in bm.verts:
    if vertex in seen:
        continue
    stack = [vertex]
    seen.add(vertex)
    island = []
    while stack:
        v = stack.pop()
        island.append(v)
        for edge in v.link_edges:
            other = edge.other_vert(v)
            if other not in seen:
                seen.add(other)
                stack.append(other)
    if len(island) in (14, 4):
        studs.extend(island)
bmesh.ops.delete(bm, geom=studs, context="VERTS")
bm.to_mesh(body.data)
bm.free()
print("R2_SHOULDER_STUDS_REMOVED", len(studs))

# Retain the source tunic image/trim and overlay fine uneven fibres in the
# material normal. This affects the entire cloth, not per-sprite paint.
tunic = bpy.data.materials["Fisherman_Unbleached_Linen_Tunic_Draft"]
nodes, links = tunic.node_tree.nodes, tunic.node_tree.links
bsdf = nodes.get("Principled BSDF")
bsdf.inputs["Roughness"].default_value = 0.87
old_normal = bsdf.inputs["Normal"].links[0].from_socket if bsdf.inputs["Normal"].is_linked else None
fibre = nodes.new("ShaderNodeTexNoise")
fibre.inputs["Scale"].default_value = 170
fibre.inputs["Roughness"].default_value = 0.76
fibre_bump = nodes.new("ShaderNodeBump")
fibre_bump.inputs["Strength"].default_value = 0.25
fibre_bump.inputs["Distance"].default_value = 0.0035
links.new(fibre.outputs["Fac"], fibre_bump.inputs["Height"])
if old_normal:
    links.new(old_normal, fibre_bump.inputs["Normal"])
links.new(fibre_bump.outputs["Normal"], bsdf.inputs["Normal"])

# Give the linen a mild uneven yarn colour, while retaining the Quaternius
# painted folds, fastening, and base texture beneath it.
base_tunic_color = bsdf.inputs["Base Color"].links[0].from_socket
grain = nodes.new("ShaderNodeTexNoise")
grain.inputs["Scale"].default_value = 125
grain.inputs["Detail"].default_value = 2
grain_ramp = nodes.new("ShaderNodeValToRGB")
grain_ramp.color_ramp.elements[0].position = 0.27
grain_ramp.color_ramp.elements[0].color = (0.80, 0.77, 0.72, 1)
grain_ramp.color_ramp.elements[1].position = 0.73
grain_ramp.color_ramp.elements[1].color = (1.06, 1.03, 0.99, 1)
links.new(grain.outputs["Fac"], grain_ramp.inputs[0])
rough_mix = nodes.new("ShaderNodeMixRGB")
rough_mix.blend_type = "MULTIPLY"
rough_mix.inputs[0].default_value = 1.0
links.new(base_tunic_color, rough_mix.inputs[1])
links.new(grain_ramp.outputs["Color"], rough_mix.inputs[2])
links.new(rough_mix.outputs["Color"], bsdf.inputs["Base Color"])

# Retain the intact Quaternius Peasant boots for this review. The locally
# available Peasant and Ranger outfits both have tall boots; a quick
# boot-shaft cutout trial revealed open lace slots and was rejected.

# Four matching angles, using R1's camera/light setup and pose.
scene = bpy.context.scene
scene.cycles.samples = 24
camera = scene.camera
views = [
    ("front", (0, -4.2, 1.75)),
    ("three_quarter", (3.1, -4.1, 2.0)),
    ("side", (4.1, 0, 1.75)),
    ("back", (0, 4.2, 1.75)),
]
requested = set(os.environ.get("FISHERMAN_PREVIEW_VIEWS", "front,three_quarter,side,back").split(","))
for label, position in views:
    if label not in requested:
        continue
    camera.location = position
    camera.rotation_euler = (Vector((0, 0, 1.05)) - camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = str(ROOT / f"fisherman_land_v2_{label}.png")
    bpy.ops.render.render(write_still=True)

bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / "fisherman_land_v2.blend"))
