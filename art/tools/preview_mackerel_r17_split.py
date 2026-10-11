"""Build two compact 13-fish racks per Fish good from the packed R10 scene.

The source fish meshes and scales are retained. Racks are new geometry and the
new placements are repeatable. This creates review art only; it does not install
anything into SHCDE.
"""

from pathlib import Path
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from preview_mackerel_r8 import render, REVIEW


scene = bpy.context.scene
assert scene.name == "MackerelGranaryStack"
camera = scene.camera
assert camera and camera.data.type == "ORTHO"
old_camera_location = camera.location.copy()
old_camera_rotation = camera.rotation_euler.copy()
old_camera_scale = camera.data.ortho_scale

fish = sorted((o for o in scene.objects if o.name.startswith("Granary_European_Mackerel_")),
              key=lambda o: o.name)
assert len(fish) == 26
original_scales = {o.name: tuple(o.scale) for o in fish}
halves = {
    "left": [o for o in fish if o.location.x < 0],
    "right": [o for o in fish if o.location.x > 0],
}
assert {side: len(items) for side, items in halves.items()} == {"left": 13, "right": 13}

# Keep the material/color/sharpening treatment from the approved R16 preview.
scene.view_settings.view_transform = "AgX"
scene.view_settings.look = "AgX - Medium High Contrast"
scene.cycles.use_denoising = False
scene.cycles.use_animated_seed = False
scene.cycles.seed = 17
for layer in scene.view_layers:
    layer.cycles.use_denoising = False
scene.cycles.filter_width = .20
scene.render.image_settings.color_mode = "RGBA"
material = bpy.data.materials["Material.001"]
nodes, links = material.node_tree.nodes, material.node_tree.links
color = nodes["Mackerel_sprite_color_depth"]
color.inputs["Saturation"].default_value = 1.25
color.inputs["Value"].default_value = .70
adjust = nodes.new("ShaderNodeBrightContrast")
adjust.name = "R17_fish_midcontrast"
adjust.inputs["Bright"].default_value = -.02
adjust.inputs["Contrast"].default_value = .25
links.new(color.outputs["Color"], adjust.inputs["Color"])
links.new(adjust.outputs["Color"], nodes["Principled BSDF"].inputs["Base Color"])

# Remove only the source tray from this in-memory copy. The R10 .blend is never
# overwritten. Mesh dimensions below are much smaller, while the fish are not.
for part in tuple(scene.objects):
    if part.type == "MESH" and part not in fish:
        bpy.data.objects.remove(part, do_unlink=True)

wood = bpy.data.materials["Fish crate old oak"]
slats = bpy.data.materials["Pallet warm weathered wood"]
shadowed = bpy.data.materials["Pallet shadowed sides"]
salt = bpy.data.materials["Brine and coarse-salt packing"]


def block(name: str, location: tuple[float, float, float],
          size: tuple[float, float, float], mat: bpy.types.Material) -> bpy.types.Object:
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = size
    obj.data.materials.append(mat)
    bevel = obj.modifiers.new("Worn edge", "BEVEL")
    bevel.width = .005
    bevel.segments = 1
    obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
    return obj


unit_parts = []
centers = {"left": -.145, "right": .145}
for side, cx in centers.items():
    unit_parts.extend((
        block(f"Fish {side} rack foot A", (cx, -.225, .027), (.245, .050, .054), shadowed),
        block(f"Fish {side} rack foot B", (cx, .225, .027), (.245, .050, .054), shadowed),
        block(f"Fish {side} rack floor", (cx, 0, .094), (.245, .555, .038), wood),
        block(f"Fish {side} rack salt", (cx, 0, .118), (.196, .505, .012), salt),
        block(f"Fish {side} rail outer", (cx + (-.120 if side == 'left' else .120), 0, .146),
              (.026, .570, .062), wood),
        block(f"Fish {side} rail inner", (cx + (.120 if side == 'left' else -.120), 0, .146),
              (.026, .570, .062), wood),
        block(f"Fish {side} rail front", (cx, -.275, .146), (.240, .025, .062), wood),
        block(f"Fish {side} rail back", (cx, .275, .146), (.240, .025, .062), wood),
    ))
    for y in (-.18, 0, .18):
        unit_parts.append(block(f"Fish {side} slat {y}", (cx, y, .073),
                                (.218, .038, .020), slats))

# Two separated piles. Each uses four layers of 4+4+3+2 fish; their meshes and
# physical sizes remain untouched. The denser stack shortens the rack footprint.
placements = (
    ((-.048, -.070), (.048, -.070), (-.048, .070), (.048, .070)),
    ((-.048, -.070), (.048, -.070), (-.048, .070), (.048, .070)),
    ((-.052, -.055), (.052, -.055), (0, .065)),
    ((-.047, .005), (.047, .005)),
)
heights = (.181, .220, .259, .298)
for side, items in halves.items():
    cx = centers[side]
    idx = 0
    for layer, positions in enumerate(placements):
        for x, y in positions:
            item = items[idx]
            item.location = (cx + x, y, heights[layer])
            # The R10 pile ran each fish lengthwise across the broad pallet.
            # Turn it lengthwise along each narrow rack without resizing it.
            item.rotation_euler.z += 1.5707963267948966
            item["fish_rack_side"] = side
            item["fish_rack_layer"] = layer
            item["fish_good_unit"] = 1
            idx += 1
    assert idx == 13

assert all(tuple(o.scale) == original_scales[o.name] for o in fish)
unit_parts.extend(fish)
bpy.context.view_layer.update()

# Audit world-space bounds: fish remain over their own rack, not between or
# outside the frame. The tails can touch the rail but should not cross it.
for side, items in halves.items():
    cx = centers[side]
    for item in items:
        corners = [item.matrix_world @ Vector(corner) for corner in item.bound_box]
        assert max(abs(v.x - cx) for v in corners) < .129, (item.name, tuple(item.location), max(abs(v.x - cx) for v in corners))
        assert max(abs(v.y) for v in corners) < .292, (item.name, tuple(item.location), max(abs(v.y) for v in corners))

output = REVIEW / "round17"
output.mkdir(parents=True, exist_ok=True)
rise = .405
copies = []
for unit in range(2, 5):
    group = []
    for source in unit_parts:
        duplicate = source.copy()
        duplicate.data = source.data
        duplicate.name = f"R17_unit{unit}_{source.name}"
        scene.collection.objects.link(duplicate)
        duplicate.location.z += rise * (unit - 1)
        duplicate["fish_good_unit"] = unit
        duplicate.hide_render = True
        group.append(duplicate)
    for side, cx in centers.items():
        for x in (cx - .107, cx + .107):
            for y in (-.240, .240):
                post = block(f"R17_unit{unit}_{side}_support_{x}_{y}",
                             (x, y, rise * (unit - 1) - .045),
                             (.024, .024, .30), shadowed)
                post.hide_render = True
                group.append(post)
    copies.append(group)
    assert sum(o.name.startswith(f"R17_unit{unit}_Granary_European_Mackerel_")
               for o in group) == 26

for units in range(1, 5):
    for unit, group in enumerate(copies, 2):
        for part in group:
            part.hide_render = unit > units
    page = (128, 104 + 15 * (units - 1) + (8 if units == 4 else 0))
    camera.data.ortho_scale = old_camera_scale * max(1, page[1] / page[0])
    elevation = rise * (units - 1) / 2
    camera.location = old_camera_location + Vector((0, 0, elevation))
    target = Vector((0, 0, .16 + elevation))
    camera.rotation_euler = (target - camera.location).to_track_quat("-Z", "Y").to_euler()
    name = f"fish_{units}_unit{'s' if units > 1 else ''}_{page[0]}x{page[1]}.png"
    render(scene, output / name, page, 192)
    print("FISH_R17", units, "units", units * 26, "fish; 13 left + 13 right", name, flush=True)

for group in copies:
    for part in group:
        part.hide_render = True
camera.location = old_camera_location
camera.rotation_euler = old_camera_rotation
camera.data.ortho_scale = old_camera_scale
render(scene, output / "fish_split_preview_512x416.png", (512, 416), 96)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(output / "mackerel_r17_split.blend"), compress=True)
