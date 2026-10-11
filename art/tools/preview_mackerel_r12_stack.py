"""R12: sharper, larger native-scale Fish tray and a visible three-tray stack.

Run on the packed R10 Granary .blend. The original 26-fish tray stays intact.
All candidate renders stay in the ignored review directory until inspected.
"""

from pathlib import Path
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from preview_mackerel_r8 import render, REVIEW


scene = bpy.context.scene
assert scene.name == "MackerelGranaryStack"
originals = [o for o in scene.objects if o.type == "MESH"]
fish = [o for o in originals if o.name.startswith("Granary_European_Mackerel_")]
assert len(fish) == 26 and all(not o.hide_render for o in fish)
assert scene.camera.data.type == "ORTHO"
root = REVIEW / "round12"
root.mkdir(parents=True, exist_ok=True)


def set_camera(height: float, page_width: int, page_height: int) -> None:
    camera = scene.camera
    camera.location = Vector((3.2, -4.8, 3.1 + height))
    camera.rotation_euler = (
        Vector((0, 0, .12 + height)) - camera.location
    ).to_track_quat("-Z", "Y").to_euler()
    # Landscape output uses ortho_scale as world width; portrait output uses
    # it as world height. Keep the same 1.72 m horizontal span on every page.
    camera.data.ortho_scale = 1.72 * max(1, page_height / page_width)


def render_level(name: str, count: int, *, filter_width: float) -> None:
    scene.cycles.filter_width = filter_width
    scene.render.image_settings.color_mode = "RGBA"
    # Identical pixel density for all levels; a taller page leaves headroom.
    page_height = 64 + 36 * (count - 1)
    set_camera(.225 * (count - 1), 96, page_height)
    render(scene, root / name, (96, page_height), 48)
    print("FISH_R12_RENDER", name, "trays", count, "filter", scene.cycles.filter_width)


render_level("single_soft_96x64.png", 1, filter_width=1.5)
render_level("single_sharp_96x64.png", 1, filter_width=.45)

# A stocked tray remains one original 26-fish assembly. Put a second and
# third complete assembly above it with four slim corner posts per storey.
# This is a visual stock-pile proposal, not a claim about Granary capacity.
clones = []
for level in (1, 2):
    rise = .45 * level
    for source in originals:
        duplicate = source.copy()
        duplicate.data = source.data
        duplicate.name = f"R12_L{level}_{source.name}"
        scene.collection.objects.link(duplicate)
        duplicate.location.z += rise
        duplicate.hide_render = True
        clones.append((level, duplicate))
    # Supports keep the loaded racks separated so the lower fish remain
    # visible and the trays don't appear to crush one another.
    for x in (-.40, .40):
        for y in (-.29, .29):
            bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, rise - .225))
            post = bpy.context.object
            post.name = f"R12_post_{level}_{x}_{y}"
            post.dimensions = (.045, .045, .39)
            post.data.materials.append(bpy.data.materials["Pallet shadowed sides"])
            post.hide_render = True
            clones.append((level, post))

assert all(sum(o.name.startswith(f"R12_L{level}_Granary_European_Mackerel_")
               for _, o in clones) == 26 for level in (1, 2))
assert all(sum(o.name.startswith(f"R12_post_{level}_")
               for _, o in clones) == 4 for level in (1, 2))

for count, name in ((2, "double_sharp_96x100.png"), (3, "triple_sharp_96x136.png")):
    for level, duplicate in clones:
        duplicate.hide_render = level >= count
    render_level(name, count, filter_width=.45)

# Whole-stack close preview at the same light and angle, with more pixels for
# inspecting actual fish texture rather than enlarging the low-resolution tile.
scene.cycles.filter_width = .45
set_camera(.45, 192, 272)
render(scene, root / "triple_close_192x272.png", (192, 272), 24)

for level, duplicate in clones:
    duplicate.hide_render = level > 0
set_camera(0, 96, 64)
scene.cycles.filter_width = .45
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(root / "mackerel_r12_stack.blend"), compress=True)
print("FISH_R12", len(fish), "fish per tray; 1/2/3 stocked tray candidates")
