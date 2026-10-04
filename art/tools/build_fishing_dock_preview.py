"""Basic removable timber-dock layout beside the source boat, for author review."""
import bpy, math
from pathlib import Path
from mathutils import Vector
O=Path(__file__).resolve().parents[2]/'art/fishing/review'
bpy.ops.wm.open_mainfile(filepath=str(O/'fishing_source_review.blend'))
wood=bpy.data.materials['Removable_Weathered_Floorboards']
def beam(name,loc,size):
 bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.dimensions=size;o.data.materials.append(wood);return o
for i in range(20):beam(f'Dock_Plank_{i:02d}',(2,-2.5+i*.2,.25),(1.8,.19,.12))
for x in (1.22,2.78):
 beam('Dock_Longitudinal_Support',(x,-.6,.10),(.15,4,.2))
 for y in (-2.4,-.6,1.2):
  bpy.ops.mesh.primitive_cylinder_add(vertices=12,radius=.1,depth=1.4,location=(x,y,-.28));bpy.context.object.name='Dock_Piling';bpy.context.object.data.materials.append(wood)
for i in range(8):beam('Shore_Gangway',(3+i*.2,-.6,.25),(.19,1.2,.12))
sand=bpy.data.materials.new('Review_Shore');sand.use_nodes=True;sand.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.18,.14,.09,1)
bpy.ops.mesh.primitive_cube_add(size=1,location=(6.7,0,-.55));bpy.context.object.name='Review_Shore_Only';bpy.context.object.dimensions=(4.7,15,1.4);bpy.context.object.data.materials.append(sand)
c=bpy.context.scene.camera;c.data.ortho_scale=12;c.location=(11,-13,10);c.rotation_euler=(Vector((2,0,2.2))-c.location).to_track_quat('-Z','Y').to_euler()
scene=bpy.context.scene;scene.cycles.samples=16;scene.render.filepath=str(O/'dock_layout.png');bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=str(O/'fishing_dock_review.blend'))
