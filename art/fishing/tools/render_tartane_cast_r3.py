"""Headless R3 cast-net and five-fisherman review on the unchanged Tartane hull.

Usage: blender -b tartaneV2.blend --factory-startup --python-exit-code 3 \
  --python render_tartane_cast_r3.py -- OUTPUT_DIR \
  [three-quarter|overview|side|close] [comma-separated frames] [no-render]

The net is procedural geometry in world space, driven by a Quaternius UAL2
full-body throw clip. This script produces art review frames, not game assets.
"""

import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

TOOLS = Path(__file__).resolve().parent
sys.path.insert(0, str(TOOLS))
import render_tartane_fishing_r2 as r2
import render_tartane_scale_review as base


ROOT = TOOLS.parents[1]
SOURCE_FISHERMAN = ROOT / "fishing" / "review" / "fisherman_heavy_wear_r12_standing.blend"
UAL1 = ROOT / "fishing" / "assets" / "quaternius" / "UAL1_Standard.glb"
UAL2 = ROOT / "fishing" / "assets" / "quaternius" / "UAL2_Standard.glb"
FRAMES = (0, 6, 10, 12, 16, 20, 24, 28, 32, 38)
RELEASE_FRAME = 12
LAND_FRAME = 30
SPOKES = 48
RINGS = 10
CASTER_INDEX = 2
NET_TARGET = Vector((-1.38, -5.0, 0.095))


def prepare_source_hull():
    # The source's door/camera actions are unrelated to fishing. Freeze its
    # saved pose so the cabin cannot open as the cast preview advances frames.
    bpy.context.scene.frame_set(1)
    for obj in bpy.data.objects:
        if obj.animation_data is not None:
            obj.animation_data_clear()
    for obj in list(bpy.data.objects):
        if obj.parent is None and obj.type in {"MESH", "EMPTY"} and obj.name != "mer":
            obj.scale *= r2.SCALE
        if obj.name in {"mer", "Text.001"}:
            obj.hide_render = True
    kept = []
    for obj in list(bpy.data.objects):
        if obj.type != "MESH":
            continue
        ancestor = obj
        while ancestor.parent is not None:
            ancestor = ancestor.parent
        keep = ancestor.name == "coque" and obj.name != "beaupre"
        obj.hide_render = not keep
        if keep:
            kept.append(obj.name)
    assert "coque" in kept and "pont" in kept and len(kept) == 39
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
    r2.new_tartane_rig(base.deck_height(0, 0))
    return kept


def import_actions():
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(UAL1))
    bpy.ops.import_scene.gltf(filepath=str(UAL2))
    for obj in set(bpy.data.objects) - before:
        obj.hide_render = True
    for name in ("Idle_Loop", "OverhandThrow"):
        assert name in bpy.data.actions, name
    return {name: bpy.data.actions[name] for name in ("Idle_Loop", "OverhandThrow")}


def append_fisherman(index, xy, floor_z):
    with bpy.data.libraries.load(str(SOURCE_FISHERMAN), link=False) as (available, loaded):
        loaded.objects = [
            name for name in available.objects
            if name == "Fisherman_CC0_Rig" or name.startswith((
                "Male_Peasant_", "Fisherman_", "SuperHero_Male", "Eyes", "Eyebrows"
            ))
        ]
    objects = [obj for obj in loaded.objects if obj is not None]
    rig = next(obj for obj in objects if obj.type == "ARMATURE")
    for obj in objects:
        bpy.context.scene.collection.objects.link(obj)
    assert sum(obj.type == "MESH" for obj in objects) >= 10
    rig.name = f"R3_Crew_{index + 1}_Rig"
    rig.location = (xy[0], xy[1], floor_z)
    rig.scale *= base.CREW_HEIGHT / 1.827
    # Opposite-side deckhands look outward; the caster faces port (-Y).
    if xy[1] > 0:
        rig.rotation_euler.z = math.pi
    return rig


def attach_action(rig, action):
    anim = rig.animation_data_create()
    anim.action = action
    anim.action_slot = action.slots[0]


def make_crew(actions):
    roles = ("stern watch", "far-side gear", "cast net", "far-side watch", "bow watch")
    crew = []
    for i, base_xy in enumerate(base.CREW_POSITIONS):
        xy = tuple(value * r2.SCALE for value in base_xy)
        z = base.deck_height(*xy)
        rig = append_fisherman(i, xy, z)
        attach_action(rig, actions["OverhandThrow" if i == CASTER_INDEX else "Idle_Loop"])
        crew.append({"slot": i + 1, "role": roles[i], "rig": rig, "xy": xy, "deck_z": z})
    assert len({item["rig"].as_pointer() for item in crew}) == 5
    return crew


def world_hand(rig):
    bone = rig.pose.bones["hand_r"]
    return rig.matrix_world @ bone.matrix.translation


def foot_gaps(crew):
    deck = bpy.data.objects["pont"]
    inv = deck.matrix_world.inverted()
    result = []
    for item in crew:
        rig = item["rig"]
        for name in ("foot_l", "foot_r"):
            world = rig.matrix_world @ rig.pose.bones[name].matrix.translation
            origin = inv @ Vector((world.x, world.y, 6.0))
            downward = (inv.to_3x3() @ Vector((0, 0, -1))).normalized()
            hit, position, _, _ = deck.ray_cast(origin, downward)
            assert hit, f"{rig.name} {name} left the deck"
            deck_z = (deck.matrix_world @ position).z
            result.append({"rig": rig.name, "bone": name, "gap": round(world.z - deck_z, 4)})
    return result


def blend_cast_with_standing(rig, frame, actions):
    """Keep whole-body human motion while reducing the clip's deep lunge.

    Both inputs are Quaternius full-body clips on the identical 65-bone rig.
    Local-pose interpolation acts on anatomical regions, never a hand-only
    shortcut or manually authored finger rotation.
    """
    scene = bpy.context.scene
    attach_action(rig, actions["Idle_Loop"])
    scene.frame_set(frame)
    standing = {bone.name: bone.matrix_basis.copy() for bone in rig.pose.bones}
    attach_action(rig, actions["OverhandThrow"])
    scene.frame_set(frame)
    thrown = {bone.name: bone.matrix_basis.copy() for bone in rig.pose.bones}
    assert standing.keys() == thrown.keys() and len(standing) == 65
    rig.animation_data.action = None
    for bone in rig.pose.bones:
        name = bone.name.lower()
        if name == "root" or name == "pelvis":
            amount = 0.20
        elif name.startswith(("thigh", "calf", "foot", "ball", "toe")):
            amount = 0.18
        elif name.startswith(("spine", "neck", "head")):
            amount = 0.47
        else:
            amount = 0.67
        bone.matrix_basis = standing[bone.name].lerp(thrown[bone.name], amount)
    bpy.context.view_layer.update()


def build_net():
    net_mat = base.material("R3_flax_cast_net", (0.57, 0.50, 0.36), roughness=1.0)
    line_mat = base.material("R3_handline", (0.35, 0.27, 0.16), roughness=1.0)
    weight_mat = base.material("R3_net_weights", (0.24, 0.24, 0.22), roughness=0.8)
    data = bpy.data.curves.new("R3_net_strands", "CURVE")
    data.dimensions = "3D"
    data.resolution_u = 1
    data.bevel_depth = 0.0065
    data.bevel_resolution = 1
    strands = []
    for _ in range(SPOKES):
        spline = data.splines.new("POLY")
        spline.points.add(RINGS)
        strands.append(spline)
    for _ in range(RINGS + 1):
        spline = data.splines.new("POLY")
        spline.points.add(SPOKES)
        strands.append(spline)
    obj = bpy.data.objects.new("R3_cast_net_radial_mesh", data)
    bpy.context.scene.collection.objects.link(obj)
    data.materials.append(net_mat)

    rope_data = bpy.data.curves.new("R3_handline_curve", "CURVE")
    rope_data.dimensions = "3D"
    rope_data.bevel_depth = 0.017
    rope_data.bevel_resolution = 1
    rope = rope_data.splines.new("POLY")
    rope.points.add(2)
    rope_obj = bpy.data.objects.new("R3_handline_to_net_center", rope_data)
    bpy.context.scene.collection.objects.link(rope_obj)
    rope_data.materials.append(line_mat)

    weights = []
    for j in range(SPOKES):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=8, ring_count=4, radius=0.032)
        weight = bpy.context.object
        weight.name = f"R3_lead_weight_{j:02d}"
        weight.data.materials.append(weight_mat)
        weights.append(weight)
    return strands, rope, weights


def net_geometry(frame, hand, release_hand):
    if frame <= RELEASE_FRAME:
        center = hand + Vector((0, -0.15, 0.05))
        radius, sag = 0.13, 0.28
    elif frame < LAND_FRAME:
        raw = (frame - RELEASE_FRAME) / (LAND_FRAME - RELEASE_FRAME)
        # An early outward burst clears the rail before the weighted edge opens.
        t = raw ** 0.42
        center = release_hand.lerp(NET_TARGET, t)
        center.z += 0.85 * math.sin(math.pi * t)
        radius = 0.13 + 1.52 * t
        sag = 0.30 * (1 - t) + 0.055 * t
    else:
        center = NET_TARGET.copy()
        radius, sag = 1.65, 0.055
    return center, radius, sag


def update_net(strands, rope, weights, frame, hand, release_hand):
    center, radius, sag = net_geometry(frame, hand, release_hand)

    def point(ring, spoke):
        r = ring / RINGS
        angle = 2 * math.pi * spoke / SPOKES + 0.08 * (1 - r)
        edge_shift = 1 + 0.018 * r * math.sin(7 * angle + 0.3)
        return Vector((
            center.x + radius * r * edge_shift * math.cos(angle),
            center.y + radius * r * edge_shift * math.sin(angle),
            center.z - sag * r * r + 0.012 * r * r * math.sin(5 * angle + frame * 0.12),
        ))

    for spoke in range(SPOKES):
        spline = strands[spoke]
        for ring in range(RINGS + 1):
            spline.points[ring].co = (*point(ring, spoke), 1)
    for ring in range(RINGS + 1):
        spline = strands[SPOKES + ring]
        for spoke in range(SPOKES + 1):
            spline.points[spoke].co = (*point(ring, spoke % SPOKES), 1)
    for j, weight in enumerate(weights):
        weight.location = point(RINGS, j)
    mid = hand.lerp(center, 0.5) + Vector((0, 0, -0.1))
    for index, value in enumerate((hand, mid, center)):
        rope.points[index].co = (*value, 1)
    return center, radius, sag


def add_review_water():
    water_mat = base.material("R3_REVIEW_ONLY_water", (0.18, 0.28, 0.32), roughness=0.92)
    bpy.ops.mesh.primitive_plane_add(size=80, location=(0, 0, -0.035))
    water = bpy.context.object
    water.name = "R3_REVIEW_ONLY_water_plane"
    water.data.materials.append(water_mat)


def configure_render(view, output):
    if view == "three-quarter":
        camera_loc, target, ortho = (22, -27, 15), (-0.3, -0.65, 4.4), 25.5
    elif view == "overview":
        camera_loc, target, ortho = (22, -27, 25), (-0.3, -0.65, 3.4), 25.5
    elif view == "side":
        camera_loc, target, ortho = (0, -31, 9.5), (0, -0.5, 4.1), 24.0
    else:
        camera_loc, target, ortho = (6, -15, 7.0), (-1.4, -2.3, 1.5), 10.5
    bpy.ops.object.camera_add(location=camera_loc)
    camera = bpy.context.object
    camera.name = f"R3_review_camera_{view}"
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = ortho
    scene = bpy.context.scene
    scene.camera = camera
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 16
    scene.render.resolution_x = 960
    scene.render.resolution_y = 720
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.film_transparent = False
    scene.world.color = (0.5, 0.5, 0.5)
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
    output.mkdir(parents=True, exist_ok=True)


def main():
    args = sys.argv[sys.argv.index("--") + 1 :]
    output = Path(args[0]).resolve()
    view = args[1] if len(args) > 1 else "three-quarter"
    frames = tuple(int(value) for value in args[2].split(",")) if len(args) > 2 else FRAMES
    audit_only = len(args) > 3 and args[3] == "no-render"
    if view not in {"three-quarter", "overview", "side", "close"}:
        raise ValueError(view)
    kept = prepare_source_hull()
    actions = import_actions()
    crew = make_crew(actions)
    strands, rope, weights = build_net()
    add_review_water()
    configure_render(view, output)

    scene = bpy.context.scene
    scene.frame_set(RELEASE_FRAME)
    blend_cast_with_standing(crew[CASTER_INDEX]["rig"], RELEASE_FRAME, actions)
    release_hand = world_hand(crew[CASTER_INDEX]["rig"])
    audit = []
    door_start = bpy.data.objects["porteG"].matrix_world.copy()
    for frame in frames:
        scene.frame_set(frame)
        blend_cast_with_standing(crew[CASTER_INDEX]["rig"], frame, actions)
        hand = world_hand(crew[CASTER_INDEX]["rig"])
        center, radius, sag = update_net(strands, rope, weights, frame, hand, release_hand)
        feet = foot_gaps(crew)
        assert all(0.0 <= row["gap"] <= 0.15 for row in feet), (
            f"crew foot bone outside deck-clearance range at frame {frame}: {feet}"
        )
        assert (Vector(rope.points[0].co[:3]) - hand).length < 1e-5, (
            f"handline detached from caster at frame {frame}"
        )
        assert max(abs(a - b) for row_a, row_b in zip(
            door_start, bpy.data.objects["porteG"].matrix_world
        ) for a, b in zip(row_a, row_b)) < 1e-6, "source cabin door moved"
        record = {
            "frame": frame, "hand": [round(float(v), 3) for v in hand],
            "net_center": [round(float(v), 3) for v in center],
            "net_radius": round(radius, 3), "net_sag": round(sag, 3),
            "min_foot_bone_gap": min(row["gap"] for row in feet),
            "max_foot_bone_gap": max(row["gap"] for row in feet),
        }
        audit.append(record)
        if not audit_only:
            scene.render.filepath = str(output / f"cast_{view.replace('-', '_')}_{frame:02d}.png")
            bpy.ops.render.render(write_still=True)
    summary = {
        "source": "fan3d Tartane CC BY 3.0 plus Quaternius R12/UAL1/UAL2 CC0",
        "view": view, "crew_count": len(crew),
        "crew_roles": [
            {"role": c["role"], "rig": c["rig"].name,
             "position": [round(float(v), 3) for v in c["rig"].location],
             "attached_meshes": sum(obj.parent == c["rig"] for obj in bpy.data.objects if obj.type == "MESH")}
            for c in crew
        ],
        "source_hull_meshes": len(kept), "net_spokes": SPOKES,
        "net_rings": RINGS, "net_weights": len(weights),
        "clip": "UAL2 OverhandThrow", "clip_frames": [0, 32],
        "net_motion": audit,
    }
    (output / f"cast_{view.replace('-', '_')}_audit.json").write_text(
        json.dumps(summary, indent=2), encoding="utf-8"
    )
    print("TARTANE_R3", json.dumps({"view": view, "crew": len(crew), "frames": list(frames)}))


if __name__ == "__main__":
    main()
