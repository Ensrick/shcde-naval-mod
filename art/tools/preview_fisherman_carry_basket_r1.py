"""Fit a simple review basket to the raw fisherman carry retarget and render.

Run headlessly with fisherman_carry_r1_raw.blend open. The basket and motion
remain an animation audition, not an installed or approved worker action.
"""
from pathlib import Path
import math
import os
import bpy
from mathutils import Vector

REVIEW = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
rig = bpy.data.objects['Fisherman_CC0_Rig']
scene = bpy.context.scene

def material(name, color, roughness=0.9):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = (*color, 1)
    bsdf.inputs['Roughness'].default_value = roughness
    return mat

wicker = material('Fisherman_Basket_Wicker', (0.36, 0.19, 0.075))
dark = material('Fisherman_Basket_Weave_Shadow', (0.20, 0.095, 0.037))
rim = material('Fisherman_Basket_Rim', (0.45, 0.25, 0.10))
fish = material('Fisherman_Basket_Fish', (0.21, 0.27, 0.26), 0.48)

root = bpy.data.objects.new('Fisherman_Carry_Basket_Root', None)
bpy.context.collection.objects.link(root)

# An oval wicker basket with an actual open mouth and inset floor.
segments = 32
levels = [(0.0, 0.167, 0.111), (0.018, 0.172, 0.116), (0.18, 0.225, 0.145),
          (0.18, 0.207, 0.129), (0.035, 0.153, 0.096)]
verts = []
faces = []
for z, rx, ry in levels:
    for i in range(segments):
        a = 2 * math.pi * i / segments
        verts.append((rx * math.cos(a), ry * math.sin(a), z))
for j in range(len(levels)-1):
    for i in range(segments):
        n = (i + 1) % segments
        faces.append((j*segments+i, j*segments+n, (j+1)*segments+n, (j+1)*segments+i))
faces.append(tuple(range((len(levels)-1)*segments, len(levels)*segments)))
mesh = bpy.data.meshes.new('Fisherman_Wicker_Basket_Shell')
mesh.from_pydata(verts, [], faces)
mesh.update()
shell = bpy.data.objects.new('Fisherman_Wicker_Basket_Shell', mesh)
bpy.context.collection.objects.link(shell)
shell.parent = root
shell.data.materials.append(wicker)
for polygon in shell.data.polygons:
    polygon.use_smooth = True

def tube(name, points, radius, mat, closed=False):
    curve = bpy.data.curves.new(name, 'CURVE')
    curve.dimensions = '3D'
    curve.bevel_depth = radius
    curve.bevel_resolution = 2
    spline = curve.splines.new('POLY')
    spline.points.add(len(points)-1)
    for point, co in zip(spline.points, points):
        point.co = (*co, 1)
    spline.use_cyclic_u = closed
    obj = bpy.data.objects.new(name, curve)
    bpy.context.collection.objects.link(obj)
    obj.parent = root
    curve.materials.append(mat)
    return obj

for z in (0.023, 0.046, 0.069, 0.092, 0.115, 0.138, 0.162):
    t = (z - 0.018) / 0.162
    rx = 0.172 + 0.053*t
    ry = 0.116 + 0.029*t
    tube(f'Fisherman_Basket_Weave_Ring_{z:.3f}',
         [(rx*math.cos(2*math.pi*i/64), ry*math.sin(2*math.pi*i/64),
           z+0.002*math.sin(6*2*math.pi*i/64)) for i in range(64)], 0.003, dark, True)
for i in range(24):
    a = 2*math.pi*i/24
    tube(f'Fisherman_Basket_Wicker_Stake_{i:02d}',
         [((0.17+0.055*t)*math.cos(a+0.012*math.sin(t*12)),
           (0.114+0.031*t)*math.sin(a+0.012*math.sin(t*12)),
           0.013+0.166*t) for t in [j/16 for j in range(17)]], 0.0024, rim)
tube('Fisherman_Basket_Rim_Braid',
     [(0.226*math.cos(2*math.pi*i/64),0.146*math.sin(2*math.pi*i/64),0.181)
      for i in range(64)], 0.007, rim, True)

# Short outer grips, positioned at the palms rather than overhead handles.
for side in (-1, 1):
    tube(f'Fisherman_Basket_Side_Handle_{side}',
         [(side*(0.200+0.014*math.sin(math.pi*j/16)),
           0.100+0.030*math.sin(math.pi*j/16), 0.075+0.037*math.cos(math.pi*j/16))
          for j in range(17)], 0.009, rim)

# A few contents near the rim make the load visible, without pretending this is
# a finished fish asset. These simple forms are part of the review prop only.
for i, (x, y, z) in enumerate([(-.09,-.04,.152),(.015,.025,.146),(.105,-.015,.157)]):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=6, radius=1)
    obj = bpy.context.object
    obj.name = f'Fisherman_Basket_Fish_Placeholder_{i}'
    obj.parent = root
    obj.location = (x, y, z)
    obj.scale = (0.070, 0.023, 0.015)
    obj.data.materials.append(fish)

contacts = []
for frame in range(61):
    scene.frame_set(frame)
    left = rig.matrix_world @ rig.pose.bones['hand_l'].head
    right = rig.matrix_world @ rig.pose.bones['hand_r'].head
    center = (left + right) / 2
    root.location = (center.x, center.y-0.10, center.z-0.075)
    root.rotation_euler = (0, (left.z-right.z)/0.45, 0)
    root.keyframe_insert(data_path='location', frame=frame)
    root.keyframe_insert(data_path='rotation_euler', frame=frame)
    bpy.context.view_layer.update()
    # Compare wrist origins to a fixed side grip. This is a rough contact proxy,
    # not a palm-surface/finger collision result.
    grip_left = root.matrix_world @ Vector((0.215,0.110,0.075))
    grip_right = root.matrix_world @ Vector((-0.215,0.110,0.075))
    contacts.append((frame,(left-grip_left).length,(right-grip_right).length))
print('BASKET_WRIST_GRIP_MAX_M', max(c[1] for c in contacts),max(c[2] for c in contacts))

scene.render.resolution_percentage = 58
scene.cycles.samples = 8
camera = scene.camera
camera.data.ortho_scale = 2.45
camera.location = (3.1,-4.1,2.0)
camera.rotation_euler = (Vector((0,0,1.05))-camera.location).to_track_quat('-Z','Y').to_euler()
for frame in (() if os.environ.get('FISHERMAN_CARRY_SKIP_RENDER') == '1' else range(0,60,4)):
    scene.frame_set(frame)
    scene.render.filepath = str(REVIEW / f'carry_r1_basket_{frame:02d}.png')
    bpy.ops.render.render(write_still=True)

for image in bpy.data.images:
    if image.source == 'FILE' and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / 'fisherman_carry_r1_basket.blend'), compress=True)
