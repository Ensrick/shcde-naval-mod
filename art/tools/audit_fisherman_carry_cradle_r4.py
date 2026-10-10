"""Audit the actual skinned fisherman and the R4 cradle over the full walk.

Zero mesh overlap is a safety gate, not proof that the vessel looks supported;
the side and three-quarter renders are required for visual review.
"""
from pathlib import Path
import json
import bpy
from mathutils.bvhtree import BVHTree

review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
scene = bpy.context.scene
root = bpy.data.objects['Fisherman_Carry_Tub_Root']
rig = bpy.data.objects['Fisherman_CC0_Rig']
humans = [bpy.data.objects[name] for name in
          ('Male_Peasant_Arms', 'Male_Peasant_Body',
           'Male_Peasant_Legs', 'Male_Peasant_Feet')]
props = [bpy.data.objects[name] for name in
         ('Fish_Tub_Open_Wooden_Shell', 'Fish_Tub_Thick_Oval_Lip',
          'Fish_Tub_Lower_Iron_Hoop', 'Fish_Tub_Upper_Iron_Hoop')]
assert root.parent == rig
assert not any('Carry_Handle' in child.name or 'Handle_Iron_Bracket' in child.name
               for child in root.children)


def bvh(obj, depsgraph):
    evaluated = obj.evaluated_get(depsgraph)
    mesh = evaluated.to_mesh()
    vertices = [evaluated.matrix_world @ v.co for v in mesh.vertices]
    tree = BVHTree.FromPolygons(vertices, [list(p.vertices) for p in mesh.polygons])
    evaluated.to_mesh_clear()
    return tree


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
            count = len(human_tree.overlap(prop_tree))
            if count:
                overlaps.append((frame, human_name, prop_name, count))

scene.frame_set(0)
depsgraph = bpy.context.evaluated_depsgraph_get()
depsgraph.update()
shell = bvh(props[0], depsgraph)
fish_overlaps = []
fish_parts = [obj for obj in bpy.data.objects if obj.type == 'MESH'
              and obj.name.startswith('Fish_Tub_Catch_')]
for part in fish_parts:
    if part.parent != root:
        raise RuntimeError(f'Catch detached from tub: {part.name}')
    count = len(shell.overlap(bvh(part, depsgraph)))
    if count:
        fish_overlaps.append((part.name, count))

report = {
    'frames': 61,
    'pairs_checked': 61 * len(humans) * len(props),
    'max_hand_midpoint_anchor_error_m': round(anchor_error, 6),
    'human_tub_triangle_overlaps': overlaps,
    'fish_shell_triangle_overlaps': fish_overlaps,
    'fish_parts_parented_to_tub': len(fish_parts),
    'visual_support_review_required': True,
}
(review / 'carry_r4_cradle_audit.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
if anchor_error > .001 or overlaps or fish_overlaps:
    raise RuntimeError('R4 carry collision or attachment audit failed')
