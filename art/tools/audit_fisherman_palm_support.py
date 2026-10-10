"""Reject a carry tub that does not actually sit over both posed palms.

Run headlessly with a fisherman carry .blend open. The old collision audit
could pass a narrow, bottomless tub; this checks the exterior bottom face,
horizontal palm coverage and the gap above the palm's upper surface.
"""
from pathlib import Path
import json
import bpy

scene = bpy.context.scene
arms = bpy.data.objects['Male_Peasant_Arms']
shell = bpy.data.objects['Fish_Tub_Open_Wooden_Shell']
root = bpy.data.objects['Fisherman_Carry_Tub_Root']
review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
bottom_vertices = set(range(32))
has_bottom_cap = any(set(poly.vertices) == bottom_vertices
                     for poly in shell.data.polygons)
center_y = float(root.get('vessel_center_y_local', -.12))
base = [shell.data.vertices[i].co for i in range(32)]
radius_x = max(abs(p.x) for p in base)
radius_y = max(abs(p.y-center_y) for p in base)
base_z = sum(p.z for p in base) / len(base)
selectors = {}
for side in ('l', 'r'):
    hand_group = arms.vertex_groups.get(f'hand_{side}')
    if hand_group is None:
        raise RuntimeError(f'Missing hand_{side} vertex group')
    selectors[side] = [v.index for v in arms.data.vertices
                       if any(w.group == hand_group.index and w.weight >= .45
                              for w in v.groups)]
    if not selectors[side]:
        raise RuntimeError(f'Empty hand_{side} palm selection')

samples = []
for frame in range(61):
    scene.frame_set(frame)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    depsgraph.update()
    obj = arms.evaluated_get(depsgraph)
    mesh = obj.to_mesh()
    to_root = root.matrix_world.inverted() @ obj.matrix_world
    row = {'frame':frame}
    for side, ids in selectors.items():
        points = [to_root @ mesh.vertices[i].co for i in ids]
        beneath = [p for p in points
                   if (p.x/radius_x)**2 + ((p.y-center_y)/radius_y)**2 <= 1]
        coverage = len(beneath) / len(points)
        gap = base_z - max((p.z for p in beneath), default=-999)
        row[side] = {'palm_vertices':len(points),
                     'fraction_under_bottom':round(coverage,4),
                     'bottom_to_upper_palm_gap_m':round(gap,4)}
    obj.to_mesh_clear()
    samples.append(row)

report = {
    'scene':str(bpy.data.filepath),
    'frames':61,
    'has_exterior_bottom_cap':has_bottom_cap,
    'base_radius_x_m':round(radius_x,4),
    'base_radius_y_m':round(radius_y,4),
    'base_z_root_m':round(base_z,4),
    'min_palm_coverage':{
        side:round(min(row[side]['fraction_under_bottom'] for row in samples),4)
        for side in ('l','r')},
    'bottom_to_upper_palm_gap_range_m':{
        side:[round(min(row[side]['bottom_to_upper_palm_gap_m'] for row in samples),4),
              round(max(row[side]['bottom_to_upper_palm_gap_m'] for row in samples),4)]
        for side in ('l','r')},
    'selected_frames':[samples[i] for i in (0,12,24,30,44,56)],
}
name = Path(bpy.data.filepath).stem
path = review / f'{name}_palm_support.json'
path.write_text(json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
if (not has_bottom_cap or
    any(report['min_palm_coverage'][s] < .30 for s in ('l','r')) or
    any(report['bottom_to_upper_palm_gap_range_m'][s][0] < 0 or
        report['bottom_to_upper_palm_gap_range_m'][s][1] > .012
        for s in ('l','r'))):
    raise RuntimeError('Tub bottom does not support both posed palms')
