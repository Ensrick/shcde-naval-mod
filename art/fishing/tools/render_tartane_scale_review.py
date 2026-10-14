"""Render the supplied Tartane with five 1.7018 m crew gauges, headlessly.

Run: blender -b tartaneV2.blend --python render_tartane_scale_review.py -- output.png [scale] [deck] [fisherman]
The source blend is never saved. Gauges are review aids, not new game art.
"""

import sys
from pathlib import Path

import bpy
from mathutils import Vector


CREW_HEIGHT = 1.7018
CREW_POSITIONS = [(-6.0, -1.45), (-4.0, 1.35), (-2.0, -1.45), (3.25, 1.4), (6.2, -1.3)]


def material(name, color, image_name=None, roughness=0.8):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    nodes.clear()
    output = nodes.new("ShaderNodeOutputMaterial")
    principled = nodes.new("ShaderNodeBsdfPrincipled")
    principled.inputs["Base Color"].default_value = (*color, 1)
    principled.inputs["Roughness"].default_value = roughness
    mat.node_tree.links.new(principled.outputs["BSDF"], output.inputs["Surface"])
    if image_name and image_name in bpy.data.images:
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images[image_name]
        mat.node_tree.links.new(tex.outputs["Color"], principled.inputs["Base Color"])
    return mat


def add_body(name, xy, floor_z, color):
    mat = material(name + "_cloth", color)
    skin = material(name + "_skin", (0.57, 0.39, 0.25))

    def sphere(label, xyz, scale, shade):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, location=xyz)
        obj = bpy.context.object
        obj.name = name + "_" + label
        obj.scale = scale
        obj.data.materials.append(shade)

    x, y = xy
    sphere("torso", (x, y, floor_z + 1.14), (0.25, 0.18, 0.42), mat)
    sphere("head", (x, y, floor_z + 1.55), (0.16, 0.16, 0.16), skin)
    for side in (-1, 1):
        sphere("leg", (x, y + side * 0.12, floor_z + 0.42), (0.095, 0.095, 0.43), mat)
        sphere("arm", (x, y + side * 0.29, floor_z + 1.13), (0.08, 0.08, 0.38), mat)
    return floor_z + CREW_HEIGHT


def deck_height(x, y):
    deck = bpy.data.objects["pont"]
    inv = deck.matrix_world.inverted()
    origin = inv @ Vector((x, y, 6.0))
    direction = (inv.to_3x3() @ Vector((0, 0, -1))).normalized()
    hit, position, _, _ = deck.ray_cast(origin, direction)
    return (deck.matrix_world @ position).z if hit else 0.75


def add_existing_fisherman(xy, floor_z):
    source = Path(__file__).resolve().parent.parent / "review" / "fisherman_heavy_wear_r12_standing.blend"
    with bpy.data.libraries.load(str(source), link=False) as (available, loaded):
        loaded.objects = [
            name
            for name in available.objects
            if name == "Fisherman_CC0_Rig" or name.startswith((
                "Male_Peasant_", "Fisherman_", "SuperHero_Male", "Eyes", "Eyebrows"
            ))
        ]
    for obj in loaded.objects:
        if obj is not None:
            bpy.context.scene.collection.objects.link(obj)
    rig = bpy.data.objects["Fisherman_CC0_Rig"]
    rig.location = (xy[0], xy[1], floor_z)
    rig.scale *= CREW_HEIGHT / 1.827
    return rig


def main():
    args = sys.argv[sys.argv.index("--") + 1 :]
    out_path = Path(args[0])
    boat_scale = float(args[1]) if len(args) > 1 else 1.0
    deck_view = len(args) > 2 and args[2] == "deck"
    actual_fisherman = len(args) > 3 and args[3] == "fisherman"
    out_path.parent.mkdir(parents=True, exist_ok=True)
    for obj in list(bpy.data.objects):
        if obj.parent is None and obj.type in {"MESH", "EMPTY"} and obj.name != "mer":
            obj.scale *= boat_scale
    if "mer" in bpy.data.objects:
        bpy.data.objects["mer"].hide_render = True
    if "Text.001" in bpy.data.objects:
        bpy.data.objects["Text.001"].hide_render = True
    if deck_view:
        for name in ("grandVoile", "foc"):
            if name in bpy.data.objects:
                bpy.data.objects[name].hide_render = True
    texture_map = {
        "boisCoque": "060noyerus.jpg",
        "boisClair": "034hemlock.jpg",
        "boisFonce": "068paldao.jpg",
        "pont": "pont.jpg",
        "voile": "voile.jpg",
        "bandederis": "bandeDeRis.jpg",
        "cordage": "cordage.jpg",
    }
    color_map = {
        "boisCoque": (0.32, 0.20, 0.11),
        "boisClair": (0.46, 0.32, 0.19),
        "boisFonce": (0.23, 0.13, 0.075),
        "pont": (0.47, 0.35, 0.22),
        "voile": (0.74, 0.68, 0.54),
        "bandederis": (0.7, 0.63, 0.5),
        "cordage": (0.43, 0.33, 0.20),
        "gond": (0.22, 0.22, 0.21),
    }
    for old in list(bpy.data.materials):
        color = color_map.get(old.name, (0.35, 0.28, 0.19))
        material(old.name, color, texture_map.get(old.name))
    for i, base_xy in enumerate(CREW_POSITIONS, 1):
        xy = tuple(axis * boat_scale for axis in base_xy)
        floor_z = deck_height(*xy)
        print(f"crew {i}: xy={xy} feet={floor_z:.3f} top={floor_z + CREW_HEIGHT:.3f}")
        if i == 1 and actual_fisherman:
            add_existing_fisherman(xy, floor_z)
        else:
            add_body(f"crew_{i}", xy, floor_z, (0.55, 0.28 + 0.06 * i, 0.12))

    camera_loc = (22.0, -28.0, 17.0) if deck_view else (33.0, -38.0, 29.0)
    bpy.ops.object.camera_add(location=camera_loc)
    camera = bpy.context.object
    camera.name = "TartaneScaleReviewCamera"
    target = Vector((-0.5, 0, 1.0 if deck_view else 7.0))
    camera.rotation_euler = (target - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = 23 if deck_view else 48
    scene = bpy.context.scene
    scene.camera = camera
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.render.resolution_x = 1200
    scene.render.resolution_y = 900
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.film_transparent = False
    scene.world.color = (0.5, 0.5, 0.5)
    scene.render.filepath = str(out_path.resolve())
    for obj in list(bpy.data.objects):
        if obj.type == "LIGHT":
            bpy.data.objects.remove(obj, do_unlink=True)
    bpy.ops.object.light_add(type="AREA", location=(-8, -12, 30))
    key = bpy.context.object
    key.data.energy = 4200
    key.data.shape = "DISK"
    key.data.size = 15
    bpy.ops.object.light_add(type="AREA", location=(15, 7, 24))
    fill = bpy.context.object
    fill.data.energy = 2500
    fill.data.size = 20
    bpy.ops.render.render(write_still=True)
    print(f"Scale review written: {out_path}")


if __name__ == "__main__":
    main()
