"""Locate R6 tub/arm collision faces so the geometry can be corrected locally."""
from collections import Counter
import os
import bpy
from mathutils.bvhtree import BVHTree

scene = bpy.context.scene
sample_frame = float(os.environ.get('FISH_TUB_PROBE_FRAME','30'))
scene.frame_set(int(sample_frame), subframe=sample_frame % 1)
depsgraph = bpy.context.evaluated_depsgraph_get()
depsgraph.update()


def tree(obj):
    eva = obj.evaluated_get(depsgraph)
    mesh = eva.to_mesh()
    vertices = [eva.matrix_world @ v.co for v in mesh.vertices]
    polys = [list(p.vertices) for p in mesh.polygons]
    result = BVHTree.FromPolygons(vertices, polys)
    eva.to_mesh_clear()
    return result

arms = tree(bpy.data.objects['Male_Peasant_Arms'])
shell = tree(bpy.data.objects['Fish_Tub_Open_Wooden_Shell'])
hits = arms.overlap(shell)
print('TOTAL_HITS', len(hits))
print('SHELL_FACE_COUNTS', Counter(j for _,j in hits).most_common(35))
print('SHELL_LAYERS', Counter('outer_wall' if j < 96 else
                              'inner_wall' if j < 160 else
                              'inner_floor' if j == 160 else
                              'outer_floor' for _,j in hits))
arms_obj = bpy.data.objects['Male_Peasant_Arms']
arms_eva = arms_obj.evaluated_get(depsgraph)
mesh = arms_eva.to_mesh()
root = bpy.data.objects['Fisherman_Carry_Tub_Root']
to_root = root.matrix_world.inverted() @ arms_eva.matrix_world
points = [to_root @ mesh.vertices[i].co
          for poly_id in {i for i,_ in hits}
          for i in mesh.polygons[poly_id].vertices]
print('HIT_ARM_VERTICES_BOUNDS',
      [(round(min(v[axis] for v in points),4),round(max(v[axis] for v in points),4))
       for axis in range(3)])
groups = Counter()
if len(mesh.vertices) == len(arms_obj.data.vertices):
    for poly_id in {i for i,_ in hits}:
        for vert_id in mesh.polygons[poly_id].vertices:
            source = arms_obj.data.vertices[vert_id]
            for weight in source.groups:
                if weight.weight >= .4:
                    groups[arms_obj.vertex_groups[weight.group].name] += 1
print('HIT_ARM_GROUPS', groups.most_common(20))
arms_eva.to_mesh_clear()
rig = bpy.data.objects['Fisherman_CC0_Rig']
for side in ('l','r'):
    for prefix in ('hand','thumb_01','thumb_02','thumb_03'):
        bone = rig.pose.bones.get(f'{prefix}_{side}')
        if bone:
            head = root.matrix_world.inverted() @ (rig.matrix_world @ bone.head)
            tail = root.matrix_world.inverted() @ (rig.matrix_world @ bone.tail)
            print('BONE', bone.name, 'mode', bone.rotation_mode,
                  'head', tuple(round(v,4) for v in head),
                  'tail', tuple(round(v,4) for v in tail),
                  'local_euler', tuple(round(v,4) for v in bone.rotation_euler))
