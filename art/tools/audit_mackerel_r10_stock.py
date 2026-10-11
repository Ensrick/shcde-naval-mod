"""Audit the complete 26-fish R10 Granary tray, not only the additions."""
from collections import Counter
from pathlib import Path
import json

import bpy
from mathutils.bvhtree import BVHTree


scene = bpy.context.scene
fish = [o for o in scene.objects if o.name.startswith('Granary_European_Mackerel_')]
assert len(fish) == 26
layer_counts = Counter(int(o['rack_layer']) for o in fish)
assert len({o.data.as_pointer() for o in fish}) == 1
assert all(o['source'] == 'Randibu European mackerel, CC BY 4.0' for o in fish)
assert all(node.image.packed_file is not None
           for mat in fish[0].data.materials if mat and mat.use_nodes
           for node in mat.node_tree.nodes if node.type == 'TEX_IMAGE' and node.image)


def vertices(obj):
    return [obj.matrix_world @ vertex.co for vertex in obj.data.vertices]


def tree(obj):
    return BVHTree.FromPolygons(vertices(obj),
                                [list(p.vertices) for p in obj.data.polygons])


rails = [o for o in scene.objects
         if o.name.startswith('Tray long rail ') or o.name.startswith('Tray end rail ')]
assert len(rails) == 4
rail_trees = [(rail.name, tree(rail)) for rail in rails]
contacts = [(item.name, name) for item in fish for name, rail_tree in rail_trees
            if tree(item).overlap(rail_tree)]
out_of_bounds = []
for item in fish:
    verts = vertices(item)
    if any(abs(vertex.x) >= .3925 or abs(vertex.y) >= .2825 for vertex in verts):
        out_of_bounds.append(item.name)
coverage = {}
for layer in (0, 1, 2):
    members = [o for o in fish if int(o['rack_layer']) == layer]
    coverage[layer] = {
        'x_min': round(min(o.location.x for o in members), 3),
        'x_max': round(max(o.location.x for o in members), 3),
        'y_min': round(min(o.location.y for o in members), 3),
        'y_max': round(max(o.location.y for o in members), 3),
    }
coverage_failures = [layer for layer, bounds in coverage.items()
                     if (bounds['x_min'] > -.16 or bounds['x_max'] < .16
                         or bounds['y_min'] > -.16 or bounds['y_max'] < .16)]
result = {
    'total_fish': len(fish),
    'layer_counts': dict(sorted(layer_counts.items())),
    'center_coverage_by_layer': coverage,
    'coverage_failures': coverage_failures,
    'source_texture_packed': True,
    'fish_rail_contacts': contacts,
    'fish_outside_rail_inner_edges': out_of_bounds,
    'visual_review_required': True,
}
path = Path(__file__).resolve().parents[1] / 'fishing' / 'review' / 'mackerel_r10_stock_audit.json'
path.write_text(json.dumps(result, indent=2), encoding='utf-8')
print('MACKEREL_R10_STOCK_AUDIT', json.dumps(result))
if layer_counts != {0: 8, 1: 8, 2: 10} or coverage_failures or contacts or out_of_bounds:
    raise SystemExit('Stock count, surface coverage, or tray clearance failed')
