"""Measure evaluated palm vertices against the real carry-vessel shell.

Run with a saved fisherman carry scene open. This deliberately measures the
hand surfaces, not the forearm mesh or only palm bone tails.
"""
import json
from statistics import median
from pathlib import Path
import bpy
from mathutils.bvhtree import BVHTree

scene = bpy.context.scene
arms = bpy.data.objects['Male_Peasant_Arms']
shell = bpy.data.objects['Fish_Tub_Open_Wooden_Shell']
root = bpy.data.objects['Fisherman_Carry_Tub_Root']
print('HAND_GROUPS', [group.name for group in arms.vertex_groups
      if any(token in group.name.lower() for token in ('hand', 'thumb', 'index', 'middle', 'ring', 'pinky'))])


def shell_tree(depsgraph):
    obj = shell.evaluated_get(depsgraph)
    mesh = obj.to_mesh()
    tree = BVHTree.FromPolygons([obj.matrix_world @ v.co for v in mesh.vertices],
                                [list(p.vertices) for p in mesh.polygons])
    obj.to_mesh_clear()
    return tree


selectors = {}
for side in ('l','r'):
    names = {g.index for g in arms.vertex_groups
             if g.name.lower() == f'hand_{side}'}
    selectors[side] = [v.index for v in arms.data.vertices
                       if any(weight.group in names and weight.weight >= .45
                              for weight in v.groups)]
    print('PALM_SELECTION', side, len(selectors[side]))
    if not selectors[side]:
        raise RuntimeError(f'No palm geometry selected for {side}')

report = []
for frame in (0, 12, 24, 30, 44, 56):
    scene.frame_set(frame)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    depsgraph.update()
    evaluated = arms.evaluated_get(depsgraph)
    mesh = evaluated.to_mesh()
    to_root = root.matrix_world.inverted() @ evaluated.matrix_world
    tree = shell_tree(depsgraph)
    sample = {'frame':frame}
    for side, ids in selectors.items():
        points = [to_root @ mesh.vertices[i].co for i in ids]
        distances = []
        for point in points:
            world = root.matrix_world @ point
            nearest = tree.find_nearest(world)
            distances.append(nearest[3] if nearest else float('inf'))
        sample[side] = {
            'palm_bounds_root': [[round(min(p[axis] for p in points),4),
                                  round(max(p[axis] for p in points),4)]
                                 for axis in range(3)],
            'palm_centroid_root': [round(sum(p[axis] for p in points)/len(points),4)
                                   for axis in range(3)],
            'nearest_shell_distance_m': [round(min(distances),4),
                                         round(median(distances),4),
                                         round(max(distances),4)],
        }
    evaluated.to_mesh_clear()
    report.append(sample)
out = Path(__file__).resolve().parents[1] / 'fishing' / 'review' / 'palm_contact_report.json'
out.write_text(json.dumps(report, indent=2), encoding='utf-8')
print('PALM_CONTACT_REPORT', str(out))
