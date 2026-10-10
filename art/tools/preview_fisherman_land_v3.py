"""Review a weathered fishing smock and soft hood on the Quaternius fisherman.

Open the locally generated fisherman_land_v2.blend headlessly. This creates a
new review scene and stills; neither the R2 source nor installed game is edited.
"""
from pathlib import Path
import math
import os
import bpy
from mathutils import Vector

REVIEW = Path(__file__).resolve().parents[1] / "fishing" / "review"
RIG = bpy.data.objects["Fisherman_CC0_Rig"]


def color_multiply(material, color, label):
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shader = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
    previous = shader.inputs["Base Color"].links[0].from_socket
    mix = nodes.new("ShaderNodeMixRGB")
    mix.name = label
    mix.blend_type = "MULTIPLY"
    mix.inputs[0].default_value = 1.0
    mix.inputs[2].default_value = (*color, 1)
    links.new(previous, mix.inputs[1])
    links.new(mix.outputs[0], shader.inputs["Base Color"])
    return shader


# Dark hair is a material adjustment to the original, weighted Quaternius
# Hair_Beard and Hair_Long meshes; preserve their donor strand/normal images.
for obj_name in ("Fisherman_Quaternius_Hair_Beard", "Fisherman_Quaternius_Hair_Long"):
    obj = bpy.data.objects[obj_name]
    for material in obj.data.materials:
        tint = next(node for node in material.node_tree.nodes if node.type == "MIX_RGB")
        tint.inputs[2].default_value = (0.09, 0.048, 0.025, 1)
        material.name = material.name.replace("Chestnut", "Dark_Brown")

# Warm both the source face and exposed hands/forearms. The original face and
# skin textures remain; only this fisherman scene's material bindings change.
face = bpy.data.materials["Fisherman_Quaternius_Sun_Tan_Head_And_Hair"]
face_tint = next(node for node in face.node_tree.nodes if node.type == "MIX_RGB")
face_tint.inputs[2].default_value = (0.82, 0.64, 0.48, 1)
face.name = "Fisherman_Warm_Tan_Face"
arms = bpy.data.objects["Male_Peasant_Arms"]
skin = bpy.data.materials["MI_Regular_Male"].copy()
skin.name = "Fisherman_Warm_Tan_Hands_And_Forearms"
color_multiply(skin, (0.72, 0.56, 0.42), "warm tanned skin")
for index, material in enumerate(arms.data.materials):
    if material and material.name == "MI_Regular_Male":
        arms.data.materials[index] = skin

# The Quaternius Peasant already has broad short outer sleeves over gathered
# dark inner sleeves. Recolour the outer tunic as a weathered brown smock,
# retaining its original folds, seams, texture and rigged construction.
tunic = bpy.data.materials["Fisherman_Unbleached_Linen_Tunic_Draft"]
tunic.name = "Fisherman_Weathered_Brown_Wool_Smock"
color_multiply(tunic, (0.34, 0.29, 0.25), "brown weathered smock")
shader = next(node for node in tunic.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
shader.inputs["Roughness"].default_value = 0.96

# Darken the intact Quaternius boot geometry. The pants retain their source
# material and the boots' leather stitch/cuff details remain readable.
feet = bpy.data.objects["Male_Peasant_Feet"]
boot = bpy.data.materials["MI_Peasant"].copy()
boot.name = "Fisherman_Dark_Worn_Leather_Boots"
color_multiply(boot, (0.32, 0.25, 0.20), "dark working boots")
feet.data.materials[0] = boot

# Fuller thighs/knees, tapered back to the original waist and boot junction.
# Alter the weighted Quaternius pants mesh only; leg bones and animation keys
# are unchanged. A smooth bulge avoids a uniform inflated-cylinder outline.
pants = bpy.data.objects["Male_Peasant_Legs"]
changed = 0
greatest_shift = 0.0
for vertex in pants.data.vertices:
    z = vertex.co.z
    if 0.40 < z < 1.00:
        t = (z - 0.40) / 0.60
        expansion = 1.0 + 0.30 * math.sin(math.pi * t) ** 1.25
        pivot_x = 0.15 if vertex.co.x >= 0 else -0.15
        before = vertex.co.copy()
        vertex.co.x = pivot_x + (vertex.co.x - pivot_x) * expansion
        vertex.co.y *= expansion
        shift = (vertex.co - before).length
        if shift > 1e-6:
            changed += 1
            greatest_shift = max(greatest_shift, shift)
pants.data.update()
print("FISHERMAN_FULLER_PANTS", changed, round(greatest_shift, 5))


def hood_material():
    material = bpy.data.materials.new("Fisherman_Charcoal_Woven_Wool_Hood")
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shader = nodes.get("Principled BSDF")
    shader.inputs["Roughness"].default_value = 0.96
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 115
    noise.inputs["Detail"].default_value = 2.5
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.24
    ramp.color_ramp.elements[0].color = (0.006, 0.008, 0.013, 1)
    ramp.color_ramp.elements[1].position = 0.76
    ramp.color_ramp.elements[1].color = (0.045, 0.052, 0.067, 1)
    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.17
    bump.inputs["Distance"].default_value = 0.003
    links.new(noise.outputs["Fac"], ramp.inputs[0])
    links.new(noise.outputs["Fac"], bump.inputs["Height"])
    links.new(ramp.outputs["Color"], shader.inputs["Base Color"])
    links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    return material


for name in ("Fisherman_Woven_Sun_Hat", "Fisherman_Hat_Band"):
    bpy.data.objects.remove(bpy.data.objects[name], do_unlink=True)

# Soft cap/hood silhouette based on the supplied fisherman's photograph: no
# brim, rounded/slouched crown, cloth flaps beside the ears. The coordinates
# are in the accepted review pose; Head-bone parenting makes them follow it.
count = 40
rings = [
    (1.696, 0.133, 0.145, -0.049),
    (1.744, 0.125, 0.142, -0.043),
    (1.790, 0.107, 0.124, -0.031),
    (1.827, 0.072, 0.087, -0.003),
    (1.844, 0.026, 0.034, 0.024),
]
vertices = []
for z, rx, ry, cy in rings:
    for i in range(count):
        theta = i * 2 * math.pi / count
        x = -0.010 + rx * math.cos(theta) + 0.004 * math.sin(3 * theta + 0.7)
        y = cy + ry * math.sin(theta)
        # The lower opening itself drops over ears/nape, so the hood remains
        # one continuous piece of cloth rather than separate square flaps.
        side_drop = 0.082 * abs(math.cos(theta))
        back_drop = 0.054 * max(0.0, math.sin(theta))
        front_lift = 0.024 * max(0.0, -math.sin(theta))
        base_adjust = -side_drop - back_drop + front_lift if z == rings[0][0] else 0
        vertices.append((x, y, z + base_adjust))
faces = []
for row in range(len(rings) - 1):
    for i in range(count):
        nxt = (i + 1) % count
        faces.append((row * count + i, row * count + nxt,
                      (row + 1) * count + nxt, (row + 1) * count + i))
faces.append(tuple((len(rings) - 1) * count + i for i in range(count)))
mesh = bpy.data.meshes.new("Fisherman_Cloth_Hood_Mesh")
mesh.from_pydata(vertices, [], faces)
mesh.update()
hood = bpy.data.objects.new("Fisherman_Cloth_Fishing_Hood", mesh)
bpy.context.collection.objects.link(hood)
mesh.materials.append(hood_material())
for polygon in mesh.polygons:
    polygon.use_smooth = True
thickness = hood.modifiers.new("Cloth Hood Thickness", "SOLIDIFY")
thickness.thickness = 0.006
world_matrix = hood.matrix_world.copy()
hood.parent = RIG
hood.parent_type = "BONE"
hood.parent_bone = "Head"
hood.matrix_world = world_matrix


def stitched_curve(name, points, radius, material):
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = radius
    curve.resolution_u = 20
    curve.bevel_resolution = 2
    spline = curve.splines.new("POLY")
    spline.points.add(len(points) - 1)
    for point, location in zip(spline.points, points):
        point.co = (*location, 1)
    obj = bpy.data.objects.new(name, curve)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(material)
    matrix = obj.matrix_world.copy()
    obj.parent = RIG
    obj.parent_type = "BONE"
    obj.parent_bone = "Head"
    obj.matrix_world = matrix


seam_material = bpy.data.materials.new("Fisherman_Hood_Subtle_Cloth_Seam")
seam_material.diffuse_color = (0.025, 0.029, 0.037, 1)
seam_material.use_nodes = True
seam_shader = seam_material.node_tree.nodes.get("Principled BSDF")
seam_shader.inputs["Base Color"].default_value = seam_material.diffuse_color
seam_shader.inputs["Roughness"].default_value = 1.0

# The narrow sewn hem follows the actual uneven opening. Two crown-to-brow
# seams make the cap read as stitched, soft cloth rather than a smooth helmet.
stitched_curve("Fisherman_Hood_Stitched_Hem", vertices[:count] + [vertices[0]], 0.0017, seam_material)
for offset in (-0.54, 0.54):
    theta = -math.pi / 2 + offset
    seam_points = []
    for row, (z, rx, ry, cy) in enumerate(rings):
        x = -0.010 + rx * math.cos(theta) + 0.004 * math.sin(3 * theta + 0.7)
        y = cy + ry * math.sin(theta)
        drop = (-0.082 * abs(math.cos(theta))
                -0.054 * max(0.0, math.sin(theta))
                +0.024 * max(0.0, -math.sin(theta))) if row == 0 else 0.0
        seam_points.append((x * 1.012, y * 1.014, z + drop + 0.002))
    stitched_curve(f"Fisherman_Hood_Front_Panel_Seam_{offset:+.2f}", seam_points, 0.0012, seam_material)

scene = bpy.context.scene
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
    scene.render.filepath = str(REVIEW / f"fisherman_land_v3_{label}.png")
    bpy.ops.render.render(write_still=True)

for image in bpy.data.images:
    if image.source == "FILE" and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / "fisherman_land_v3.blend"))
