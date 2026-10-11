"""R14 review: one complete 26-fish tray per Fish good, in short stacks.

Run headless against the packed R10 scene. The first tray and every copy retain
all 26 fish; stages 1–4 reveal whole trays rather than changing fish counts.
The output is proposed art, not a runtime Granary stock mapping.
"""

from pathlib import Path
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from preview_mackerel_r8 import render, REVIEW


scene = bpy.context.scene
assert scene.name == "MackerelGranaryStack"
originals = tuple(o for o in scene.objects if o.type == "MESH")
source_fish = tuple(o for o in originals if o.name.startswith("Granary_European_Mackerel_"))
assert len(source_fish) == 26 and all(not o.hide_render for o in source_fish)
camera = scene.camera
assert camera.data.type == "ORTHO"
original_camera = camera.location.copy()
original_rotation = camera.rotation_euler.copy()
original_scale = camera.data.ortho_scale

output = REVIEW / "round14"
output.mkdir(parents=True, exist_ok=True)
scene.view_settings.view_transform = "AgX"
scene.view_settings.look = "AgX - Medium High Contrast"
scene.cycles.use_denoising = False
for layer in scene.view_layers:
    layer.cycles.use_denoising = False
scene.cycles.filter_width = .20
scene.render.image_settings.color_mode = "RGBA"

# Source fish retain their licensed packed texture. Adjust the material in the
# 3D scene before rasterization; no enlarged or painted PNG is substituted.
material = bpy.data.materials["Material.001"]
nodes, links = material.node_tree.nodes, material.node_tree.links
color = nodes["Mackerel_sprite_color_depth"]
color.inputs["Saturation"].default_value = 1.25
color.inputs["Value"].default_value = .70
adjust = nodes.new("ShaderNodeBrightContrast")
adjust.name = "R14_fish_midcontrast"
adjust.inputs["Bright"].default_value = -.02
adjust.inputs["Contrast"].default_value = .25
links.new(color.outputs["Color"], adjust.inputs["Color"])
links.new(adjust.outputs["Color"], nodes["Principled BSDF"].inputs["Base Color"])

# The upper tray is shifted slightly back and to the right so the lower fish
# remain readable. A second short stack grows alongside, never a third level.
screen_right = Vector((.83205, .55470, 0))
second_stack = screen_right * 1.12
positions = (
    Vector((0, 0, 0)),
    Vector((.08, .02, .38)),
    second_stack,
    second_stack + Vector((.08, .02, .38)),
)
copies = []
for index, offset in enumerate(positions[1:], 2):
    tray = []
    for source in originals:
        duplicate = source.copy()
        duplicate.data = source.data
        duplicate.name = f"R14_tray{index}_{source.name}"
        scene.collection.objects.link(duplicate)
        duplicate.location += offset
        duplicate.hide_render = True
        tray.append(duplicate)
    assert sum(o.name.startswith(f"R14_tray{index}_Granary_European_Mackerel_")
               for o in tray) == 26
    if index in (2, 4):
        for x in (-.40, .40):
            for y in (-.29, .29):
                post_center = (positions[index - 1] + positions[index - 2]) * .5
                bpy.ops.mesh.primitive_cube_add(
                    size=1, location=post_center + Vector((x, y, 0)))
                post = bpy.context.object
                post.name = f"R14_tray{index}_support_{x}_{y}"
                post.dimensions = (.035, .035, .35)
                post.data.materials.append(bpy.data.materials["Pallet shadowed sides"])
                post.hide_render = True
                tray.append(post)
    copies.append(tray)

for units in range(1, 5):
    for index, tray in enumerate(copies, 2):
        for part in tray:
            part.hide_render = index > units
    two_stacks = units > 2
    page = (256, 104) if two_stacks else (128, 104)
    camera.data.ortho_scale = original_scale * (2 if two_stacks else 1)
    center = second_stack * .5 if two_stacks else Vector((0, 0, 0))
    elevation = .18 if units >= 2 else 0
    camera.location = original_camera + center + Vector((0, 0, elevation))
    target = center + Vector((0, 0, .12 + elevation))
    camera.rotation_euler = (target - camera.location).to_track_quat("-Z", "Y").to_euler()
    name = f"fish_{units}_unit{'s' if units > 1 else ''}_{page[0]}x{page[1]}.png"
    render(scene, output / name, page, 192)
    print("FISH_R14", units, "units", units * 26, "fish", name, flush=True)

for tray in copies:
    for part in tray:
        part.hide_render = True
camera.location = original_camera
camera.rotation_euler = original_rotation
camera.data.ortho_scale = original_scale
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(output / "mackerel_r14_units.blend"), compress=True)
