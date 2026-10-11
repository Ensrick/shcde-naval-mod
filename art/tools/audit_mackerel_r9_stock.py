"""Check R9 added fish count, provenance and wooden tray-rail clearance."""
from pathlib import Path
import json

import bpy
from mathutils.bvhtree import BVHTree


scene = bpy.context.scene
fish = [o for o in scene.objects if o.name.startswith('Granary_European_Mackerel_')]
added = [o for o in fish if o.name.startswith('Granary_European_Mackerel_R9_')]
assert len(fish) == 26 and len(added) == 8
assert len({o.data.as_pointer() for o in fish}) == 1
assert all(o['source'] == 'Randibu European mackerel, CC BY 4.0' for o in fish)
assert all(node.image.packed_file is not None
           for mat in fish[0].data.materials if mat and mat.use_nodes
           for node in mat.node_tree.nodes if node.type == 'TEX_IMAGE' and node.image)


def tree(obj):
    vertices = [obj.matrix_world @ vertex.co for vertex in obj.data.vertices]
    return BVHTree.FromPolygons(vertices, [list(p.vertices) for p in obj.data.polygons])


rails = [o for o in scene.objects
         if o.name.startswith('Tray long rail ') or o.name.startswith('Tray end rail ')]
assert len(rails) == 4
rail_trees = [(rail.name, tree(rail)) for rail in rails]
contacts = [(item.name, name) for item in added
            for name, rail_tree in rail_trees if tree(item).overlap(rail_tree)]
result = {'total_fish': len(fish), 'new_fish': len(added),
          'source_texture_packed': True, 'new_fish_rail_contacts': contacts,
          'visual_review_required': True}
out = Path(__file__).resolve().parents[1] / 'fishing' / 'review' / 'mackerel_r9_stock_audit.json'
out.write_text(json.dumps(result, indent=2), encoding='utf-8')
print('MACKEREL_R9_STOCK_AUDIT', json.dumps(result))
if contacts:
    raise SystemExit('New fish penetrate wooden tray rails')
