"""Separate source-preserving Iolla + Quaternius fisherman assembly, headless."""
import bpy, json, math
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[2]/'art/fishing'
A=R/'assets'; O=R/'review'; O.mkdir(parents=True,exist_ok=True)
(O/'CREDITS.md').write_text((R/'SOURCES.md').read_text(encoding='utf-8'),encoding='utf-8')
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.fbx(filepath=str(A/'iolla/source/Iolla.fbx'))
boat=next(o for o in bpy.context.scene.objects if o.type=='MESH')
boat.name='Iolla_Hull_Rigging_Sail_Source'
bpy.context.view_layer.objects.active=boat;boat.select_set(True)
bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
boat.scale=(28,28,28);boat.rotation_euler[2]=math.pi/2;boat.location=(0,-.28,.28)
m=boat.data.materials[0]; m.use_nodes=True
n=m.node_tree.nodes; n.clear(); bs=n.new('ShaderNodeBsdfPrincipled');out=n.new('ShaderNodeOutputMaterial');m.node_tree.links.new(bs.outputs['BSDF'],out.inputs['Surface'])
for f,sock,space in [('lambert1_Base_color.png','Base Color','sRGB'),('lambert1_Roughness.png','Roughness','Non-Color'),('lambert1_Metallic.png','Metallic','Non-Color')]:
 t=n.new('ShaderNodeTexImage');t.image=bpy.data.images.load(str(A/'iolla/textures'/f));t.image.colorspace_settings.name=space;m.node_tree.links.new(t.outputs['Color'],bs.inputs[sock])
t=n.new('ShaderNodeTexImage');t.image=bpy.data.images.load(str(A/'iolla/textures/lambert1_Normal_OpenGL.png'));t.image.colorspace_settings.name='Non-Color';normal=n.new('ShaderNodeNormalMap');m.node_tree.links.new(t.outputs['Color'],normal.inputs['Color']);m.node_tree.links.new(normal.outputs['Normal'],bs.inputs['Normal'])
before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=str(A/'quaternius/Male_Peasant.gltf'));person=[o for o in bpy.data.objects if o not in before];rig=next(o for o in person if o.type=='ARMATURE');rig.name='Fisherman_CC0_Rig'
before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=str(A/'quaternius/UAL1_Standard.glb'));donor=[o for o in bpy.data.objects if o not in before];dr=next(o for o in donor if o.type=='ARMATURE')
errors={b.name:max(abs(b.matrix_local[i][j]-dr.data.bones[b.name].matrix_local[i][j]) for i in range(4) for j in range(4)) for b in rig.data.bones if b.name in dr.data.bones}
(O/'rig_comparison.json').write_text(json.dumps({'common_bones':len(errors),'max_matrix_difference':max(errors.values()),'per_bone':errors},indent=2))
print('RIG_MATCH',len(errors),max(errors.values()))
actions={a.name:a for a in bpy.data.actions};print('ACTIONS',list(actions))
# The outfit has different rest proportions. Transfer the full donor pose in
# rest-relative world rotations, retaining target segment lengths and hierarchy.
dr.animation_data.action=next(a for a in bpy.data.actions if a.name.startswith('Idle_Loop'))
bpy.context.scene.frame_set(15);bpy.context.view_layer.update()
for pb in sorted(rig.pose.bones,key=lambda b:len(b.parent_recursive)):
 src=dr.pose.bones.get(pb.name)
 if src is None: continue
 q=src.matrix.to_quaternion() @ src.bone.matrix_local.to_quaternion().inverted() @ pb.bone.matrix_local.to_quaternion()
 if pb.parent:
  local=pb.parent.bone.matrix_local.inverted() @ pb.bone.matrix_local
  pos=pb.parent.matrix @ local.translation
 else: pos=pb.bone.head_local.copy()
 matrix=q.to_matrix().to_4x4();matrix.translation=pos;pb.matrix=matrix
 bpy.context.view_layer.update()
for o in donor:bpy.data.objects.remove(o,do_unlink=True)
rig.animation_data_clear()
# The outfit intentionally omits its head. Keep the human-authored base head,
# eyebrows and eyes, including all original topology and skin weights.
before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=str(A/'quaternius/Superhero_Male_FullBody.gltf'))
base=[o for o in bpy.data.objects if o not in before];base_rig=next(o for o in base if o.type=='ARMATURE')
import bmesh
for obj in base:
 if obj.type!='MESH':continue
 if obj.name.startswith('SuperHero_Male'):
  head_groups={v.index for v in obj.vertex_groups if v.name in ('Head','neck_01')}
  retain={v.index for v in obj.data.vertices if sum(g.weight for g in v.groups if g.group in head_groups)>.5}
  bm=bmesh.new();bm.from_mesh(obj.data);bm.verts.ensure_lookup_table()
  bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.index not in retain],context='VERTS');bm.to_mesh(obj.data);bm.free()
  skin=bpy.data.materials.new('Fisherman_Skin');skin.use_nodes=True;skin.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.42,.235,.145,1);skin.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=.68
  obj.data.materials.clear();obj.data.materials.append(skin)
 else:
  detail=bpy.data.materials.new('Fisherman_'+obj.name);detail.use_nodes=True;detail.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.035,.025,.015,1)
  obj.data.materials.clear();obj.data.materials.append(detail)
 for mod in obj.modifiers:
  if mod.type=='ARMATURE':mod.object=rig
 obj.parent=rig;obj.matrix_parent_inverse.identity()
bpy.data.objects.remove(base_rig,do_unlink=True)
# Review fitting: a standing helmsman in the open working well. This is a
# source idle still, not a claimed sailing/rowing animation.
rig.location=(0,-1.65,.20);rig.rotation_euler[2]=math.pi
scene=bpy.context.scene;scene.frame_set(15)
def mat(name,color,rough=.8):
 m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);m.use_nodes=True;p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*color,1);p.inputs['Roughness'].default_value=rough;return m
# The downloaded hull has no watertight interior floor at this waterline. Add
# separate removable timber floorboards rather than showing water through it.
wood=mat('Removable_Weathered_Floorboards',(.045,.04,.035))
wn=wood.node_tree.nodes;wl=wood.node_tree.links;coord=wn.new('ShaderNodeTexCoord');stretch=wn.new('ShaderNodeVectorMath');stretch.operation='MULTIPLY';stretch.inputs[1].default_value=(2,95,5);wl.new(coord.outputs['Generated'],stretch.inputs[0]);grain=wn.new('ShaderNodeTexNoise');grain.inputs['Scale'].default_value=3;wl.new(stretch.outputs['Vector'],grain.inputs['Vector']);ramp=wn.new('ShaderNodeValToRGB');ramp.color_ramp.elements[0].color=(.018,.015,.012,1);ramp.color_ramp.elements[1].color=(.075,.065,.05,1);wl.new(grain.outputs['Fac'],ramp.inputs[0]);wl.new(ramp.outputs['Color'],wn['Principled BSDF'].inputs['Base Color'])
bpy.context.view_layer.update();boat.data.calc_loop_triangles()
# Intersect actual hull triangles at floor height. Every board stays within the
# downloaded hull, including the sharply tapered bow (an ellipse was too wide).
segments=[]
for tri in boat.data.loop_triangles:
 verts=[boat.matrix_world@boat.data.vertices[i].co for i in tri.vertices];points=[]
 for a,b in zip(verts,verts[1:]+verts[:1]):
  if (a.z-.16)*(b.z-.16)<0:points.append(a+(b-a)*((.16-a.z)/(b.z-a.z)))
 if len(points)==2:segments.append(points)
for i in range(26):
 y=-2.5+i*.2;xs=[]
 for a,b in segments:
  if (a.y-y)*(b.y-y)<0:xs.append(a.x+(b.x-a.x)*((y-a.y)/(b.y-a.y)))
 if len(xs)<2:continue
 lo,hi=min(xs)+.06,max(xs)-.06
 if hi<=lo:continue
 bpy.ops.mesh.primitive_cube_add(size=1,location=((lo+hi)/2,y,.16));o=bpy.context.object;o.name=f'Added_Floorboard_{i:02d}';o.dimensions=(hi-lo,.18,.05);o.data.materials.append(wood)
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.02));bpy.context.object.name='Preview_Water';bpy.context.object.data.materials.append(mat('Water',(0.09,.20,.25),.3))
world=bpy.data.worlds.new('FishingPreviewWorld');world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.35,.4,.45,1);world.node_tree.nodes['Background'].inputs[1].default_value=.6;scene.world=world
for name,loc,power,size in [('Key',(-5,-6,9),1800,5),('Fill',(5,-1,6),1100,5)]:
 d=bpy.data.lights.new(name,'AREA');d.energy=power;d.shape='DISK';d.size=size;o=bpy.data.objects.new(name,d);scene.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector((0,0,2))-o.location).to_track_quat('-Z','Y').to_euler()
d=bpy.data.cameras.new('ReviewCamera');c=bpy.data.objects.new('ReviewCamera',d);scene.collection.objects.link(c);scene.camera=c;d.type='ORTHO';d.ortho_scale=10
scene.render.engine='CYCLES';scene.cycles.samples=16;scene.cycles.use_denoising=True;scene.render.threads_mode='FIXED';scene.render.threads=2;scene.render.resolution_x=1100;scene.render.resolution_y=900;scene.render.resolution_percentage=100;scene.view_settings.view_transform='AgX'
for label,loc in [('boat_source',(10,-12,9)),('boat_side',(13,0,6)),('crew_fit',(7,-9,7))]:
 if label=='crew_fit':d.ortho_scale=5.2
 target=(0,-1,1.3) if label=='crew_fit' else (.2,0,2.7)
 c.location=loc;c.rotation_euler=(Vector(target)-c.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(O/(label+'.png'));bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=str(O/'fishing_source_review.blend'))
