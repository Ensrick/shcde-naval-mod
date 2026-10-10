"""Fit a shallow wooden fish tub to the grounded CC0 fisherman carry action.

Run headlessly with art/fishing/review/fisherman_carry_r2_grounded.blend open.
The rig/outfit/action are preserved. The tub is an editable, unapproved prop.
"""
from pathlib import Path
import math
import os
import bpy
from mathutils import Matrix, Vector

REVIEW = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
scene = bpy.context.scene
rig = bpy.data.objects['Fisherman_CC0_Rig']
assert scene.frame_start == 0 and scene.frame_end == 60
assert bpy.data.objects.get('Fisherman_Carry_Tub_Root') is None


def mat(name, color, metallic=0.0, roughness=0.85):
    out = bpy.data.materials.new(name)
    out.use_nodes = True
    bsdf = out.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = (*color, 1)
    bsdf.inputs['Metallic'].default_value = metallic
    bsdf.inputs['Roughness'].default_value = roughness
    return out


woods = [mat(f'Fish_Tub_Wood_{i}', col) for i, col in enumerate((
    (0.33, 0.20, 0.10), (0.38, 0.24, 0.12), (0.29, 0.17, 0.08),
    (0.35, 0.22, 0.11), (0.41, 0.26, 0.13)))]
inner_wood = mat('Fish_Tub_Interior_Wood', (0.25, 0.15, 0.075))
edge_wood = mat('Fish_Tub_Weathered_Rim', (0.42, 0.28, 0.14))
iron = mat('Fish_Tub_Dark_Iron_Bands', (0.10, 0.105, 0.10), .72, .46)
fish_silver = mat('Fish_Tub_Fish_Silver', (0.49, 0.59, 0.58), .30, .43)
fish_back = mat('Fish_Tub_Fish_Blue_Back', (0.21, 0.32, 0.34), .17, .53)
fish_fin = mat('Fish_Tub_Fish_Fins', (0.24, 0.33, 0.33), .12, .56)
fish_eye = mat('Fish_Tub_Fish_Eye', (0.025, 0.03, 0.025), .05, .28)

root = bpy.data.objects.new('Fisherman_Carry_Tub_Root', None)
bpy.context.collection.objects.link(root)
root.parent = rig


def mesh_obj(name, verts, faces, material):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.parent = root
    mesh.materials.append(material)
    return obj


def tube(name, coords, radius, material, closed=False):
    curve = bpy.data.curves.new(name, 'CURVE')
    curve.dimensions = '3D'
    curve.bevel_depth = radius
    curve.bevel_resolution = 2
    spline = curve.splines.new('POLY')
    spline.points.add(len(coords)-1)
    for point, co in zip(spline.points, coords):
        point.co = (*co, 1)
    spline.use_cyclic_u = closed
    obj = bpy.data.objects.new(name, curve)
    bpy.context.collection.objects.link(obj)
    obj.parent = root
    curve.materials.append(material)
    return obj


# The oval tub is 46 cm wide and 32 cm front-to-back at its lip, but only
# 12 cm deep. Its center is forward of the supporting palms by 12 cm.
CENTER_Y = float(os.environ.get('FISHERMAN_TUB_CENTER_Y', '-0.12'))
Z_BOTTOM, Z_RIM = 0.080, 0.200
N = 32
levels = [
    (Z_BOTTOM, .165, .108), (.098, .173, .112),
    (.158, .211, .139), (Z_RIM, .232, .158),
    (Z_RIM, .216, .142), (.095, .151, .095),
]
verts = []
for z, rx, ry in levels:
    for i in range(N):
        a = math.tau*i/N
        verts.append((rx*math.cos(a), CENTER_Y + ry*math.sin(a), z))
faces = []
for layer in range(len(levels)-1):
    for i in range(N):
        j = (i+1) % N
        faces.append((layer*N+i, layer*N+j, (layer+1)*N+j, (layer+1)*N+i))
faces.append(tuple(range((len(levels)-1)*N, len(levels)*N)))
shell = mesh_obj('Fish_Tub_Open_Wooden_Shell', verts, faces, inner_wood)
for color in woods:
    shell.data.materials.append(color)
for polygon in shell.data.polygons[:N*3]:
    polygon.material_index = 1 + ((polygon.index % N)//3) % len(woods)

# Narrow vertical joints give the shape readable wood staves. They follow
# the actual frustum rather than floating bands projected onto it.
for i in range(0, N, 3):
    a = math.tau*i/N
    tube(f'Fish_Tub_Stave_Seam_{i:02d}', [
        (rx*math.cos(a)*1.005, CENTER_Y + ry*math.sin(a)*1.005, z)
        for z, rx, ry in levels[:4]], .0017, woods[2])

for z, rx, ry, radius, material, name in (
    (Z_RIM, .232, .158, .009, edge_wood, 'Fish_Tub_Thick_Oval_Lip'),
    (.121, .187, .122, .0055, iron, 'Fish_Tub_Lower_Iron_Hoop'),
    (.171, .217, .143, .0055, iron, 'Fish_Tub_Upper_Iron_Hoop'),
):
    tube(name, [(rx*math.cos(math.tau*i/64),
                 CENTER_Y + ry*math.sin(math.tau*i/64), z)
                for i in range(64)], radius, material, True)

# Narrow cylindrical handles pass through the cupped-hand opening without
# cutting the fingers. Their iron brackets meet the tub outside the side wall.
for side in (-1, 1):
    tube(f'Fish_Tub_Carry_Handle_{"L" if side > 0 else "R"}',
         [(side*.24,CENTER_Y-.015,.09),(side*.24,.055,.09)],
         .009, edge_wood)
    tube(f'Fish_Tub_Handle_Iron_Bracket_{"L" if side > 0 else "R"}',
         [(side*.181,CENTER_Y,.12), (side*.216,CENTER_Y,.103),
          (side*.24,CENTER_Y,.09)], .006, iron)


def fish(name, xy, angle, length, color_offset=0):
    # A low-poly spindle, forked tail, dorsal fin and two eyes. All stay below
    # the tub lip, where they read as a real catch at the sprite scale.
    body = bpy.data.meshes.new(name)
    ring_x = [-.50, -.37, -.16, .10, .33, .48]
    radii = [.08, .66, 1.0, .84, .48, .12]
    rings = 8
    v = []
    for frac, radius in zip(ring_x, radii):
        for j in range(rings):
            a = math.tau*j/rings
            v.append((frac*length, .022*radius*math.cos(a),
                      .014*radius*math.sin(a)))
    f = []
    for k in range(len(ring_x)-1):
        for j in range(rings):
            f.append((k*rings+j, k*rings+(j+1)%rings,
                      (k+1)*rings+(j+1)%rings, (k+1)*rings+j))
    body.from_pydata(v, [], f)
    body.update()
    obj = bpy.data.objects.new(name, body)
    bpy.context.collection.objects.link(obj)
    obj.parent = root
    obj.location = (xy[0], CENTER_Y+xy[1], .165 + color_offset)
    obj.rotation_euler.z = angle
    body.materials.append(fish_silver)
    body.materials.append(fish_back)
    for p in body.polygons:
        if p.center.z > 0.002:
            p.material_index = 1
    body_uv = [(length*.46,0,0), (length*.69,-.027,0),
               (length*.58,0,0), (length*.69,.027,0)]
    tail = mesh_obj(name+'_Forked_Tail', body_uv, [(0,1,2),(0,2,3)], fish_fin)
    tail.location, tail.rotation_euler.z = obj.location, angle
    fin = mesh_obj(name+'_Dorsal_Fin',
                   [(-.006,0,.010),(.020,0,.009),(.008,0,.034)],
                   [(0,1,2)], fish_fin)
    fin.location, fin.rotation_euler.z = obj.location, angle
    for side in (-1,1):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=8, ring_count=4, radius=1)
        eye = bpy.context.object
        eye.name = name+f'_Eye_{side}'
        eye.parent = root
        eye.location = obj.location + Vector((-.34*length,
                                             side*.014, .004)) @ Matrix.Rotation(angle, 3, 'Z')
        eye.rotation_euler.z = angle
        eye.scale = (.0025,.0025,.0025)
        eye.data.materials.append(fish_eye)


for i, (xy, a, length, dz) in enumerate((
    ((-.080,-.042), .43, .145, .004),
    ((.025,-.045), -.25, .150, .002),
    ((-.014,.025), 1.10, .134, .014),
    ((.055,.000), .63, .125, .009),
    ((-.105,.035), -.72, .116, .007),
)):
    fish(f'Fish_Tub_Catch_{i+1:02d}', xy, a, length, dz)


# A parent-relative rigid frame follows both palms. The ~3% width variation
# of the two-hand donor is absorbed along X to hold each ear over its hand;
# the source hands and outfit never change.
back_world = Vector((0, 1, 0))
back_local = rig.matrix_world.to_3x3().inverted() @ back_world
widths = []
for frame in range(61):
    scene.frame_set(frame)
    left = rig.pose.bones['hand_l'].tail.copy()
    right = rig.pose.bones['hand_r'].tail.copy()
    across = (left-right).normalized()
    back = (back_local - across*back_local.dot(across)).normalized()
    up = across.cross(back).normalized()
    back = up.cross(across).normalized()
    rot = Matrix(((across.x, back.x, up.x),
                  (across.y, back.y, up.y),
                  (across.z, back.z, up.z))).to_quaternion()
    root.location = (left+right)*.5
    root.rotation_mode = 'QUATERNION'
    root.rotation_quaternion = rot
    span = (left-right).length
    root.scale = (span/.44, 1, 1)
    widths.append(span)
    for path in ('location', 'rotation_quaternion', 'scale'):
        root.keyframe_insert(data_path=path, frame=frame)
print('TUB_HAND_SPAN_M', round(min(widths),4), round(max(widths),4))

# Evaluate the real skinned hand vertices, not just wrist-bone origins.
arms = bpy.data.objects['Male_Peasant_Arms']
selected = {}
for side in ('l','r'):
    groups = {g.index for g in arms.vertex_groups
              if g.name.endswith('_'+side) and
              (g.name.startswith('hand_') or g.name.startswith(('thumb_', 'index_', 'middle_', 'ring_', 'pinky_')))}
    selected[side] = [v.index for v in arms.data.vertices
                      if any(g.group in groups and g.weight >= .4 for g in v.groups)]
    assert selected[side], side
depsgraph = bpy.context.evaluated_depsgraph_get()
wall_hits = []
handle_clearances = []
for frame in range(61):
    scene.frame_set(frame)
    depsgraph.update()
    eva = arms.evaluated_get(depsgraph)
    mesh = eva.to_mesh()
    to_tub = root.matrix_world.inverted() @ eva.matrix_world
    wall_count = 0
    nearest_handle = float('inf')
    for ids in selected.values():
        for i in ids:
            p = to_tub @ mesh.vertices[i].co
            if .08 <= p.z <= .21:
                t = min(1,max(0,(p.z-.08)/.12))
                rx, ry = .165+.067*t, .108+.050*t
                radial = math.sqrt((p.x/rx)**2 + ((p.y-CENTER_Y)/ry)**2)
                if .92 <= radial <= 1.06:
                    wall_count += 1
            if CENTER_Y-.015 <= p.y <= .055:
                distance_to_axis = math.hypot(abs(p.x)-.24, p.z-.09)
                nearest_handle = min(nearest_handle, distance_to_axis-.009)
    eva.to_mesh_clear()
    wall_hits.append(wall_count)
    handle_clearances.append(nearest_handle)
print('TUB_HAND_WALL_PROXY_MAX_VERTICES', max(wall_hits),
      'FRAMES', [i for i,n in enumerate(wall_hits) if n>0][:20])
print('TUB_HANDLE_MIN_MESH_CLEARANCE_M', round(min(handle_clearances), 4),
      'MAX_NEAREST_M', round(max(handle_clearances), 4))

scene.cycles.samples = 10
scene.render.resolution_percentage = 65
camera = scene.camera
camera.data.ortho_scale = 2.5
camera.location = (3.1, -4.1, 2.0)
camera.rotation_euler = (Vector((0,0,1.05))-camera.location).to_track_quat('-Z','Y').to_euler()
if os.environ.get('FISHERMAN_TUB_SKIP_RENDER') != '1':
    for frame in range(0, 60, 4):
        scene.frame_set(frame)
        scene.render.filepath = str(REVIEW/f'carry_r3_tub_{frame:02d}.png')
        bpy.ops.render.render(write_still=True)
    for name, location in (
        ('front', (0, -4, 1.9)),
        ('side', (4, -.6, 1.9)),
        ('rear', (0, 4, 1.9)),
    ):
        scene.frame_set(30)
        camera.location = location
        camera.rotation_euler = (Vector((0,-.1,1.05))-camera.location).to_track_quat('-Z','Y').to_euler()
        scene.render.filepath = str(REVIEW/f'carry_r3_tub_{name}_30.png')
        bpy.ops.render.render(write_still=True)
    camera.location = (3.1, -4.1, 2.0)
    camera.rotation_euler = (Vector((0,0,1.05))-camera.location).to_track_quat('-Z','Y').to_euler()

for image in bpy.data.images:
    if image.source == 'FILE' and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW/'fisherman_carry_r3_tub.blend'), compress=True)
