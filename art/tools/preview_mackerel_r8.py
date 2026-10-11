"""Make heaped European-mackerel review art from Randibu's CC BY 4.0 pack.

Run headless with -- <mode> <archive>. Modes: carry, icon, stock. The carry mode
loads the R6 fisherman .blend and changes only the catch. The source archive is
kept outside git; only selected fish files are extracted to ignored review/.
"""
from pathlib import Path
import hashlib
import math
import os
import sys
import zipfile

import bpy
from mathutils import Vector


ROOT = Path(__file__).resolve().parents[1]
REVIEW = ROOT / 'fishing' / 'review'
EXPECTED_SHA256 = '86cfc02e17e4d3378ae1162b57034d7b8aafcb3ce5d8f24cced1da4ea75d2f2e'
FISH_DIR = 'Scomber_Scombrus/'
FBX_NAME = FISH_DIR + 'Scomber scrombus.fbx'
PNG_NAME = FISH_DIR + 'Scombre_scrombus_textura.png'


def source_files(archive):
    digest = hashlib.sha256(archive.read_bytes()).hexdigest()
    if digest != EXPECTED_SHA256:
        raise ValueError(f'Unexpected fish pack SHA-256: {digest}')
    dest = REVIEW / 'randibu_source'
    with zipfile.ZipFile(archive) as z:
        for name in (FBX_NAME, PNG_NAME):
            data = z.read(name)
            path = dest / name
            path.parent.mkdir(parents=True, exist_ok=True)
            if not path.exists() or hashlib.sha256(path.read_bytes()).digest() != hashlib.sha256(data).digest():
                path.write_bytes(data)
    return dest / FBX_NAME, dest / PNG_NAME


def load_fish(archive, color_value=.82):
    fbx, texture = source_files(archive)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(fbx))
    imported = set(bpy.data.objects) - before
    fish = next((o for o in imported if o.type == 'MESH' and 'Scomber' in o.name), None)
    if fish is None:
        raise RuntimeError('European mackerel mesh missing from FBX')
    mesh = fish.data.copy()
    mesh.name = 'Randibu_Scomber_scombrus_mesh'
    mesh.transform(fish.matrix_world)
    for material in mesh.materials:
        if material is None or not material.use_nodes:
            continue
        shader = material.node_tree.nodes.get('Principled BSDF')
        for node in material.node_tree.nodes:
            if node.type == 'TEX_IMAGE':
                node.image = bpy.data.images.load(str(texture), check_existing=True)
                if shader and any(link.to_node == shader and link.to_socket.name == 'Base Color'
                                  for link in material.node_tree.links if link.from_node == node):
                    correction = material.node_tree.nodes.new('ShaderNodeHueSaturation')
                    correction.name = 'Mackerel_sprite_color_depth'
                    correction.inputs['Saturation'].default_value = 1.08
                    correction.inputs['Value'].default_value = color_value
                    material.node_tree.links.new(node.outputs['Color'], correction.inputs['Color'])
                    material.node_tree.links.new(correction.outputs['Color'], shader.inputs['Base Color'])
    for obj in imported:
        bpy.data.objects.remove(obj, do_unlink=True)
    for image in bpy.data.images:
        if image.source == 'FILE' and image.users and not image.packed_file:
            image.pack()
    return mesh


def fish_copy(mesh, name, collection, parent=None, pos=(0, 0, 0),
              length=.2, azimuth=0, roll=math.pi/2):
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    obj.parent = parent
    obj.location = pos
    obj.rotation_euler = (0, roll, azimuth)
    obj.scale = (length / 4.552,)*3
    obj['source'] = 'Randibu European mackerel, CC BY 4.0'
    return obj


def look_at(camera, target):
    camera.rotation_euler = (Vector(target)-camera.location).to_track_quat('-Z', 'Y').to_euler()


def render(scene, path, resolution, samples=32, transparent=True):
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = samples
    scene.render.resolution_x, scene.render.resolution_y = resolution
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = transparent
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True, scene=scene.name)


def make_carry(mesh):
    scene = bpy.context.scene
    root = bpy.data.objects['Fisherman_Carry_Tub_Root']
    original = [o for o in root.children if o.name.startswith('Fish_Tub_Catch_')]
    assert len(original) >= 5, 'Expected R6 procedural catch'
    for obj in original:
        bpy.data.objects.remove(obj, do_unlink=True)
    # Three staggered rows under the original rim, away from the inner wall.
    x_positions = (-.135, 0.0, .135)
    y_positions = (-.060, .004, .068)
    count = 0
    for row, y in enumerate(y_positions):
        for col, x in enumerate(x_positions):
            if row != 1 and col != 1:
                continue  # shallow curved floor has no room in the four corners
            fish_copy(mesh, f'Randibu_Mackerel_Tub_{count:02d}', scene.collection,
                      parent=root, pos=(x, y + .035, .113 + .002 * (col % 2)),
                      length=.192 + .007 * ((row + col) % 2),
                      azimuth=-math.pi/2 + math.radians((row*5 + col*7) % 17 - 8),
                      roll=math.pi/2)
            count += 1
    # A staggered second and third layer make the catch visible at the game's
    # low isometric camera without changing the R6 basin or arm clearance.
    for row, y in enumerate((-.032, .038)):
        for col, x in enumerate((-.10, .015, .125)):
            fish_copy(mesh, f'Randibu_Mackerel_Tub_{count:02d}', scene.collection,
                      parent=root, pos=(x, y + .035, .136), length=.194,
                      azimuth=-math.pi/2 + math.radians((row*13 + col*5) - 10),
                      roll=math.pi/2)
            count += 1
    for col, x in enumerate((-.105, .012, .125)):
        fish_copy(mesh, f'Randibu_Mackerel_Tub_{count:02d}', scene.collection,
                  parent=root, pos=(x, .040, .159), length=.190,
                  azimuth=-math.pi/2 + math.radians(col*7 - 7),
                  roll=math.pi/2)
        count += 1
    # A loose, raised crown reads as a full catch from the low sprite camera.
    # Keep every centre near the bowl's middle so that its broad rim and the
    # fisherman's chest/forearms retain the R6 clearance.
    for col, (x, y) in enumerate(((-.105, -.020), (-.050, .045),
                                   (.008, -.010), (.067, .042), (.117, -.018))):
        fish_copy(mesh, f'Randibu_Mackerel_Tub_{count:02d}', scene.collection,
                  parent=root, pos=(x, y + .035, .180), length=.194,
                  azimuth=-math.pi/2 + math.radians((-22, 15, -7, 21, -15)[col]),
                  roll=math.pi/2)
        count += 1
    for col, (x, y) in enumerate(((-.075, .008), (-.018, -.012),
                                   (.050, .023), (.101, -.005))):
        fish_copy(mesh, f'Randibu_Mackerel_Tub_{count:02d}', scene.collection,
                  parent=root, pos=(x, y + .035, .202), length=.190,
                  azimuth=-math.pi/2 + math.radians((18, -18, 13, -10)[col]),
                  roll=math.pi/2)
        count += 1
    for col, x in enumerate((-.061, .012, .077)):
        fish_copy(mesh, f'Randibu_Mackerel_Tub_{count:02d}', scene.collection,
                  parent=root, pos=(x, .047, .223), length=.185,
                  azimuth=-math.pi/2 + math.radians((-13, 16, -8)[col]),
                  roll=math.pi/2)
        count += 1
    assert count == 26
    root['catch_source'] = 'Randibu European mackerel Scomber scombrus, CC BY 4.0'
    scene.frame_set(30)
    camera = scene.camera
    camera.data.ortho_scale = 2.5
    for name, location in (
        ('front', (0, -4, 1.9)),
        ('threequarter', (3.1, -4.1, 2.0)),
        ('topclose', (1.3, -2.0, 2.8)),
    ):
        camera.location = location
        look_at(camera, (0, -.1, 1.05))
        if name == 'topclose':
            camera.data.ortho_scale = 1.2
        render(scene, REVIEW / f'mackerel_r8_carry_{name}.png', (480, 480), 24, False)
        camera.data.ortho_scale = 2.5
    camera.location = (3.1, -4.1, 2.0)
    look_at(camera, (0, -.1, 1.05))
    if os.environ.get('MACKEREL_STILLS_ONLY') != '1':
        for frame in range(0, 60, 4):
            scene.frame_set(frame)
            render(scene, REVIEW / f'mackerel_r8_carry_{frame:02d}.png', (320, 320), 12, False)
    for image in bpy.data.images:
        if image.source == 'FILE' and image.users and not image.packed_file:
            image.pack()
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / 'fisherman_carry_r8_mackerel.blend'), compress=True)


def material(name, color, roughness=.85):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = (*color, 1.0)
    shader.inputs['Roughness'].default_value = roughness
    return mat


def box(name, scene, center, size, mat):
    sx, sy, sz = (v/2 for v in size)
    verts = [(center[0]+x*sx, center[1]+y*sy, center[2]+z*sz)
             for z in (-1,1) for y in (-1,1) for x in (-1,1)]
    faces = [(0,1,3,2), (4,6,7,5), (0,4,5,1),
             (2,3,7,6), (0,2,6,4), (1,5,7,3)]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(obj)
    return obj


def fresh_scene(name, dims, ortho, camera_position, camera_target):
    scene = bpy.data.scenes.new(name)
    bpy.context.window.scene = scene
    scene.render.engine = 'CYCLES'
    scene.render.resolution_x, scene.render.resolution_y = dims
    scene.world = bpy.data.worlds.new(name + '_world')
    scene.world.color = (.45, .45, .45)
    camera_data = bpy.data.cameras.new(name + '_camera')
    camera = bpy.data.objects.new(name + '_camera', camera_data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.location = camera_position
    camera.data.type = 'ORTHO'
    camera.data.ortho_scale = ortho
    look_at(camera, camera_target)
    for index, (pos, energy, size) in enumerate((
        ((-3,-4,5), 520, 4), ((3,2,4), 260, 3))):
        light_data = bpy.data.lights.new(name+f'_light_{index}', 'AREA')
        light_data.energy = energy
        light_data.shape = 'DISK'
        light_data.size = size
        light = bpy.data.objects.new(name+f'_light_{index}', light_data)
        scene.collection.objects.link(light)
        light.location = pos
        look_at(light, camera_target)
    return scene


def make_icon(mesh):
    scene = fresh_scene('MackerelMarketIcon', (48,32), 2.00,
                        (0,-3.5,2.4), (0,0,0))
    fish_copy(mesh, 'Market_European_Mackerel_near', scene.collection,
              pos=(0,-.27,.03), length=1.57,
              azimuth=-math.pi/2 + math.radians(25), roll=math.pi/2)
    fish_copy(mesh, 'Market_European_Mackerel_far', scene.collection,
              pos=(0,.27,0), length=1.57,
              azimuth=math.pi/2 + math.radians(25), roll=-math.pi/2)
    render(scene, REVIEW / 'mackerel_market_icon_48x32.png', (48,32), 96)
    render(scene, REVIEW / 'mackerel_market_icon_preview_384x256.png', (384,256), 96)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / 'mackerel_market_icon.blend'), compress=True)


def make_stock(mesh):
    scene = fresh_scene('MackerelGranaryStack', (64,32), 1.72,
                        (3.2,-4.8,3.1), (0,0,.12))
    pallet = material('Pallet warm weathered wood', (.34,.22,.11))
    pallet_dark = material('Pallet shadowed sides', (.23,.14,.075))
    crate = material('Fish crate old oak', (.33,.21,.115))
    salt = material('Brine and coarse-salt packing', (.35,.32,.26), 1.0)
    for y in (-.33,0,.33):
        box(f'Pallet runner {y}', scene, (0,y,.027), (.95,.11,.055), pallet_dark)
    for x in (-.39,-.195,0,.195,.39):
        box(f'Pallet slat {x}', scene, (x,0,.068), (.17,.80,.032), pallet)
    box('Salted fish tray floor', scene, (0,0,.105), (.81,.63,.038), crate)
    box('Brine and salt bed', scene, (0,0,.145), (.72,.54,.040), salt)
    for y in (-.31,.31):
        box(f'Tray long rail {y}', scene, (0,y,.155), (.86,.055,.070), crate)
    for x in (-.42,.42):
        box(f'Tray end rail {x}', scene, (x,0,.155), (.055,.64,.070), crate)
    fish_objects = []
    for row, y in enumerate((-.175,0,.175)):
        for col, x in enumerate((-.18,.18)):
            fish_objects.append(fish_copy(
                mesh, f'Granary_European_Mackerel_{row}_{col}',
                scene.collection, pos=(x,y,.182), length=.37,
                azimuth=-math.pi/2 + math.radians((row+col)*6 - 8),
                roll=math.pi/2))
    # The low/mid/full sequence builds the same loose heap in place.  Keep the
    # outline of the salted tray and leave its salt visible at the four edges.
    for index, (x, y) in enumerate(((-.19,-.09), (0,.09), (.18,-.07),
                                   (-.09,.02), (.115,.12))):
        fish_objects.append(fish_copy(
            mesh, f'Granary_European_Mackerel_Middle_{index}', scene.collection,
            pos=(x,y,.210), length=.36,
            azimuth=-math.pi/2 + math.radians((-18,12,20,-8,15)[index]),
            roll=math.pi/2))
    for index, (x, y) in enumerate(((-.15,.015), (-.035,-.065),
                                   (.087,.052), (.17,-.015))):
        fish_objects.append(fish_copy(
            mesh, f'Granary_European_Mackerel_Upper_{index}', scene.collection,
            pos=(x,y,.237), length=.34,
            azimuth=-math.pi/2 + math.radians((16,-14,19,-12)[index]),
            roll=math.pi/2))
    for index, (x, y) in enumerate(((-.095,.025), (.02,-.04), (.105,.045))):
        fish_objects.append(fish_copy(
            mesh, f'Granary_European_Mackerel_Crown_{index}', scene.collection,
            pos=(x,y,.261), length=.32,
            azimuth=-math.pi/2 + math.radians((-16,18,-9)[index]),
            roll=math.pi/2))
    assert len(fish_objects) == 18
    for level, count in (('low', 5), ('mid', 11)):
        for index, item in enumerate(fish_objects):
            item.hide_render = index >= count
        render(scene, REVIEW / f'mackerel_r8_granary_stack_{level}_64x32.png',
               (64,32), 96)
    for item in fish_objects:
        item.hide_render = False
    render(scene, REVIEW / 'mackerel_r8_granary_stack_64x32.png', (64,32), 96)
    render(scene, REVIEW / 'mackerel_r8_granary_stack_preview_512x256.png', (512,256), 96)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / 'mackerel_r8_granary_stack.blend'), compress=True)


def main():
    args = sys.argv[sys.argv.index('--')+1:]
    if len(args) != 2 or args[0] not in ('carry','icon','stock'):
        raise SystemExit('Usage: -- carry|icon|stock <FIshes_Itchio_2026.zip>')
    REVIEW.mkdir(parents=True, exist_ok=True)
    mesh = load_fish(Path(args[1]).resolve(), .70 if args[0] == 'stock' else .82)
    {'carry': make_carry, 'icon': make_icon, 'stock': make_stock}[args[0]](mesh)
    print('MACKEREL_R8', args[0], len(mesh.vertices), len(mesh.polygons))


if __name__ == '__main__':
    main()
