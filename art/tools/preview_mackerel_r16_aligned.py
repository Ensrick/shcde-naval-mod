"""R16 review: straight vertical 26-fish trays, without stair offsets.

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

output = REVIEW / "round16"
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
adjust.name = "R16_fish_midcontrast"
adjust.inputs["Bright"].default_value = -.02
adjust.inputs["Contrast"].default_value = .25
links.new(color.outputs["Color"], adjust.inputs["Color"])
links.new(adjust.outputs["Color"], nodes["Principled BSDF"].inputs["Base Color"])

# Every tray corner has the same X/Y coordinate. Only height changes, so the
# stack is vertical instead of the stair-step arrangement rejected in R15.
rise = .36
positions = tuple(Vector((0, 0, rise * level))
                  for level in range(4))
assert all(position.x == positions[0].x and position.y == positions[0].y
           for position in positions)
copies = []
for index, offset in enumerate(positions[1:], 2):
    tray = []
    for source in originals:
        duplicate = source.copy()
        duplicate.data = source.data
        duplicate.name = f"R16_tray{index}_{source.name}"
        scene.collection.objects.link(duplicate)
        duplicate.location += offset
        duplicate.hide_render = True
        tray.append(duplicate)
    assert sum(o.name.startswith(f"R16_tray{index}_Granary_European_Mackerel_")
               for o in tray) == 26
    for x in (-.40, .40):
        for y in (-.29, .29):
            post_center = (positions[index - 1] + positions[index - 2]) * .5
            bpy.ops.mesh.primitive_cube_add(
                size=1, location=post_center + Vector((x, y, 0)))
            post = bpy.context.object
            post.name = f"R16_tray{index}_support_{x}_{y}"
            post.dimensions = (.035, .035, .33)
            post.data.materials.append(bpy.data.materials["Pallet shadowed sides"])
            post.hide_render = True
            tray.append(post)
    copies.append(tray)

for units in range(1, 5):
    for index, tray in enumerate(copies, 2):
        for part in tray:
            part.hide_render = index > units
    page = (128, 104 + 12 * (units - 1) + (8 if units == 4 else 0))
    camera.data.ortho_scale = original_scale * max(1, page[1] / page[0])
    elevation = rise * (units - 1) / 2
    center = Vector((0, 0, 0))
    camera.location = original_camera + center + Vector((0, 0, elevation))
    target = center + Vector((0, 0, .12 + elevation))
    camera.rotation_euler = (target - camera.location).to_track_quat("-Z", "Y").to_euler()
    name = f"fish_{units}_unit{'s' if units > 1 else ''}_{page[0]}x{page[1]}.png"
    render(scene, output / name, page, 192)
    print("FISH_R16", units, "units", units * 26, "fish", name, flush=True)

for tray in copies:
    for part in tray:
        part.hide_render = True
camera.location = original_camera
camera.rotation_euler = original_rotation
camera.data.ortho_scale = original_scale
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(output / "mackerel_r16_aligned.blend"), compress=True)
