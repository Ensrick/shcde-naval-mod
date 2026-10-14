"""Headless R1 audition: approved fisherman aboard Iolla, casting a net.

Open fisherman_heavy_wear_r12_standing.blend before running. This writes only
review files; it does not change a sprite atlas or installed game asset.
"""

import json
import hashlib
import math
import os
from pathlib import Path

import bpy
import bmesh
from mathutils import Matrix, Vector


FISHING = Path(__file__).resolve().parents[1] / "fishing"
REVIEW = FISHING / "review"
OUT = FISHING / "boat_work_r1"
OUT.mkdir(parents=True, exist_ok=True)
RIG = bpy.data.objects["Fisherman_CC0_Rig"]
SCENE = bpy.context.scene
assert hashlib.sha256((FISHING / "assets/iolla/source/Iolla.fbx").read_bytes()).hexdigest() == "490d4f812e3dae0381260ac5b3d8e89f15e4e22fdc4c5f1f0fc88c4d5e9bea20"
assert hashlib.sha256((FISHING / "assets/quaternius/UAL2_Standard.glb").read_bytes()).hexdigest() == "8cee20ab1bc55130092447e810e26df22dd2803eccc54f52137a7d54d7ab88a8"
assert len(RIG.data.bones) == 65
assert len(bpy.data.objects["Male_Peasant_Body"].data.vertices) == 1191


def activate(rig, action):
    rig.animation_data_create()
    for track in rig.animation_data.nla_tracks:
        track.mute = True
    rig.animation_data.action = action
    if action.slots:
        rig.animation_data.action_slot = action.slots[0]


def local_rest(bone):
    return bone.parent.matrix_local.inverted() @ bone.matrix_local if bone.parent else bone.matrix_local.copy()


def retarget(donor_rig, target_rig, donor_action, name, time_scale):
    """Copy complete donor motion in rest-relative space, at target limb lengths."""
    assert {b.name for b in donor_rig.data.bones} == {b.name for b in target_rig.data.bones}
    activate(donor_rig, donor_action)
    start, end = map(int, donor_action.frame_range)
    samples = []
    for frame in range(start, end + 1):
        SCENE.frame_set(frame)
        samples.append({bone.name: bone.matrix.copy() for bone in donor_rig.pose.bones})
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    activate(target_rig, action)
    ratio = target_rig.data.bones["pelvis"].head_local.z / donor_rig.data.bones["pelvis"].head_local.z
    for index, posed in enumerate(samples):
        frame = index * time_scale
        SCENE.frame_set(frame)
        desired = {}
        for donor_bone in donor_rig.data.bones:
            bone = target_rig.data.bones[donor_bone.name]
            parent = bone.parent
            q = posed[bone.name].to_quaternion() @ donor_bone.matrix_local.to_quaternion().inverted() @ bone.matrix_local.to_quaternion()
            donor_nominal = (posed[donor_bone.parent.name] @ local_rest(donor_bone)).translation if donor_bone.parent else donor_bone.head_local
            translation = (posed[bone.name].translation - donor_nominal) * ratio
            target_nominal = (desired[parent.name] @ local_rest(bone)).translation if parent else bone.head_local
            matrix = q.to_matrix().to_4x4()
            matrix.translation = target_nominal + translation
            desired[bone.name] = matrix
            parent_pose = desired[parent.name] if parent else Matrix.Identity(4)
            parent_rest = parent.matrix_local if parent else Matrix.Identity(4)
            basis = bone.convert_local_to_pose(matrix, bone.matrix_local,
                                               parent_matrix=parent_pose,
                                               parent_matrix_local=parent_rest, invert=True)
            pose_bone = target_rig.pose.bones[bone.name]
            pose_bone.matrix_basis = basis
            pose_bone.rotation_mode = "QUATERNION"
            for path in ("location", "rotation_quaternion", "scale"):
                pose_bone.keyframe_insert(data_path=path, frame=frame)
    for curve in action.fcurves:
        for key in curve.keyframe_points:
            key.interpolation = "BEZIER"
    return action


def mat(name, rgb, roughness=0.8):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1)
    m.use_nodes = True
    p = m.node_tree.nodes.get("Principled BSDF")
    p.inputs["Base Color"].default_value = (*rgb, 1)
    p.inputs["Roughness"].default_value = roughness
    return m


# Append only the vessel and its measured interior floor. The old placeholder
# fisherman in the source boat scene is deliberately not imported.
boat_scene = REVIEW / "fishing_source_review.blend"
with bpy.data.libraries.load(str(boat_scene), link=False) as (source, target):
    target.objects = [name for name in source.objects if name == "Iolla_Hull_Rigging_Sail_Source" or name.startswith("Added_Floorboard_")]
for obj in target.objects:
    SCENE.collection.objects.link(obj)
bpy.context.view_layer.update()
boat = bpy.data.objects["Iolla_Hull_Rigging_Sail_Source"]
assert len([o for o in target.objects if o.name.startswith("Added_Floorboard_")]) == 26

# The fishing state is stopped with sails furled. The downloaded FBX combines
# hull, rigging, and three separate cloth surfaces in one mesh. Identify the
# three broad thin cloth components by measured bounds, leaving spars and
# ropes intact; the downloaded source and the sailing scene are unchanged.
bm = bmesh.new()
bm.from_mesh(boat.data)
bm.verts.ensure_lookup_table()
seen = set()
sail_verts = []
removed_components = []
for first in bm.verts:
    if first.index in seen:
        continue
    stack = [first]
    seen.add(first.index)
    component = []
    while stack:
        vertex = stack.pop()
        component.append(vertex)
        for edge in vertex.link_edges:
            other = edge.other_vert(vertex)
            if other.index not in seen:
                seen.add(other.index)
                stack.append(other)
    if len(component) < 80 or len(component) > 200:
        continue
    coords = [boat.matrix_world @ vertex.co for vertex in component]
    lo = [min(p[i] for p in coords) for i in range(3)]
    hi = [max(p[i] for p in coords) for i in range(3)]
    if hi[2] > 2.7 and hi[1] - lo[1] > 1.8 and hi[0] - lo[0] < 0.9:
        sail_verts.extend(component)
        removed_components.append(len(component))
assert sorted(removed_components) == [96, 98, 162], removed_components
bmesh.ops.delete(bm, geom=sail_verts, context="VERTS")
bm.to_mesh(boat.data)
bm.free()
boat.data.update()

# A warmer timber pass is local to this candidate and leaves the sail above
# the gunwale essentially white. The Iolla texture and UVs remain untouched.
original = boat.data.materials[0]
wood = original.copy()
wood.name = "Iolla_R1_Subtle_Warm_Timber"
boat.data.materials[0] = wood
nodes, links = wood.node_tree.nodes, wood.node_tree.links
shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
texture = shader.inputs["Base Color"].links[0].from_socket
geometry = nodes.new("ShaderNodeNewGeometry")
separate = nodes.new("ShaderNodeSeparateXYZ")
links.new(geometry.outputs["Position"], separate.inputs["Vector"])
limit = nodes.new("ShaderNodeMapRange")
limit.inputs["From Min"].default_value = 0.85
limit.inputs["From Max"].default_value = 1.65
limit.inputs["To Min"].default_value = 0.68
limit.inputs["To Max"].default_value = 0.0
links.new(separate.outputs["Z"], limit.inputs["Value"])
tint = nodes.new("ShaderNodeMixRGB")
tint.blend_type = "MULTIPLY"
tint.inputs[2].default_value = (1.42, 1.18, 0.79, 1)
links.new(texture, tint.inputs[1])
links.new(limit.outputs["Result"], tint.inputs[0])
links.new(tint.outputs["Color"], shader.inputs["Base Color"])

# The fishing well is open before the cabin. Fit a worker against the port rail
# and preserve one background crewmate as a neutral helm/crew placeholder.
RIG.name = "Net_Caster_R12"
RIG.location = (-0.22, -1.25, 0.20)
RIG.rotation_euler.z = -math.pi / 2
crew = RIG.copy()
crew.data = RIG.data.copy()
crew.name = "Second_Fisherman_R12_Static"
SCENE.collection.objects.link(crew)
crew.location = (0.25, -0.22, 0.20)
crew.rotation_euler.z = 0.25
for mesh in [o for o in bpy.data.objects if o.parent == RIG and o.type == "MESH"]:
    if mesh.name.startswith("Icosphere"):
        continue
    copy = mesh.copy()
    copy.data = mesh.data.copy()
    copy.name = mesh.name + "_SecondCrew"
    SCENE.collection.objects.link(copy)
    copy.parent = crew
    copy.matrix_parent_inverse.identity()
    for modifier in copy.modifiers:
        if modifier.type == "ARMATURE":
            modifier.object = crew
for marker in [o for o in bpy.data.objects if o.name.startswith("Icosphere")]:
    bpy.data.objects.remove(marker, do_unlink=True)

before_obj = set(bpy.data.objects)
before_actions = set(bpy.data.actions)
bpy.ops.import_scene.gltf(filepath=str(FISHING / "assets/quaternius/UAL2_Standard.glb"))
donor_objects = set(bpy.data.objects) - before_obj
donor = next(o for o in donor_objects if o.type == "ARMATURE")
donor_action = next(a for a in set(bpy.data.actions) - before_actions if a.name == "OverhandThrow")
cast = retarget(donor, RIG, donor_action, "Fishing_Net_Cast_R1_UAL2_OverhandThrow", 2)
for obj in donor_objects:
    bpy.data.objects.remove(obj, do_unlink=True)
for action in set(bpy.data.actions) - before_actions:
    if action != cast:
        bpy.data.actions.remove(action)
crew.animation_data_clear()
SCENE.frame_set(0)

# A readable net: bundled at the hand, spreading beyond the bow after release.
# R1 is a timing/pose audition, not a cloth bake or a completed haul action.
net_curve = bpy.data.curves.new("Cast_Net_Rope_Lattice", "CURVE")
net_curve.dimensions = "3D"
net_curve.resolution_u = 1
net_curve.bevel_depth = 0.007
net_curve.bevel_resolution = 1


def net_line(points, cyclic=False):
    spline = net_curve.splines.new("POLY")
    spline.points.add(len(points) - 1)
    for target, point in zip(spline.points, points):
        target.co = (*point, 1)
    spline.use_cyclic_u = cyclic


ring_count = 8
spokes = 24
for ring in range(1, ring_count + 1):
    radius = ring / ring_count
    z = -0.10 * (1 - radius)
    net_line([((radius + 0.012 * math.sin(i * 1.7 + ring * 0.9)) * math.cos(2 * math.pi * i / spokes + (ring % 2) * math.pi / spokes),
               (radius + 0.012 * math.sin(i * 1.7 + ring * 0.9)) * math.sin(2 * math.pi * i / spokes + (ring % 2) * math.pi / spokes), z)
              for i in range(spokes)], True)
for i in range(spokes):
    theta = 2 * math.pi * i / spokes
    net_line([(radius * math.cos(theta + (ring % 2) * math.pi / spokes),
               radius * math.sin(theta + (ring % 2) * math.pi / spokes),
               -0.10 * (1 - radius))
              for ring in range(1, ring_count + 1)
              for radius in (ring / ring_count,)])
net = bpy.data.objects.new("Cast_Net_R1", net_curve)
SCENE.collection.objects.link(net)
net.data.materials.append(mat("Salt_Weathered_Net", (0.62, 0.55, 0.40)))

hand_positions = {}
for frame in (0, 6, 12):
    SCENE.frame_set(frame)
    hand_positions[frame] = list(RIG.matrix_world @ RIG.pose.bones["hand_r"].head)
for frame in (0, 6, 12, 24, 36, 64):
    if frame <= 12:
        xyz = Vector(hand_positions[frame])
        xyz.z -= 0.05
        scale = 0.12
    elif frame == 24:
        xyz = Vector((-0.40, -3.90, 0.63))
        scale = 0.65
    else:
        xyz = Vector((-0.40, -4.60, 0.045))
        scale = 0.78
    net.location = xyz
    net.scale = (scale,) * 3
    net.keyframe_insert(data_path="location", frame=frame)
    net.keyframe_insert(data_path="scale", frame=frame)

# Recovery cord remains in the caster's hand while the net flies and settles.
rope = bpy.data.objects.new("Net_Recovery_Cord", bpy.data.curves.new("Net_Recovery_Cord_Curve", "CURVE"))
SCENE.collection.objects.link(rope)
rope.data.dimensions = "3D"
rope.data.bevel_depth = 0.010
rope.data.bevel_resolution = 2
rope.data.materials.append(mat("Net_Recovery_Cord_Rope", (0.43, 0.34, 0.22)))
cord_spline = rope.data.splines.new("POLY")
cord_spline.points.add(1)
rope.rotation_mode = "QUATERNION"
for quarter in range(257):
    frame = quarter / 4
    SCENE.frame_set(quarter // 4, subframe=(quarter % 4) / 4)
    hand = RIG.matrix_world @ RIG.pose.bones["hand_r"].head
    destination = net.location.copy()
    # Curve points are not ID properties, so animate a rigid one-unit strand
    # between its ends with a whole-object transform instead.
    rope.location = hand
    direction = destination - hand
    rope.rotation_quaternion = direction.to_track_quat("Z", "Y") if direction.length > 0.001 else (1, 0, 0, 0)
    rope.scale = (1, 1, max(0.001, direction.length))
    for path in ("location", "rotation_quaternion", "scale"):
        rope.keyframe_insert(data_path=path, frame=frame)
for point, xyz in zip(cord_spline.points, ((0, 0, 0), (0, 0, 1))):
    point.co = (*xyz, 1)

water = bpy.data.objects.get("Review_Ground_Only")
water.location.z = -0.06
water.data.materials.clear()
water.data.materials.append(mat("Fishing_Boat_Review_Water", (0.11, 0.22, 0.27), 0.36))

SCENE.frame_start = 0
SCENE.frame_end = 64
SCENE.render.fps = 30
SCENE.frame_set(0)
SCENE.render.engine = "CYCLES"
SCENE.cycles.samples = 16
SCENE.cycles.use_denoising = True
SCENE.render.threads_mode = "FIXED"
SCENE.render.threads = 4
SCENE.render.resolution_x = 720
SCENE.render.resolution_y = 600
SCENE.render.resolution_percentage = 100
SCENE.view_settings.view_transform = "AgX"
camera = SCENE.camera
camera.data.type = "ORTHO"
camera.data.ortho_scale = 8.6

shots = {
    "port": ((-10, -7, 5.3), (0, -0.35, 1.6)),
    "bow": ((0, -11, 5.1), (0, -0.25, 1.6)),
    "stern": ((6, 8, 5.3), (0, -0.25, 1.7)),
}
frames = (0, 12, 24, 36, 52, 64)
fast = os.environ.get("FISHING_BOAT_R1_FAST") == "1"
records = []
for view, (position, target) in shots.items():
    camera.location = position
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    for frame in frames:
        SCENE.frame_set(frame)
        hand = RIG.matrix_world @ RIG.pose.bones["hand_r"].head
        records.append({"view": view, "frame": frame, "hand_r": [round(v, 4) for v in hand],
                        "net_center": [round(v, 4) for v in net.location]})
        if not os.environ.get("FISHING_BOAT_R1_SKIP_RENDER") and (view == "port" or frame in (0, 24, 52)) and (not fast or (view, frame) in {("port", 0), ("port", 12), ("port", 24), ("port", 36), ("port", 52), ("bow", 24)}):
            SCENE.render.filepath = str(OUT / f"{view}_{frame:02d}.png")
            bpy.ops.render.render(write_still=True)

(OUT / "measurements.json").write_text(json.dumps({"source_clip": "UAL2 OverhandThrow, 0-32 -> 0-64 at 30 fps",
                                             "boat": "Iolla, CC BY 4.0, Satellitm",
                                             "crew": "Quaternius CC0 with approved R12 fisherman outfit",
                                             "boat_bounds_m": [6.30, 1.77],
                                             "crew_count": 2,
                                             "frames": records}, indent=2), encoding="utf-8")
for image in bpy.data.images:
    if image.source == "FILE" and image.users and not image.packed_file:
        image.pack()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / "fishing_boat_work_r1.blend"), compress=True)
print("FISHING_BOAT_WORK_R1", len(records), "review samples", "action", cast.name)
