"""Apply AI-authored worn linen and flax-blond twine to the R10 fisherman.

Run headlessly from either preserved R10 standing or carry scene. The new
albedo and its derived height map are packed in separate R11 review scenes;
the approved geometry, rig, animations and catch are not changed.
"""

from pathlib import Path
import os

import bpy
from mathutils import Vector


fishing = Path(__file__).resolve().parents[1] / "fishing"
review = fishing / "review"
materials = fishing / "materials"
body = bpy.data.objects["Male_Peasant_Body"]
arms = bpy.data.objects["Male_Peasant_Arms"]
assert len(body.data.vertices) == 1191, "R11 expects the preserved R10 tunic"
assert body.data.materials[0].name == "Fisherman_R10_Frayed_Brown_Tunic"
assert arms.data.materials[0].name == "Fisherman_Weathered_Brown_Wool_Smock"
assert {obj.name for obj in bpy.data.objects if obj.name.startswith("Fisherman_Twine_")}

albedo = bpy.data.images.load(str(materials / "fisherman_worn_linen_r11_albedo.png"), check_existing=True)
height = bpy.data.images.load(str(materials / "fisherman_worn_linen_r11_height.png"), check_existing=True)
wear = bpy.data.images.load(str(materials / "fisherman_worn_linen_r11_wear.png"), check_existing=True)
albedo.colorspace_settings.name = "sRGB"
height.colorspace_settings.name = "Non-Color"
wear.colorspace_settings.name = "Non-Color"
assert tuple(albedo.size) == tuple(height.size) == tuple(wear.size) == (1024, 1024)


def linen_material(material, name, color_strength):
    result = material.copy()
    result.name = name
    nodes, links = result.node_tree.nodes, result.node_tree.links
    shader = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
    original_color = shader.inputs["Base Color"].links[0].from_socket
    original_normal = shader.inputs["Normal"].links[0].from_socket

    uv = nodes.new("ShaderNodeUVMap")
    uv.uv_map = "UVMap"
    tile = nodes.new("ShaderNodeVectorMath")
    tile.name = "Fine linen weave scale"
    tile.operation = "MULTIPLY"
    tile.inputs[1].default_value = (4.0, 4.0, 1.0)
    links.new(uv.outputs["UV"], tile.inputs[0])
    color_texture = nodes.new("ShaderNodeTexImage")
    color_texture.name = "AI worn linen albedo"
    color_texture.image = albedo
    color_texture.extension = "REPEAT"
    links.new(tile.outputs["Vector"], color_texture.inputs["Vector"])

    # Preserve the original muted dye and sewn shading. The generated scan
    # contributes registered light/dark yarn variation, not a bright flat
    # replacement of the garment's existing color map.
    yarn_value = nodes.new("ShaderNodeMapRange")
    yarn_value.name = "Worn linen yarn value around original brown"
    yarn_value.inputs["From Min"].default_value = 0.035
    yarn_value.inputs["From Max"].default_value = 0.22
    yarn_value.inputs["To Min"].default_value = 0.75
    yarn_value.inputs["To Max"].default_value = 1.26
    links.new(color_texture.outputs["Color"], yarn_value.inputs["Value"])
    blend = nodes.new("ShaderNodeMixRGB")
    blend.name = "Worn linen over existing garment dye"
    blend.blend_type = "MULTIPLY"
    blend.inputs[0].default_value = color_strength
    links.new(original_color, blend.inputs[1])
    links.new(yarn_value.outputs["Result"], blend.inputs[2])
    wear_texture = nodes.new("ShaderNodeTexImage")
    wear_texture.name = "AI linen broad fading and abrasion"
    wear_texture.image = wear
    wear_texture.extension = "REPEAT"
    links.new(uv.outputs["UV"], wear_texture.inputs["Vector"])
    wear_value = nodes.new("ShaderNodeMapRange")
    wear_value.name = "Muted faded and weathered cloth patches"
    wear_value.inputs["From Min"].default_value = 0.0
    wear_value.inputs["From Max"].default_value = 1.0
    wear_value.inputs["To Min"].default_value = 0.82
    wear_value.inputs["To Max"].default_value = 1.13
    links.new(wear_texture.outputs["Color"], wear_value.inputs["Value"])
    wear_mix = nodes.new("ShaderNodeMixRGB")
    wear_mix.blend_type = "MULTIPLY"
    wear_mix.name = "Worn linen fading over weave"
    wear_mix.inputs[0].default_value = 0.70
    links.new(blend.outputs["Color"], wear_mix.inputs[1])
    links.new(wear_value.outputs["Result"], wear_mix.inputs[2])
    links.new(wear_mix.outputs["Color"], shader.inputs["Base Color"])

    height_texture = nodes.new("ShaderNodeTexImage")
    height_texture.name = "AI linen weave height"
    height_texture.image = height
    height_texture.extension = "REPEAT"
    links.new(tile.outputs["Vector"], height_texture.inputs["Vector"])
    bump = nodes.new("ShaderNodeBump")
    bump.name = "Fine linen yarn relief"
    bump.inputs["Strength"].default_value = 0.065
    bump.inputs["Distance"].default_value = 0.00045
    links.new(height_texture.outputs["Color"], bump.inputs["Height"])
    links.new(original_normal, bump.inputs["Normal"])
    links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    shader.inputs["Roughness"].default_value = 0.94
    return result


body.data.materials[0] = linen_material(
    body.data.materials[0], "Fisherman_R11_Worn_Linen_Torso", 0.76)
arms.data.materials[0] = linen_material(
    arms.data.materials[0], "Fisherman_R11_Worn_Linen_Sleeves", 0.76)

# Blonde means natural light flax fibres rather than saturated gold. Keep the
# three-strand braid and its existing noise/directional shading unchanged.
flax_tones = (
    ((0.205, 0.145, 0.062), (0.59, 0.44, 0.205)),
    ((0.230, 0.170, 0.078), (0.64, 0.49, 0.235)),
    ((0.180, 0.130, 0.060), (0.54, 0.40, 0.195)),
)
for index, (dark, light) in enumerate(flax_tones, start=1):
    material = bpy.data.materials[f"Fisherman_Twine_Fibre_{index}"]
    ramp = next(node for node in material.node_tree.nodes if node.type == "VALTORGB")
    ramp.color_ramp.elements[0].color = (*dark, 1)
    ramp.color_ramp.elements[1].color = (*light, 1)
    material.name = f"Fisherman_R11_Blond_Flax_Strand_{index}"

scene = bpy.context.scene
camera = scene.camera
scene.render.engine = "CYCLES"
scene.cycles.samples = 32
scene.render.resolution_x = scene.render.resolution_y = 560
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
catch_root = bpy.data.objects.get("Fisherman_Carry_Tub_Root")
suffix = "carry" if catch_root else "standing"


def render(name, frame, position, target=(0, 0, 1.05), scale=2.5):
    selected = os.environ.get("FISHERMAN_R11_VIEWS")
    if selected and name not in selected.split(","):
        return
    scene.frame_set(frame)
    camera.location = position
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.ortho_scale = scale
    scene.render.filepath = str(review / f"fisherman_linen_r11_{suffix}_{name}.png")
    bpy.ops.render.render(write_still=True)


if os.environ.get("FISHERMAN_R11_RENDER", "1") != "0":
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
for image in (albedo, height, wear):
    image.pack()
assert all(image.packed_file for image in (albedo, height, wear))
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(review / f"fisherman_linen_r11_{suffix}.blend"), compress=True)
print("FISHERMAN_R11", suffix, "maps_packed", 3, "rope_strands", len(flax_tones))
