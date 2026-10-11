"""Check mackerel carry assembly without modifying its saved Blender scene."""
from pathlib import Path
import json

import bpy
from mathutils.bvhtree import BVHTree


REVIEW = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
scene = bpy.context.scene
root = bpy.data.objects['Fisherman_Carry_Tub_Root']
fish = sorted((o for o in root.children if o.name.startswith('Randibu_Mackerel_Tub_')),
              key=lambda o: o.name)
assert len(fish) == 26, f'Expected 26 European mackerel; got {len(fish)}'
assert not [o for o in root.children if o.name.startswith('Fish_Tub_Catch_')]
assert root['catch_source'].startswith('Randibu European mackerel')
assert all(o.data is fish[0].data for o in fish)
assert all(o.parent is root for o in fish)
assert all(node.image.packed_file is not None
           for mat in fish[0].data.materials if mat and mat.use_nodes
           for node in mat.node_tree.nodes if node.type == 'TEX_IMAGE' and node.image)


def tree(obj, graph):
    evaluated = obj.evaluated_get(graph)
    mesh = evaluated.to_mesh()
    verts = [evaluated.matrix_world @ vertex.co for vertex in mesh.vertices]
    result = BVHTree.FromPolygons(verts, [list(p.vertices) for p in mesh.polygons])
    evaluated.to_mesh_clear()
    return result


shell = bpy.data.objects['Fish_Tub_Open_Wooden_Shell']
people = [bpy.data.objects[name] for name in
          ('Male_Peasant_Arms', 'Male_Peasant_Body',
           'Male_Peasant_Legs', 'Male_Peasant_Feet')]
contacts = []
for frame in range(0, 61, 4):
    scene.frame_set(frame)
    graph = bpy.context.evaluated_depsgraph_get()
    graph.update()
    shell_tree = tree(shell, graph)
    human_trees = [(obj.name, tree(obj, graph)) for obj in people]
    for item in fish:
        fish_tree = tree(item, graph)
        if fish_tree.overlap(shell_tree):
            contacts.append([frame, item.name, shell.name])
        for name, human_tree in human_trees:
            if fish_tree.overlap(human_tree):
                contacts.append([frame, item.name, name])

result = {
    'frames_checked': list(range(0, 61, 4)),
    'fish_count': len(fish),
    'one_source_mesh': True,
    'all_parented_to_tub': True,
    'source_texture_packed': True,
    'fish_shell_or_human_contacts': contacts,
    'visual_review_required': True,
}
(REVIEW / 'mackerel_r8_carry_audit.json').write_text(json.dumps(result, indent=2), encoding='utf-8')
print('MACKEREL_AUDIT', json.dumps(result))
if contacts:
    raise SystemExit('Fish penetrate shell or fisherman')
