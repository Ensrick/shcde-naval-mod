"""Make a separate, forearm-cradled fish-tub candidate from rejected R3.

Run with fisherman_carry_r3_tub.blend open in headless Blender. This changes
only the prop; the Quaternius carry action, rig, outfit and fish are preserved.
"""
from pathlib import Path
import os
import bpy
from mathutils import Vector

review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
scene = bpy.context.scene
root = bpy.data.objects['Fisherman_Carry_Tub_Root']
old_center = -.12
center = float(os.environ.get('FISH_TUB_R4_CENTER', '.045'))
depth = float(os.environ.get('FISH_TUB_R4_DEPTH', '.68'))
drop = float(os.environ.get('FISH_TUB_R4_DROP', '.045'))
assert -.02 <= center <= .12 and .5 <= depth <= .9
assert 0 <= drop <= .08

# The R3 side poles forced the catch out onto the fingers. Remove only these
# accessories; the vessel remains a wide (46 cm), shallow wooden fish tub.
for name in ('Fish_Tub_Carry_Handle_L', 'Fish_Tub_Carry_Handle_R',
             'Fish_Tub_Handle_Iron_Bracket_L',
             'Fish_Tub_Handle_Iron_Bracket_R'):
    bpy.data.objects.remove(bpy.data.objects[name], do_unlink=True)

for obj in list(root.children):
    if obj.type == 'CURVE':
        for spline in obj.data.splines:
            for point in spline.points:
                point.co.y = center + (point.co.y - old_center) * depth
                point.co.z -= drop
        obj.data.bevel_depth *= .92
    elif obj.name == 'Fish_Tub_Open_Wooden_Shell':
        for vertex in obj.data.vertices:
            vertex.co.y = center + (vertex.co.y - old_center) * depth
            vertex.co.z -= drop
    elif obj.name.startswith('Fish_Tub_Catch_'):
        # Keep the complete catch within the narrower front-to-back tub,
        # including each tail, fin and eye; do not let fish cut the staves.
        obj.location.x *= .75
        obj.location.y = center + (obj.location.y - old_center) * .65
        obj.location.z -= drop - .008
        obj.scale *= .8

# The unchanged palm-following root still absorbs the small hand-width
# variation, but the tub's mass now lies over the wrists and forearms.
root['carry_design'] = 'forearm cradle; no side poles'
root['vessel_center_y_local'] = center
root['vessel_depth_scale'] = depth
root['vessel_drop_m'] = drop

camera = scene.camera
scene.cycles.samples = 10
scene.render.resolution_percentage = int(os.environ.get('FISH_TUB_R4_RES', '65'))
camera.data.ortho_scale = 2.5
quick = os.environ.get('FISH_TUB_R4_QUICK') == '1'
if not quick:
    camera.location = (3.1, -4.1, 2.0)
    camera.rotation_euler = (Vector((0,0,1.05))-camera.location).to_track_quat('-Z','Y').to_euler()
    for frame in range(0, 60, 4):
        scene.frame_set(frame)
        scene.render.filepath = str(review / f'carry_r4_cradle_{frame:02d}.png')
        bpy.ops.render.render(write_still=True)
for name, location in (
    ('front', (0, -4, 1.9)),
    ('side', (4, -.6, 1.9)),
    ('rear', (0, 4, 1.9)),
):
    scene.frame_set(30)
    camera.location = location
    camera.rotation_euler = (Vector((0,-.1,1.05))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath = str(review / f'carry_r4_cradle_{name}_30.png')
    bpy.ops.render.render(write_still=True)

for image in bpy.data.images:
    if image.source == 'FILE' and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(review / 'fisherman_carry_r4_cradle.blend'), compress=True)
print('R4_CRADLE', center, depth, drop)
