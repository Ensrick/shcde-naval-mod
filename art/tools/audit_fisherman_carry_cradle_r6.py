"""Audit the actual skinned fisherman and the R6 closed basin over the walk.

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
rear_chest_gaps = []
left_palm_arm_gaps = []
right_palm_arm_gaps = []
for sample in range(121):
    frame = sample / 2
    scene.frame_set(sample // 2, subframe=(sample % 2) * .5)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    depsgraph.update()
    expected = (rig.pose.bones['hand_l'].tail + rig.pose.bones['hand_r'].tail) * .5
    anchor_error = max(anchor_error, (root.location - expected).length)
    human_trees = [(obj.name, bvh(obj, depsgraph)) for obj in humans]
    prop_trees = [(obj.name, bvh(obj, depsgraph)) for obj in props]
    body_tree = human_trees[1][1]
    arms_tree = human_trees[0][1]
    shell_obj = props[0].evaluated_get(depsgraph)
    shell_mesh = shell_obj.to_mesh()
    chest = []
    left = []
    right = []
    center_y = float(root['vessel_center_y_local'])
    drop = float(root['vessel_drop_m'])
    for vertex in shell_mesh.vertices:
        local = vertex.co
        world = shell_obj.matrix_world @ local
        if local.z > .18-drop and local.y > center_y+.065 and abs(local.x) < .16:
            near = body_tree.find_nearest(world)
            if near:
                chest.append(near[3])
        if local.z < .13-drop and abs(local.x) > .115:
            near = arms_tree.find_nearest(world)
            if near:
                (left if local.x > 0 else right).append(near[3])
    shell_obj.to_mesh_clear()
    assert chest and left and right, 'Missing anatomical contact selection'
    rear_chest_gaps.append(min(chest))
    left_palm_arm_gaps.append(min(left))
    right_palm_arm_gaps.append(min(right))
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
    'frames_sampled': 121,
    'sample_step_frames': .5,
    'pairs_checked': 121 * len(humans) * len(props),
    'max_hand_midpoint_anchor_error_m': round(anchor_error, 6),
    'human_tub_triangle_overlaps': overlaps,
    'fish_shell_triangle_overlaps': fish_overlaps,
    'fish_parts_parented_to_tub': len(fish_parts),
    'rear_rim_to_tunic_gap_m': [round(min(rear_chest_gaps),4), round(max(rear_chest_gaps),4)],
    'rear_rim_max_gap_frame': rear_chest_gaps.index(max(rear_chest_gaps)) / 2,
    'left_lower_tub_to_arm_gap_m': [round(min(left_palm_arm_gaps),4), round(max(left_palm_arm_gaps),4)],
    'right_lower_tub_to_arm_gap_m': [round(min(right_palm_arm_gaps),4), round(max(right_palm_arm_gaps),4)],
    'visual_support_review_required': True,
}
(review / 'carry_r6_cradle_audit.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
# The rig and prop both have authored integer keys; the small additive wrist
# correction moves the hand midpoint while the tub keeps the donor anchor.
# Allow at most 6 mm across half frames (under one fifth of a mitten width).
if anchor_error > .006 or overlaps or fish_overlaps:
    raise RuntimeError('R6 carry collision or attachment audit failed')
