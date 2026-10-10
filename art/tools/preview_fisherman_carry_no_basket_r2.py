"""Render the raw carry retarget without a prop and measure boot/floor contact.

Run headlessly with art/fishing/review/fisherman_carry_r1_raw.blend open.
This is an unapproved motion audition; it does not modify the source scene.
"""
from pathlib import Path
import os
import bpy
from mathutils import Vector

review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
scene = bpy.context.scene

foot_meshes = [o for o in bpy.data.objects if o.type == 'MESH' and 'Feet' in o.name]
ground_meshes = [o for o in bpy.data.objects if o.type == 'MESH' and 'Ground' in o.name]
print('FOOT_MESHES', [o.name for o in foot_meshes])
print('GROUND_MESHES', [o.name for o in ground_meshes])
if not foot_meshes or not ground_meshes:
    raise RuntimeError('Expected weighted boot mesh and review ground are absent')

depsgraph = bpy.context.evaluated_depsgraph_get()
ground_top = max((o.matrix_world @ v.co).z for o in ground_meshes for v in o.data.vertices)
contact = []
for frame in range(61):
    scene.frame_set(frame)
    depsgraph.update()
    points = []
    for obj in foot_meshes:
        evaluated = obj.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        points.extend(evaluated.matrix_world @ v.co for v in mesh.vertices)
        evaluated.to_mesh_clear()
    lows = {side: min(v.z for v in points if (v.x < 0 if side == 'left' else v.x >= 0))
            for side in ('left', 'right')}
    contact.append((frame, lows['left'] - ground_top, lows['right'] - ground_top))
print('GROUND_TOP_M', round(ground_top, 4))
print('CONTACT_RANGE_M',
      'left', round(min(row[1] for row in contact), 4), round(max(row[1] for row in contact), 4),
      'right', round(min(row[2] for row in contact), 4), round(max(row[2] for row in contact), 4))
print('CONTACT_SAMPLES_M', [(f, round(l, 3), round(r, 3)) for f, l, r in contact if f % 5 == 0])

# Correct only the global floor datum. The donor's feet sit roughly 5-7 cm
# below this scene's review floor. Keep the R1 raw scene intact and save this
# as a separate review candidate; this does not solve toe/heel timing.
fix_contact = os.environ.get('FISHERMAN_CARRY_CONTACT_FIX') == '1'
if fix_contact:
    rig = bpy.data.objects['Fisherman_CC0_Rig']
    base_z = rig.location.z
    for frame, left, right in contact:
        scene.frame_set(frame)
        rig.location.z = base_z + max(0.0, 0.003 - min(left, right))
        rig.keyframe_insert(data_path='location', frame=frame)
    corrected = []
    for frame in range(61):
        scene.frame_set(frame)
        depsgraph.update()
        obj = foot_meshes[0].evaluated_get(depsgraph)
        mesh = obj.to_mesh()
        corrected.append(min((obj.matrix_world @ v.co).z for v in mesh.vertices) - ground_top)
        obj.to_mesh_clear()
    print('CORRECTED_MIN_GAP_M', round(min(corrected), 4), 'MAX_GAP_M', round(max(corrected), 4))

scene.render.resolution_percentage = 58
scene.cycles.samples = 8
camera = scene.camera
camera.data.ortho_scale = 2.45
camera.location = (3.1, -4.1, 2.0)
camera.rotation_euler = (Vector((0, 0, 1.05)) - camera.location).to_track_quat('-Z', 'Y').to_euler()
stem = 'carry_r2_grounded' if fix_contact else 'carry_r2_no_basket'
for frame in range(0, 60, 4):
    scene.frame_set(frame)
    scene.render.filepath = str(review / f'{stem}_{frame:02d}.png')
    bpy.ops.render.render(write_still=True)
if fix_contact:
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(review / 'fisherman_carry_r2_grounded.blend'), compress=True)
