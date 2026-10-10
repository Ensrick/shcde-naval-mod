"""Render a land fisherman outfit draft from the Quaternius/Iolla review scene.

Run headlessly with art/fishing/review/fishing_source_review.blend open. The
approved source scene is never overwritten. This is a costume review, not a
walking animation or an installed game sprite.
"""
from pathlib import Path
import math
import os
import bpy
import bmesh
from mathutils import Vector

ART = Path(__file__).resolve().parents[1]
REVIEW = ART / "fishing" / "review"
ASSETS = ART / "fishing" / "assets" / "quaternius"
RIG = bpy.data.objects["Fisherman_CC0_Rig"]


def under_rig(obj):
    node = obj
    while node is not None:
        if node == RIG:
            return True
        node = node.parent
    return False


# Remove review boat, floorboards, sea, lights, and camera. Preserve all source
# Quaternius character meshes and the approved full-body pose.
for obj in list(bpy.data.objects):
    if not under_rig(obj):
        bpy.data.objects.remove(obj, do_unlink=True)
RIG.location = (0, 0, -0.04)
bpy.context.view_layer.update()


def simple_material(name, color, roughness=0.85):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = roughness
    mat.diffuse_color = (*color, 1)
    return mat


# The base texture contains Quaternius's face, hairline, and skin detail. The
# flat material in the source fitting preview hid the painted hair entirely.
head = bpy.data.objects["SuperHero_Male"]
skin = bpy.data.materials.new("Fisherman_Quaternius_Sun_Tan_Head_And_Hair")
skin.use_nodes = True
nodes, links = skin.node_tree.nodes, skin.node_tree.links
bsdf = nodes.get("Principled BSDF")
bsdf.inputs["Roughness"].default_value = 0.73
tex = nodes.new("ShaderNodeTexImage")
tex.image = bpy.data.images.load(str(ASSETS / "T_Superhero_Male_Dark.png"), check_existing=True)
tex.image.colorspace_settings.name = "sRGB"
warm = nodes.new("ShaderNodeMixRGB")
warm.blend_type = "MULTIPLY"
warm.inputs[0].default_value = 1.0
warm.inputs[2].default_value = (0.96, 0.87, 0.77, 1)
links.new(tex.outputs["Color"], warm.inputs[1])
links.new(warm.outputs["Color"], bsdf.inputs["Base Color"])
head.data.materials.clear()
head.data.materials.append(skin)

# Make a close-cropped hair layer from the *same Quaternius head geometry*.
# Its armature and weights remain intact, so the hairline follows the head in
# later walking animation rather than sitting at a fixed world position.
depsgraph = bpy.context.evaluated_depsgraph_get()
evaluated = head.evaluated_get(depsgraph).to_mesh()
scalp_vertices = {
    v.index for v in evaluated.vertices
    if (head.matrix_world @ v.co).z > 1.67
}
head.evaluated_get(depsgraph).to_mesh_clear()
hair = head.copy()
hair.data = head.data.copy()
bpy.context.collection.objects.link(hair)
hair.name = "Fisherman_Quaternius_Head_Geometry_Short_Hair"
mesh = hair.data
bm = bmesh.new()
bm.from_mesh(mesh)
bm.verts.ensure_lookup_table()
bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.index not in scalp_vertices], context="VERTS")
bm.to_mesh(mesh)
bm.free()
for vertex in mesh.vertices:
    vertex.co += vertex.normal * 0.005
hair_mat = simple_material("Fisherman_Short_Dark_Hair", (0.055, 0.032, 0.018))
mesh.materials.clear()
mesh.materials.append(hair_mat)

# The tunic was green-olive. Lighten/desaturate only the Quaternius body and
# sleeves to a practical, sun-faded unbleached linen. Leave trousers, leather
# footwear, and the source texture artwork untouched.
tunic = bpy.data.materials["MI_Peasant"].copy()
tunic.name = "Fisherman_Unbleached_Linen_Tunic_Draft"
n, lk = tunic.node_tree.nodes, tunic.node_tree.links
source = n.get("Mix")
bs = n.get("Principled BSDF")
grade = n.new("ShaderNodeHueSaturation")
grade.inputs["Saturation"].default_value = 0.66
grade.inputs["Value"].default_value = 1.10
lk.new(source.outputs["Result"], grade.inputs["Color"])
linen_tint = n.new("ShaderNodeMixRGB")
linen_tint.blend_type = "MULTIPLY"
linen_tint.inputs[0].default_value = 1.0
linen_tint.inputs[2].default_value = (1.0, 0.92, 0.80, 1)
lk.new(grade.outputs["Color"], linen_tint.inputs[1])
lk.new(linen_tint.outputs["Color"], bs.inputs["Base Color"])
for name in ("Male_Peasant_Body", "Male_Peasant_Arms"):
    obj = bpy.data.objects[name]
    for i, material in enumerate(obj.data.materials):
        if material and material.name == "MI_Peasant":
            obj.data.materials[i] = tunic


def woven_material():
    mat = simple_material("Fisherman_Woven_Hat_Weathered_Straw", (0.46, 0.34, 0.18))
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bs = nodes.get("Principled BSDF")
    coord = nodes.new("ShaderNodeTexCoord")
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 180
    noise.inputs["Detail"].default_value = 2
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.20
    ramp.color_ramp.elements[0].color = (0.24, 0.17, 0.075, 1)
    ramp.color_ramp.elements[1].position = 0.8
    ramp.color_ramp.elements[1].color = (0.69, 0.53, 0.29, 1)
    links.new(coord.outputs["Generated"], noise.inputs["Vector"])
    links.new(noise.outputs["Fac"], ramp.inputs[0])
    links.new(ramp.outputs["Color"], bs.inputs["Base Color"])
    return mat


straw = woven_material()
band = simple_material("Fisherman_Hat_Band_Faded_Brown", (0.12, 0.09, 0.055))
head_bone = RIG.pose.bones["Head"]
bone_origin = RIG.matrix_world @ head_bone.head
cx, cy = bone_origin.x + 0.005, bone_origin.y - 0.002
brim_z = bone_origin.z + 0.174


def ring_mesh(name, rings, material):
    count = 40
    verts = []
    for rx, ry, z in rings:
        for i in range(count):
            angle = 2 * math.pi * i / count
            undulation = 0.002 * math.sin(5 * angle)
            verts.append((cx + rx * math.cos(angle), cy + ry * math.sin(angle), z + undulation))
    faces = []
    for j in range(len(rings) - 1):
        for i in range(count):
            ni = (i + 1) % count
            faces.append((j * count + i, j * count + ni, (j + 1) * count + ni, (j + 1) * count + i))
    faces.append(tuple((len(rings) - 1) * count + i for i in range(count)))
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(material)
    for poly in mesh.polygons:
        poly.use_smooth = True
    world = obj.matrix_world.copy()
    obj.parent = RIG
    obj.parent_type = "BONE"
    obj.parent_bone = "Head"
    obj.matrix_world = world
    return obj


# A restrained low crown and moderate brim: practical sun protection, while
# remaining legible in the eventual small sprites. This hat is an inferred
# working design, not claimed as an excavated fisherman's uniform.
ring_mesh("Fisherman_Woven_Sun_Hat", [
    (0.104, 0.111, brim_z + 0.001),
    (0.182, 0.166, brim_z - 0.010),
    (0.187, 0.171, brim_z - 0.008),
    (0.111, 0.117, brim_z + 0.012),
    (0.106, 0.112, brim_z + 0.034),
    (0.103, 0.108, brim_z + 0.092),
    (0.085, 0.090, brim_z + 0.122),
    (0.04, 0.042, brim_z + 0.131),
], straw)
ring_mesh("Fisherman_Hat_Band", [
    (0.109, 0.115, brim_z + 0.014),
    (0.109, 0.115, brim_z + 0.037),
], band)


scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 24
scene.cycles.use_denoising = True
scene.render.threads_mode = "FIXED"
scene.render.threads = 2
scene.render.resolution_x = 800
scene.render.resolution_y = 1000
scene.render.resolution_percentage = 100
scene.view_settings.view_transform = "AgX"

ground = simple_material("Review_Ground", (0.25, 0.27, 0.26))
bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, -0.004))
bpy.context.object.name = "Review_Ground_Only"
bpy.context.object.data.materials.append(ground)
world = bpy.data.worlds.new("Fisherman_Land_Review_World")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.44, 0.48, 0.51, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.65
scene.world = world
for label, position, energy, size in [
    ("Key", (-3.4, -4, 5), 700, 3.5),
    ("Fill", (3.4, -2, 3), 350, 3.5),
]:
    data = bpy.data.lights.new(label, "AREA")
    data.energy = energy
    data.shape = "DISK"
    data.size = size
    light = bpy.data.objects.new(label, data)
    scene.collection.objects.link(light)
    light.location = position
    light.rotation_euler = (Vector((0, 0, 1)) - light.location).to_track_quat("-Z", "Y").to_euler()

camera_data = bpy.data.cameras.new("Fisherman_Land_Review")
camera = bpy.data.objects.new("Fisherman_Land_Review", camera_data)
scene.collection.objects.link(camera)
scene.camera = camera
camera_data.type = "ORTHO"
camera_data.ortho_scale = 2.52
REVIEW.mkdir(parents=True, exist_ok=True)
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
    scene.render.filepath = str(REVIEW / ("fisherman_land_v1_" + label + ".png"))
    bpy.ops.render.render(write_still=True)

bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / "fisherman_land_v1.blend"))
