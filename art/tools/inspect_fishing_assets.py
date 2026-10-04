"""Read-only source inventory and draft preview. Run with headless Blender."""
import bpy, json, sys
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'art' / 'fishing' / 'review'
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.fbx(filepath=str(ROOT / 'art/fishing/assets/iolla/source/Iolla.fbx'))
report = []
for o in bpy.context.scene.objects:
    if o.type != 'MESH': continue
    points = [o.matrix_world @ Vector(v) for v in o.bound_box]
    report.append(dict(name=o.name, vertices=len(o.data.vertices), faces=len(o.data.polygons),
        location=list(o.location), rotation=list(o.rotation_euler), scale=list(o.scale),
        bounds=[[min(p[i] for p in points), max(p[i] for p in points)] for i in range(3)],
        materials=[m.name if m else '' for m in o.data.materials]))
(OUT/'source_inventory.json').write_text(json.dumps(report,indent=2))
print('FISHING_INVENTORY', json.dumps(report))
