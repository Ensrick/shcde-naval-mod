"""Fit a larger handle-free fish tub across both palms and against the chest.

Run with fisherman_carry_r3_tub.blend open in headless Blender. R4 remains a
checkpoint; this new scene changes the prop only, preserving the donor walk.
"""
from pathlib import Path
import os
import bpy
from mathutils import Vector

review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
scene = bpy.context.scene
root = bpy.data.objects['Fisherman_Carry_Tub_Root']
old_center = -.12
center = float(os.environ.get('FISH_TUB_R5_CENTER', '.075'))
depth = float(os.environ.get('FISH_TUB_R5_DEPTH', '.72'))
width = float(os.environ.get('FISH_TUB_R5_WIDTH', '1.22'))
drop = float(os.environ.get('FISH_TUB_R5_DROP', '.05'))
base_extension = float(os.environ.get('FISH_TUB_R5_BASE_EXTENSION', '.012'))
assert -.02 <= center <= .15 and .5 <= depth <= 1.0
assert 1.0 <= width <= 1.4
assert 0 <= drop <= .08
assert 0 <= base_extension <= .025


def fitted_z(z):
    # Deepen only the lower wall. Moving the whole vessel down makes the
    # rear lip pierce the tunic while the open hands still look unsupported.
    lower_fraction = max(0.0, min(1.0, (.20-z)/.12))
    return z - drop - base_extension*lower_fraction

# Remove the rejected R3 side poles. Hands must cup the base of the vessel,
# not grip handles or suspend the load at their fingertips.
for name in ('Fish_Tub_Carry_Handle_L', 'Fish_Tub_Carry_Handle_R',
             'Fish_Tub_Handle_Iron_Bracket_L',
             'Fish_Tub_Handle_Iron_Bracket_R'):
    bpy.data.objects.remove(bpy.data.objects[name], do_unlink=True)

for obj in list(root.children):
    if obj.type == 'CURVE':
        for spline in obj.data.splines:
            for point in spline.points:
                point.co.x *= width
                point.co.y = center + (point.co.y - old_center) * depth
                point.co.z = fitted_z(point.co.z)
    elif obj.name == 'Fish_Tub_Open_Wooden_Shell':
        for vertex in obj.data.vertices:
            vertex.co.x *= width
            vertex.co.y = center + (vertex.co.y - old_center) * depth
            vertex.co.z = fitted_z(vertex.co.z)
    elif obj.name.startswith('Fish_Tub_Catch_'):
        # Preserve the fish as one coherent, slightly gathered group inside
        # the larger tub. Their individual parts share the same transform.
        obj.location.x *= .8
        obj.location.y = center + (obj.location.y - old_center) * .55
        obj.location.z -= drop - .008
        obj.scale *= .8

# The unchanged two-palm root still absorbs the donor's hand-width variation.
root['carry_design'] = 'large tub; cupped palms and forearms; chest contact; no handles'
root['vessel_center_y_local'] = center
root['vessel_depth_scale'] = depth
root['vessel_width_scale'] = width
root['vessel_drop_m'] = drop
root['vessel_base_extension_m'] = base_extension

camera = scene.camera
scene.cycles.samples = 10
scene.render.resolution_percentage = int(os.environ.get('FISH_TUB_R5_RES', '65'))
camera.data.ortho_scale = 2.5
quick = os.environ.get('FISH_TUB_R5_QUICK') == '1'
render = os.environ.get('FISH_TUB_R5_RENDER') != '0'
if render and not quick:
    camera.location = (3.1, -4.1, 2.0)
    camera.rotation_euler = (Vector((0,0,1.05))-camera.location).to_track_quat('-Z','Y').to_euler()
    for frame in range(0, 60, 4):
        scene.frame_set(frame)
        scene.render.filepath = str(review / f'carry_r5_cradle_{frame:02d}.png')
        bpy.ops.render.render(write_still=True)
for name, location in (() if not render else (
    ('front', (0, -4, 1.9)),
    ('side', (4, -.6, 1.9)),
    ('rear', (0, 4, 1.9)),
)):
    scene.frame_set(30)
    camera.location = location
    camera.rotation_euler = (Vector((0,-.1,1.05))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath = str(review / f'carry_r5_cradle_{name}_30.png')
    bpy.ops.render.render(write_still=True)

for image in bpy.data.images:
    if image.source == 'FILE' and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(review / 'fisherman_carry_r5_cradle.blend'), compress=True)
print('R5_CRADLE', center, depth, width, drop, base_extension)
