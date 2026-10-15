"""Review a secured, furled fishing rig on the author-liked Tartane hull.

Run headlessly from the repo root:
  blender -b art/fishing/assets/fan3d_tartane/tartaneV2.blend \
    --python art/fishing/tools/render_tartane_fishing_r2.py -- OUTPUT.png three-quarter

The old source is loaded in memory only. This is a concept review, not a
historically verified rig, complete fishing animation, or game sprite.
"""

import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import render_tartane_scale_review as base


SCALE = 0.67


def cylinder_between(name, a, b, radius, shade, vertices=12, radius_top=None):
    a, b = Vector(a), Vector(b)
    direction = b - a
    bpy.ops.mesh.primitive_cone_add(
        vertices=vertices,
        radius1=radius,
        radius2=radius if radius_top is None else radius_top,
        depth=direction.length,
        location=(a + b) / 2,
    )
    obj = bpy.context.object
    obj.name = name
    obj.rotation_euler = direction.to_track_quat("Z", "Y").to_euler()
    obj.data.materials.append(shade)
    return obj


def create_furl(name, start, end, shade):
    start, end = Vector(start), Vector(end)
    axis = (end - start).normalized()
    across = axis.cross(Vector((0, 1, 0))).normalized()
    side = axis.cross(across).normalized()
    vertices = []
    faces = []
    rings = 28
    sides = 10
    for i in range(rings + 1):
        t = i / rings
        center = start.lerp(end, t)
        # A taper at either end and broad, uneven folds in the center.
        taper = min(1.0, t * 8.0 + 0.18, (1.0 - t) * 7.0 + 0.18)
        for j in range(sides):
            angle = 2.0 * math.pi * j / sides
            fold = 1 + 0.10 * math.sin(5.0 * t * math.pi + angle * 3.0)
            r = 0.245 * taper * fold
            vertices.append(center + r * (math.cos(angle) * across + math.sin(angle) * side))
    for i in range(rings):
        for j in range(sides):
            a = i * sides + j
            b = i * sides + (j + 1) % sides
            faces.append((a, b, b + sides, a + sides))
    mesh = bpy.data.meshes.new(name + "_mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(shade)
    for polygon in mesh.polygons:
        polygon.use_smooth = True
    return obj


def new_tartane_rig(deck_z):
    wood = base.material("R2_mast_wood", (0.48, 0.28, 0.12), roughness=0.78)
    canvas = base.material("R2_furled_canvas", (0.69, 0.63, 0.50), roughness=0.95)
    rope = base.material("R2_tarred_rope", (0.30, 0.21, 0.12), roughness=1.0)

    mast_foot = Vector((0.0, 0.0, deck_z - 0.2))
    mast_head = Vector((0.0, 0.0, deck_z + 8.1))
    cylinder_between("R2_mast", mast_foot, mast_head, 0.19, wood, radius_top=0.105)

    # The yard is lowered and tied in for work; the cloth is rolled onto it.
    yard_a = Vector((-5.0, 0.0, deck_z + 2.55))
    yard_b = Vector((4.6, 0.0, deck_z + 6.45))
    cylinder_between("R2_lowered_lateen_yard", yard_a, yard_b, 0.095, wood, radius_top=0.065)
    direction = yard_b - yard_a
    bundle_a = yard_a.lerp(yard_b, 0.09)
    bundle_b = yard_a.lerp(yard_b, 0.94)
    create_furl("R2_canvas_furled_on_yard", bundle_a, bundle_b, canvas)
    for i in range(1, 8):
        at = bundle_a.lerp(bundle_b, i / 8)
        bpy.ops.mesh.primitive_torus_add(
            major_segments=16,
            minor_segments=5,
            location=at,
            rotation=direction.to_track_quat("Z", "Y").to_euler(),
            major_radius=0.235,
            minor_radius=0.020,
        )
        tie = bpy.context.object
        tie.name = f"R2_furl_tie_{i:02d}"
        tie.data.materials.append(rope)

    # All added lines terminate at named hardware/deck locations. The loose
    # source ropes are deliberately hidden with the source rig hierarchy.
    cylinder_between("R2_halyard", mast_head, yard_a.lerp(yard_b, 0.60), 0.016, rope, 8)
    for side in (-1, 1):
        cylinder_between(
            f"R2_shroud_{'port' if side < 0 else 'starboard'}",
            mast_head + Vector((0, 0, -0.35)),
            Vector((-1.1, side * 2.35, deck_z + 0.15)),
            0.018,
            rope,
            8,
        )
    return mast_head.z


def main():
    args = sys.argv[sys.argv.index("--") + 1 :]
    out_path = Path(args[0]).resolve()
    view = args[1] if len(args) > 1 else "three-quarter"
    if view not in {"three-quarter", "side"}:
        raise ValueError("View must be three-quarter or side")
    out_path.parent.mkdir(parents=True, exist_ok=True)

    for obj in list(bpy.data.objects):
        if obj.parent is None and obj.type in {"MESH", "EMPTY"} and obj.name != "mer":
            obj.scale *= SCALE
        if obj.name in {"mer", "Text.001"}:
            obj.hide_render = True

    # Preserve exactly the source hull/deck subtree. The separate source
    # anchor hierarchy contains loose foredeck lines in this pose, so hide it
    # along with the old mast, sails and tackle. All remain unchanged in source.
    kept = []
    hidden = []
    for obj in list(bpy.data.objects):
        if obj.type != "MESH":
            continue
        ancestor = obj
        while ancestor.parent is not None:
            ancestor = ancestor.parent
        keep = ancestor.name == "coque" and obj.name != "beaupre"
        obj.hide_render = not keep
        (kept if keep else hidden).append(obj.name)

    source_textures = {
        "boisCoque": "060noyerus.jpg", "boisClair": "034hemlock.jpg",
        "boisFonce": "068paldao.jpg", "pont": "pont.jpg",
        "voile": "voile.jpg", "bandederis": "bandeDeRis.jpg",
        "cordage": "cordage.jpg",
    }
    source_colors = {
        "boisCoque": (0.32, 0.20, 0.11), "boisClair": (0.46, 0.32, 0.19),
        "boisFonce": (0.23, 0.13, 0.075), "pont": (0.47, 0.35, 0.22),
        "voile": (0.74, 0.68, 0.54), "bandederis": (0.7, 0.63, 0.5),
        "cordage": (0.43, 0.33, 0.20), "gond": (0.22, 0.22, 0.21),
    }
    for old in list(bpy.data.materials):
        base.material(old.name, source_colors.get(old.name, (0.35, 0.28, 0.19)), source_textures.get(old.name))

    deck_z = base.deck_height(0.0, 0.0)
    rig_top = new_tartane_rig(deck_z)
    crew = []
    for i, base_xy in enumerate(base.CREW_POSITIONS, 1):
        xy = tuple(axis * SCALE for axis in base_xy)
        z = base.deck_height(*xy)
        if i == 1:
            base.add_existing_fisherman(xy, z)
        else:
            base.add_body(f"R2_crew_{i}", xy, z, (0.55, 0.28 + 0.06 * i, 0.12))
        crew.append({"slot": i, "x": xy[0], "y": xy[1], "deck_z": z})

    if view == "three-quarter":
        camera_loc, target, ortho = (22, -27, 15), (-0.3, 0, 4.4), 25.5
    else:
        camera_loc, target, ortho = (0, -31, 9.5), (0, 0, 4.1), 24
    bpy.ops.object.camera_add(location=camera_loc)
    camera = bpy.context.object
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = ortho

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
    scene.render.filepath = str(out_path)
    for obj in list(bpy.data.objects):
        if obj.type == "LIGHT":
            bpy.data.objects.remove(obj, do_unlink=True)
    bpy.ops.object.light_add(type="AREA", location=(-8, -12, 30))
    bpy.context.object.data.energy = 4200
    bpy.context.object.data.shape = "DISK"
    bpy.context.object.data.size = 15
    bpy.ops.object.light_add(type="AREA", location=(15, 7, 24))
    bpy.context.object.data.energy = 2500
    bpy.context.object.data.size = 20
    bpy.ops.render.render(write_still=True)

    audit = {
        "state": "PROPOSED R2 fishing rig only", "source_scale": SCALE,
        "kept_source_meshes": len(kept), "hidden_source_meshes": len(hidden),
        "preserved_hull": "coque", "preserved_deck": "pont",
        "mast_top_z": rig_top, "crew": crew,
        "render": out_path.name,
    }
    out_path.with_suffix(".json").write_text(json.dumps(audit, indent=2), encoding="utf-8")
    print(json.dumps(audit))


if __name__ == "__main__":
    main()
