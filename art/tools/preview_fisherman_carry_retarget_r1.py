"""Audition Quaternius Walk_Carry_Loop on the R7 fisherman, without changing it.

Run headlessly from the repository root with fisherman_land_v7.blend open.
The output is an unequipped raw retarget for diagnosis, not an approved walk.
"""
from pathlib import Path
import json
import math
import hashlib
import os
import bpy
from mathutils import Matrix, Vector

ART = Path(__file__).resolve().parents[1]
REVIEW = ART / 'fishing' / 'review'
SOURCE = ART / 'fishing' / 'assets' / 'quaternius' / 'UAL2_Standard.glb'
assert hashlib.sha256(SOURCE.read_bytes()).hexdigest() == '8cee20ab1bc55130092447e810e26df22dd2803eccc54f52137a7d54d7ab88a8'
target = bpy.data.objects['Fisherman_CC0_Rig']
assert len(bpy.data.objects['Male_Peasant_Body'].data.vertices) == 1120
scene = bpy.context.scene
scene.render.fps = 30
scene.render.fps_base = 1
existing = set(bpy.data.objects)
existing_actions = set(bpy.data.actions)
bpy.ops.import_scene.gltf(filepath=str(SOURCE))
imported = set(bpy.data.objects) - existing
source = next(obj for obj in imported if obj.type == 'ARMATURE')
source.name = 'Fisherman_UAL2_Carry_Source'
actions = {a.name: a for a in set(bpy.data.actions) - existing_actions}
assert len(source.data.bones) == len(target.data.bones) == 65
assert {b.name for b in source.data.bones} == {b.name for b in target.data.bones}
assert (source.matrix_world.to_quaternion().rotation_difference(target.matrix_world.to_quaternion()).angle < math.radians(0.01))
for obj in imported:
    obj.hide_render = True

def activate(rig, action):
    rig.animation_data_create()
    for track in rig.animation_data.nla_tracks:
        track.mute = True
    rig.animation_data.action = action
    if action.slots:
        rig.animation_data.action_slot = action.slots[0]

def local_rest(bone):
    return bone.parent.matrix_local.inverted() @ bone.matrix_local if bone.parent else bone.matrix_local.copy()

donor = actions['Walk_Carry_Loop']
activate(source, donor)
start, end = map(int, donor.frame_range)
assert (start, end) == (0, 60)
samples = []
for frame in range(start, end + 1):
    scene.frame_set(frame)
    samples.append({bone.name: bone.matrix.copy() for bone in source.pose.bones})

new = bpy.data.actions.new('Fisherman_Walk_Carry_R1_Raw_Retarget')
new.use_fake_user = True
activate(target, new)
scale = target.data.bones['pelvis'].head_local.z / source.data.bones['pelvis'].head_local.z
for frame, posed in enumerate(samples):
    scene.frame_set(frame)
    desired = {}
    for donor_bone in source.data.bones:
        name = donor_bone.name
        target_bone = target.data.bones[name]
        parent = target_bone.parent
        q = posed[name].to_quaternion() @ donor_bone.matrix_local.to_quaternion().inverted() @ target_bone.matrix_local.to_quaternion()
        source_nominal = (posed[donor_bone.parent.name] @ local_rest(donor_bone)).translation if donor_bone.parent else donor_bone.head_local
        translated = (posed[name].translation - source_nominal) * scale
        target_nominal = (desired[parent.name] @ local_rest(target_bone)).translation if parent else target_bone.head_local
        matrix = q.to_matrix().to_4x4()
        matrix.translation = target_nominal + translated
        desired[name] = matrix
        parent_pose = desired[parent.name] if parent else Matrix.Identity(4)
        parent_rest = parent.matrix_local if parent else Matrix.Identity(4)
        basis = target_bone.convert_local_to_pose(matrix, target_bone.matrix_local,
                                                  parent_matrix=parent_pose,
                                                  parent_matrix_local=parent_rest, invert=True)
        pose_bone = target.pose.bones[name]
        pose_bone.matrix_basis = basis
        pose_bone.rotation_mode = 'QUATERNION'
        for path in ('location', 'rotation_quaternion', 'scale'):
            pose_bone.keyframe_insert(data_path=path, frame=frame)

for fc in new.fcurves:
    for key in fc.keyframe_points:
        key.interpolation = 'LINEAR'

for obj in imported:
    obj.hide_set(True)
scene.frame_start = 0
scene.frame_end = 60
scene.frame_set(0)
hand_data = []
for frame in range(0, 61):
    scene.frame_set(frame)
    hands = [target.matrix_world @ target.pose.bones[name].head for name in ('hand_l', 'hand_r')]
    hand_data.append({'frame': frame, 'left': list(hands[0]), 'right': list(hands[1]),
                      'separation': (hands[0] - hands[1]).length})
(REVIEW / 'carry_r1_hands.json').write_text(json.dumps(hand_data, indent=2))
print('CARRY_HANDS', min(d['separation'] for d in hand_data), max(d['separation'] for d in hand_data))
for frame in (0, 15, 30, 45, 60):
    d = hand_data[frame]
    print('HAND_FRAME', frame, d['left'], d['right'])

scene.cycles.samples = 10
scene.render.resolution_percentage = 65
camera = scene.camera
camera.data.ortho_scale = 2.52
for frame in (() if os.environ.get('FISHERMAN_CARRY_SKIP_RENDER') == '1' else (0, 15, 30, 45)):
    scene.frame_set(frame)
    camera.location = (3.1, -4.1, 2.0)
    camera.rotation_euler = (Vector((0, 0, 1.05)) - camera.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = str(REVIEW / f'carry_r1_raw_{frame:02d}.png')
    bpy.ops.render.render(write_still=True)

# The target action is baked. Keep the source GLB on disk, but do not embed all
# 43 source actions and donor meshes in this small editable review scene.
for obj in imported:
    if bpy.data.objects.get(obj.name):
        bpy.data.objects.remove(obj, do_unlink=True)
for action in actions.values():
    bpy.data.actions.remove(action)
bpy.ops.outliner.orphans_purge(do_recursive=True)
for image in bpy.data.images:
    if image.source == 'FILE' and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / 'fisherman_carry_r1_raw.blend'), compress=True)
