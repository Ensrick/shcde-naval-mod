"""Apply visible broad AI wear to all R11 fisherman clothing, headlessly.

This is a material-only candidate. Body/face geometry, rig, blonde rope,
fish tub and animation stay as in the preserved R11 source scene.
"""

from pathlib import Path
import os

import bpy
from mathutils import Vector


fishing = Path(__file__).resolve().parents[1] / "fishing"
review = fishing / "review"
materials = fishing / "materials"
targets = (
    ("tunic", "Male_Peasant_Body", "Fisherman_R11_Worn_Linen_Torso", 0.88, 0.10, 0.0007),
    ("tunic", "Male_Peasant_Arms", "Fisherman_R11_Worn_Linen_Sleeves", 0.88, 0.10, 0.0007),
    ("trousers", "Male_Peasant_Legs", "MI_Peasant", 0.90, 0.10, 0.0007),
    ("hood", "Fisherman_Cloth_Fishing_Hood", "Fisherman_Charcoal_Woven_Wool_Hood", 0.88, 0.09, 0.0006),
    ("boots", "Male_Peasant_Feet", "Fisherman_Dark_Worn_Leather_Boots", 0.84, 0.10, 0.0007),
)

images = {}
for name in {item[0] for item in targets}:
    diffuse = bpy.data.images.load(str(materials / f"fisherman_r12_{name}_albedo.png"), check_existing=True)
    height = bpy.data.images.load(str(materials / f"fisherman_r12_{name}_height.png"), check_existing=True)
    diffuse.colorspace_settings.name = "sRGB"
    height.colorspace_settings.name = "Non-Color"
    assert tuple(diffuse.size) == tuple(height.size) == (1024, 1024)
    images[name] = diffuse, height

for name, object_name, expected_material, color_strength, bump_strength, bump_distance in targets:
    obj = bpy.data.objects[object_name]
    assert obj.type == "MESH" and obj.data.materials[0].name == expected_material
    assert obj.data.vertices and obj.find_armature() is not None or object_name == "Fisherman_Cloth_Fishing_Hood"
    original = obj.data.materials[0]
    material = original.copy()
    material.name = f"Fisherman_R12_Heavy_Wear_{name}_{object_name}"
    obj.data.materials[0] = material
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shader = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
    old_color = shader.inputs["Base Color"].links[0].from_socket
    old_normal = shader.inputs["Normal"].links[0].from_socket

    coordinates = nodes.new("ShaderNodeTexCoord")
    coordinates.name = "Object-wide broad wear placement"
    diffuse_node = nodes.new("ShaderNodeTexImage")
    diffuse_node.name = f"AI {name} broad rubbed and stained areas"
    diffuse_node.image = images[name][0]
    diffuse_node.extension = "REPEAT"
    diffuse_node.projection = "BOX"
    diffuse_node.projection_blend = 0.22
    links.new(coordinates.outputs["Generated"], diffuse_node.inputs["Vector"])

    color_mix = nodes.new("ShaderNodeMixRGB")
    color_mix.name = f"Broad {name} wear visible at sprite scale"
    color_mix.blend_type = "MIX"
    color_mix.inputs[0].default_value = color_strength
    links.new(old_color, color_mix.inputs[1])
    links.new(diffuse_node.outputs["Color"], color_mix.inputs[2])
    links.new(color_mix.outputs["Color"], shader.inputs["Base Color"])

    height_node = nodes.new("ShaderNodeTexImage")
    height_node.name = f"AI {name} registered raised fibre height"
    height_node.image = images[name][1]
    height_node.extension = "REPEAT"
    height_node.projection = "BOX"
    height_node.projection_blend = 0.22
    links.new(coordinates.outputs["Generated"], height_node.inputs["Vector"])
    bump = nodes.new("ShaderNodeBump")
    bump.name = f"{name} scratched yarn and wear relief"
    bump.inputs["Strength"].default_value = bump_strength
    bump.inputs["Distance"].default_value = bump_distance
    links.new(height_node.outputs["Color"], bump.inputs["Height"])
    links.new(old_normal, bump.inputs["Normal"])
    links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    print("R12_OUTFIT", object_name, material.name, "color_strength", color_strength)

assert len(bpy.data.objects["Male_Peasant_Body"].data.vertices) == 1191
assert len(bpy.data.objects["Male_Peasant_Legs"].data.vertices) == 656
assert len(bpy.data.objects["Male_Peasant_Feet"].data.vertices) == 1878
assert len(bpy.data.objects["Male_Peasant_Arms"].data.vertices) == 3201

scene = bpy.context.scene
camera = scene.camera
scene.render.engine = "CYCLES"
scene.cycles.samples = 28
scene.render.resolution_x = scene.render.resolution_y = 560
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
catch_root = bpy.data.objects.get("Fisherman_Carry_Tub_Root")
suffix = "carry" if catch_root else "standing"


def render(name, frame, position, target=(0, 0, 1.05), scale=2.5):
    selected = os.environ.get("FISHERMAN_R12_VIEWS")
    if selected and name not in selected.split(","):
        return
    scene.frame_set(frame)
    camera.location = position
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.ortho_scale = scale
    scene.render.filepath = str(review / f"fisherman_heavy_wear_r12_{suffix}_{name}.png")
    bpy.ops.render.render(write_still=True)


if os.environ.get("FISHERMAN_R12_RENDER", "1") != "0":
    if catch_root:
        render("carry_10", 10, (3.1, -4.1, 2))
        render("carry_30", 30, (3.1, -4.1, 2))
        render("carry_50", 50, (3.1, -4.1, 2))
    else:
        render("front", 15, (0, -4.2, 1.75))
        render("threequarter", 15, (3.1, -4.1, 2))
        render("side", 15, (4.1, 0, 1.75))
        render("back", 15, (0, 4.2, 1.75))
        render("torso_close", 15, (0.8, -1.5, 1.22), target=(0, 0, 1.08), scale=0.95)

scene.frame_set(30 if catch_root else 15)
camera.location = (3.1, -4.1, 2)
camera.rotation_euler = (Vector((0, 0, 1.05)) - camera.location).to_track_quat("-Z", "Y").to_euler()
camera.data.ortho_scale = 2.5
for pair in images.values():
    for image in pair:
        image.pack()
assert all(image.packed_file for pair in images.values() for image in pair)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(review / f"fisherman_heavy_wear_r12_{suffix}.blend"), compress=True)
print("FISHERMAN_R12", suffix, "clothing_materials", len(targets), "maps_packed", 8)
