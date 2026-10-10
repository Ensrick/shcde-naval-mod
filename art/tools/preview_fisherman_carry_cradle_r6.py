"""Fit a capped basin bottom over the actual posed palms.

Run with fisherman_carry_r3_tub.blend open in headless Blender. Rejected R5
remains a checkpoint. The donor body and gait are preserved; the thumb bases
and wrist angles receive small additive carry-pose corrections.
"""
from pathlib import Path
import os
from math import radians
import bpy
import bmesh
from mathutils import Matrix, Vector

review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
scene = bpy.context.scene
root = bpy.data.objects['Fisherman_Carry_Tub_Root']
old_center = -.12
center = float(os.environ.get('FISH_TUB_R6_CENTER', '.035'))
depth = float(os.environ.get('FISH_TUB_R6_DEPTH', '.92'))
rim_width = float(os.environ.get('FISH_TUB_R6_RIM_WIDTH', '1.40'))
base_width = float(os.environ.get('FISH_TUB_R6_BASE_WIDTH', '1.36'))
drop = float(os.environ.get('FISH_TUB_R6_DROP', '.05'))
base_lift = float(os.environ.get('FISH_TUB_R6_BASE_LIFT', '.015'))
hand_pitch_degrees = float(os.environ.get('FISH_TUB_R6_HAND_PITCH', '0'))
loop_hand_pitch_relief_degrees = float(os.environ.get('FISH_TUB_R6_LOOP_HAND_PITCH_RELIEF', '5'))
thumb_open_degrees = float(os.environ.get('FISH_TUB_R6_THUMB_OPEN', '-45'))
thumb_roll_degrees = float(os.environ.get('FISH_TUB_R6_THUMB_ROLL', '45'))
loop_thumb_relief_degrees = float(os.environ.get('FISH_TUB_R6_LOOP_THUMB_RELIEF', '0'))
loop_thumb_roll_relief_degrees = float(os.environ.get('FISH_TUB_R6_LOOP_THUMB_ROLL_RELIEF', '0'))
thumb_pitch_degrees = float(os.environ.get('FISH_TUB_R6_THUMB_PITCH', '30'))
assert -.02 <= center <= .15 and .7 <= depth <= 1.2
assert 1.1 <= rim_width <= 1.6 and 1.2 <= base_width <= 1.8
assert 0 <= drop <= .08
assert 0 <= base_lift <= .04
assert -70 <= thumb_open_degrees <= 70
assert -70 <= thumb_roll_degrees <= 70
assert 0 <= loop_thumb_relief_degrees <= 10
assert 0 <= loop_thumb_roll_relief_degrees <= 15
assert 0 <= thumb_pitch_degrees <= 80
assert 0 <= hand_pitch_degrees <= 45
assert 0 <= loop_hand_pitch_relief_degrees <= 10


def lower_fraction(z):
    return max(0.0, min(1.0, (.20-z)/.12))


def fitted_z(z):
    # Lift the exterior bottom just above the upper palms while keeping the
    # rear rim at the previous collision-free height against the tunic.
    return z - drop + base_lift*lower_fraction(z)


def fitted_x(x, z):
    return x * (rim_width + (base_width-rim_width)*lower_fraction(z))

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
                point.co.x = fitted_x(point.co.x, point.co.z)
                point.co.y = center + (point.co.y - old_center) * depth
                point.co.z = fitted_z(point.co.z)
    elif obj.name == 'Fish_Tub_Open_Wooden_Shell':
        for vertex in obj.data.vertices:
            vertex.co.x = fitted_x(vertex.co.x, vertex.co.z)
            vertex.co.y = center + (vertex.co.y - old_center) * depth
            vertex.co.z = fitted_z(vertex.co.z)
    elif obj.name.startswith('Fish_Tub_Catch_'):
        # The larger basin can show the original-sized catch.
        obj.location.y = center + (obj.location.y - old_center) * .95
        obj.location.z -= drop - .008

# R3-R5 had only an inner floor. A closed exterior floor is essential here:
# the user's cupped hands must visibly support a surface, not an open ring.
shell = bpy.data.objects['Fish_Tub_Open_Wooden_Shell']
bm = bmesh.new()
bm.from_mesh(shell.data)
bm.verts.ensure_lookup_table()
bm.faces.new([bm.verts[i] for i in reversed(range(32))])
bm.to_mesh(shell.data)
bm.free()
shell.data.update()

# The unchanged two-palm root still absorbs the donor's hand-width variation.
root['carry_design'] = 'closed broad base above both palms; no handles'
root['vessel_center_y_local'] = center
root['vessel_depth_scale'] = depth
root['vessel_rim_width_scale'] = rim_width
root['vessel_base_width_scale'] = base_width
root['vessel_drop_m'] = drop
root['vessel_base_lift_m'] = base_lift
root['thumb_open_degrees'] = thumb_open_degrees
root['thumb_roll_degrees'] = thumb_roll_degrees
root['loop_thumb_relief_degrees'] = loop_thumb_relief_degrees
root['loop_thumb_roll_relief_degrees'] = loop_thumb_roll_relief_degrees
root['thumb_pitch_degrees'] = thumb_pitch_degrees
root['hand_pitch_degrees'] = hand_pitch_degrees
root['loop_hand_pitch_relief_degrees'] = loop_hand_pitch_relief_degrees

# Keep the donor's mitten/palm geometry intact. Cache every original full-body
# pose before inserting any new keys. Without this cache the first edited key
# affects evaluation of subsequent frames and the hands drift off the vessel.
rig = bpy.data.objects['Fisherman_CC0_Rig']
source_pose = {}
for frame in range(61):
    scene.frame_set(frame)
    bpy.context.view_layer.update()
    source_pose[frame] = {
        bone: rig.pose.bones[bone].matrix.copy()
        for side in ('l', 'r')
        for bone in (f'hand_{side}', f'thumb_01_{side}')
    }
for frame in range(61):
    scene.frame_set(frame)
    bpy.context.view_layer.update()
    axis_y = root.rotation_quaternion @ Vector((0,1,0))
    axis_x = root.rotation_quaternion @ Vector((1,0,0))
    axis_z = root.rotation_quaternion @ Vector((0,0,1))
    edge_distance = min(frame, 60-frame)
    edge_weight = max(0.0, 1.0-edge_distance/6)
    frame_hand_pitch = hand_pitch_degrees + loop_hand_pitch_relief_degrees*edge_weight
    for side in ('l','r'):
        hand = rig.pose.bones[f'hand_{side}']
        pivot = hand.head.copy()
        delta = (Matrix.Translation(pivot) @
                 Matrix.Rotation(radians(frame_hand_pitch),4,axis_x) @
                 Matrix.Translation(-pivot))
        hand.matrix = delta @ source_pose[frame][hand.name]
        hand.keyframe_insert(data_path='rotation_quaternion', frame=frame)
    bpy.context.view_layer.update()
    for side, sign in (('l',1),('r',-1)):
        thumb = rig.pose.bones[f'thumb_01_{side}']
        pivot = thumb.head.copy()
        loop_relief = loop_thumb_relief_degrees * edge_weight
        roll_relief = loop_thumb_roll_relief_degrees * edge_weight
        delta = (Matrix.Translation(pivot) @
                 Matrix.Rotation(radians(thumb_pitch_degrees),4,axis_x) @
                 Matrix.Rotation(radians(sign*(thumb_roll_degrees+roll_relief)),4,axis_z) @
                 Matrix.Rotation(radians(sign*(thumb_open_degrees-loop_relief)),4,axis_y) @
                 Matrix.Translation(-pivot))
        hand = rig.pose.bones[f'hand_{side}']
        hand_pivot = source_pose[frame][hand.name].translation
        hand_delta = (Matrix.Translation(hand_pivot) @
                      Matrix.Rotation(radians(frame_hand_pitch),4,axis_x) @
                      Matrix.Translation(-hand_pivot))
        thumb.matrix = delta @ hand_delta @ source_pose[frame][thumb.name]
        thumb.keyframe_insert(data_path='rotation_quaternion', frame=frame)

camera = scene.camera
scene.cycles.samples = int(os.environ.get('FISH_TUB_R6_SAMPLES', '10'))
scene.render.resolution_percentage = int(os.environ.get('FISH_TUB_R6_RES', '65'))
camera.data.ortho_scale = 2.5
quick = os.environ.get('FISH_TUB_R6_QUICK') == '1'
render = os.environ.get('FISH_TUB_R6_RENDER') != '0'
if render and not quick:
    camera.location = (3.1, -4.1, 2.0)
    camera.rotation_euler = (Vector((0,0,1.05))-camera.location).to_track_quat('-Z','Y').to_euler()
    for frame in range(0, 60, 4):
        scene.frame_set(frame)
        scene.render.filepath = str(review / f'carry_r6_cradle_{frame:02d}.png')
        bpy.ops.render.render(write_still=True)
for name, location in (() if not render else (
    ('front', (0, -4, 1.9)),
    ('side', (4, -.6, 1.9)),
    ('rear', (0, 4, 1.9)),
)):
    scene.frame_set(30)
    camera.location = location
    camera.rotation_euler = (Vector((0,-.1,1.05))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath = str(review / f'carry_r6_cradle_{name}_30.png')
    bpy.ops.render.render(write_still=True)

for image in bpy.data.images:
    if image.source == 'FILE' and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(review / 'fisherman_carry_r6_cradle.blend'), compress=True)
print('R6_CRADLE', center, depth, rim_width, base_width, drop, base_lift)
