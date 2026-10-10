"""Search bounded thumb-base rotations against real R6 vessel meshes.

Frame-30 diagnostic only. A low intersection count here is a candidate for
full-action review, never proof of a finished grip.
"""
from math import radians
import itertools
import os
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

scene = bpy.context.scene
sample_frame = float(os.environ.get('FISH_TUB_SEARCH_FRAME', '30'))
scene.frame_set(int(sample_frame), subframe=sample_frame % 1)
rig = bpy.data.objects['Fisherman_CC0_Rig']
root = bpy.data.objects['Fisherman_Carry_Tub_Root']
arms = bpy.data.objects['Male_Peasant_Arms']
props = [bpy.data.objects[n] for n in
         ('Fish_Tub_Open_Wooden_Shell', 'Fish_Tub_Thick_Oval_Lip',
          'Fish_Tub_Lower_Iron_Hoop', 'Fish_Tub_Upper_Iron_Hoop')]
thumbs = {side:rig.pose.bones[f'thumb_01_{side}'] for side in ('l','r')}
hands = {side:rig.pose.bones[f'hand_{side}'] for side in ('l','r')}
original = {bone.name:bone.rotation_quaternion.copy()
            for bone in list(thumbs.values())+list(hands.values())}


def bvh(obj, depsgraph):
    eva = obj.evaluated_get(depsgraph)
    mesh = eva.to_mesh()
    result = BVHTree.FromPolygons([eva.matrix_world @ v.co for v in mesh.vertices],
                                   [list(p.vertices) for p in mesh.polygons])
    eva.to_mesh_clear()
    return result


depsgraph = bpy.context.evaluated_depsgraph_get()
prop_trees = [(obj.name,bvh(obj,depsgraph)) for obj in props]
axis_x = root.rotation_quaternion @ Vector((1,0,0))
axis_y = root.rotation_quaternion @ Vector((0,1,0))
axis_z = root.rotation_quaternion @ Vector((0,0,1))
scores = []
for wrist,opened,pitched,rolled in itertools.product((0,10),
                                                      (-60,-30,0,30,60),
                                                      (-60,-30,0,30,60),
                                                      (-60,-30,0,30,60)):
    for bone in hands.values():
        bone.rotation_quaternion = original[bone.name].copy()
    for side,bone in thumbs.items():
        bone.rotation_quaternion = original[bone.name].copy()
    bpy.context.view_layer.update()
    for bone in hands.values():
        pivot = bone.head.copy()
        delta = (Matrix.Translation(pivot) @
                 Matrix.Rotation(radians(wrist),4,axis_x) @
                 Matrix.Translation(-pivot))
        bone.matrix = delta @ bone.matrix
    bpy.context.view_layer.update()
    for side,sign in (('l',1),('r',-1)):
        bone = thumbs[side]
        pivot = bone.head.copy()
        delta = (Matrix.Translation(pivot) @
                 Matrix.Rotation(radians(pitched),4,axis_x) @
                 Matrix.Rotation(radians(sign*rolled),4,axis_z) @
                 Matrix.Rotation(radians(sign*opened),4,axis_y) @
                 Matrix.Translation(-pivot))
        bone.matrix = delta @ bone.matrix
    bpy.context.view_layer.update()
    depsgraph.update()
    arms_tree = bvh(arms,depsgraph)
    counts = {name:len(arms_tree.overlap(tree)) for name,tree in prop_trees}
    scores.append((sum(counts.values()),wrist,opened,pitched,rolled,counts))
for result in sorted(scores)[:20]:
    print('THUMB_SCORE',result)
