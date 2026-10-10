"""Check actual fisherman/tub mesh intersections over the 61-frame carry.

Run headlessly with fisherman_carry_r3_tub.blend open. The analytic proxy in
the builder is intentionally insufficient: triangles can cross a handle while
all hand vertices remain outside it. This BVH gate checks real mesh triangles.
"""
from pathlib import Path
import json
import bpy
from mathutils.bvhtree import BVHTree

review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
scene = bpy.context.scene
rig = bpy.data.objects['Fisherman_CC0_Rig']
root = bpy.data.objects['Fisherman_Carry_Tub_Root']
assert root.parent == rig
humans = [bpy.data.objects[n] for n in
          ('Male_Peasant_Arms', 'Male_Peasant_Body',
           'Male_Peasant_Legs', 'Male_Peasant_Feet')]
props = [bpy.data.objects[n] for n in
         ('Fish_Tub_Open_Wooden_Shell', 'Fish_Tub_Thick_Oval_Lip',
          'Fish_Tub_Lower_Iron_Hoop', 'Fish_Tub_Upper_Iron_Hoop',
          'Fish_Tub_Carry_Handle_L', 'Fish_Tub_Carry_Handle_R',
          'Fish_Tub_Handle_Iron_Bracket_L',
          'Fish_Tub_Handle_Iron_Bracket_R')]


def bvh(obj, depsgraph):
    evaluated = obj.evaluated_get(depsgraph)
    mesh = evaluated.to_mesh()
    vertices = [evaluated.matrix_world @ v.co for v in mesh.vertices]
    polygons = [list(p.vertices) for p in mesh.polygons]
    result = BVHTree.FromPolygons(vertices, polygons, all_triangles=False)
    evaluated.to_mesh_clear()
    return result


overlaps = []
anchor_error = 0.0
for frame in range(61):
    scene.frame_set(frame)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    depsgraph.update()
    expected = (rig.pose.bones['hand_l'].tail + rig.pose.bones['hand_r'].tail) * .5
    anchor_error = max(anchor_error, (root.location - expected).length)
    human_trees = [(obj.name, bvh(obj, depsgraph)) for obj in humans]
    prop_trees = [(obj.name, bvh(obj, depsgraph)) for obj in props]
    for human_name, human_tree in human_trees:
        for prop_name, prop_tree in prop_trees:
            hit_count = len(human_tree.overlap(prop_tree))
            if hit_count:
                overlaps.append((frame, human_name, prop_name, hit_count))

scene.frame_set(0)
depsgraph = bpy.context.evaluated_depsgraph_get()
depsgraph.update()
shell_tree = bvh(bpy.data.objects['Fish_Tub_Open_Wooden_Shell'], depsgraph)
fish_overlaps = []
fish_parts = [obj for obj in bpy.data.objects if obj.type == 'MESH'
              and obj.name.startswith('Fish_Tub_Catch_')]
assert fish_parts
for part in fish_parts:
    count = len(shell_tree.overlap(bvh(part, depsgraph)))
    if count:
        fish_overlaps.append((part.name, count))
    assert part.parent == root, part.name

report = {
    'frames': 61,
    'human_meshes': [obj.name for obj in humans],
    'tub_meshes': [obj.name for obj in props],
    'pairs_checked': 61 * len(humans) * len(props),
    'max_hand_midpoint_anchor_error_m': round(anchor_error, 6),
    'human_tub_triangle_overlaps': overlaps,
    'fish_shell_triangle_overlaps': fish_overlaps,
    'fish_parts_parented_to_tub': len(fish_parts),
}
path = review / 'carry_r3_tub_audit.json'
path.write_text(json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
if anchor_error > .001 or overlaps or fish_overlaps:
    raise RuntimeError('Fisherman fish-tub carry collision or anchor audit failed')
