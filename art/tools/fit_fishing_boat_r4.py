"""Fit the fishing-boat review to a documented larger Mediterranean hull.

Run headlessly against the preserved R2 scene. This is a 3D scale/fit trial,
not a sprite export or game installation. The fisherman meshes and cast action
stay unchanged, while the boat geometry and crew placement fit the larger deck.
"""

import json
from pathlib import Path

import bpy
from mathutils import Matrix, Vector


FISHING = Path(__file__).resolve().parents[1] / "fishing"
OUT = FISHING / "boat_work_r4"
OUT.mkdir(parents=True, exist_ok=True)
SCENE = bpy.context.scene
boat = bpy.data.objects["Iolla_Hull_Rigging_Sail_Source"]
caster = bpy.data.objects["Net_Caster_R12"]
crew = bpy.data.objects["Second_Fisherman_R12_Static"]
net = bpy.data.objects["Cast_Net_R1"]
cord = bpy.data.objects["Net_Recovery_Cord"]
boards = sorted((obj for obj in bpy.data.objects if obj.name.startswith("Added_Floorboard_")), key=lambda obj: obj.name)
assert len(boards) == 26
assert caster.animation_data.action.name == "Fishing_Net_Cast_R2_Planted_Lower_Body"


def bounds(obj):
    points = [obj.matrix_world @ Vector(corner) for corner in obj.bound_box]
    return [[min(point[axis] for point in points), max(point[axis] for point in points)] for axis in range(3)]


def dimensions(box):
    return [round(high - low, 4) for low, high in box]


SCENE.frame_set(0)
source = bounds(boat)
assert 6.2 < dimensions(source)[1] < 6.4

# La Balear was a 13.95 x 4.56 m traditional Mediterranean net-fishing boat.
# Its 1924 date makes these dimensions a visual analogue, not a Byzantine
# reconstruction. The source Iolla silhouette and geometry are retained.
target_beam = 4.56
target_length = 13.95
beam_factor = target_beam / dimensions(source)[0]
length_factor = target_length / dimensions(source)[1]
vertical_factor = 1.30
world_scale = Matrix.Diagonal((beam_factor, length_factor, vertical_factor, 1.0))

# Transform mesh data in world space about the waterline. This preserves the
# source boat object's transform and avoids scaling about its offset origin.
boat.data.transform(boat.matrix_world.inverted() @ world_scale @ boat.matrix_world)
boat.data.update()
for board in boards:
    board.matrix_world = world_scale @ board.matrix_world

# Keep the same human height. Raise both rig origins with the scaled deck, and
# give the caster working room near the bow. The action's bone keys are intact.
source_floor_top = 0.185
deck_delta = source_floor_top * (vertical_factor - 1.0)
caster.location = (-0.58, -3.85, 0.20 + deck_delta)
crew.location = (0.78, -0.95, 0.20 + deck_delta)

# Initial net positions follow the unchanged right hand; after release its
# centre sits beyond the new bow. Retain all original net scale keys.
for frame in (0, 6, 12):
    SCENE.frame_set(frame)
    hand = caster.matrix_world @ caster.pose.bones["hand_r"].head
    net.location = hand + Vector((0, 0, -0.05))
    net.keyframe_insert(data_path="location", frame=frame)
for frame, y, z in ((24, -8.05, 0.74), (36, -8.75, 0.045), (64, -8.75, 0.045)):
    SCENE.frame_set(frame)
    net.location = (-0.75, y, z)
    net.keyframe_insert(data_path="location", frame=frame)

cord.animation_data_clear()
cord.rotation_mode = "QUATERNION"
for quarter in range(257):
    frame = quarter / 4
    SCENE.frame_set(quarter // 4, subframe=(quarter % 4) / 4)
    hand = caster.matrix_world @ caster.pose.bones["hand_r"].head
    direction = net.location - hand
    cord.location = hand
    cord.rotation_quaternion = direction.to_track_quat("Z", "Y") if direction.length > 0.001 else (1, 0, 0, 0)
    cord.scale = (1, 1, max(0.001, direction.length))
    for path in ("location", "rotation_quaternion", "scale"):
        cord.keyframe_insert(data_path=path, frame=frame)

SCENE.frame_set(0)
fitted = bounds(boat)
assert abs(dimensions(fitted)[0] - target_beam) < 0.01
assert abs(dimensions(fitted)[1] - target_length) < 0.01

camera = SCENE.camera
camera.data.type = "ORTHO"
camera.data.ortho_scale = 16.8
SCENE.render.engine = "CYCLES"
SCENE.cycles.samples = 12
SCENE.cycles.use_denoising = True
SCENE.render.threads_mode = "FIXED"
SCENE.render.threads = 4
SCENE.render.resolution_x = 1100
SCENE.render.resolution_y = 760
SCENE.render.resolution_percentage = 100
views = {
    "port": ((-20, -16, 10.5), (0, -0.9, 2.1)),
    "bow": ((0, -22, 9.3), (0, -0.8, 2.1)),
    "stern": ((13, 18, 10.0), (0, -0.8, 2.1)),
}
for view, frames in (("port", (0, 24, 52)), ("bow", (24,)), ("stern", (24,))):
    position, target = views[view]
    camera.location = position
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    for frame in frames:
        SCENE.frame_set(frame)
        SCENE.render.filepath = str(OUT / f"{view}_{frame:02d}.png")
        bpy.ops.render.render(write_still=True)

report = {
    "status": "PROPOSED_3D_ONLY",
    "reference": "Museu Marítim de Mallorca, La Balear, 1924: 13.95 m length, 4.56 m beam",
    "reference_url": "https://museumaritim.conselldemallorca.es/en/-/san-miguel-un-llaut-gran-de-1899",
    "source_dimensions_m": dimensions(source),
    "fitted_dimensions_m": dimensions(fitted),
    "factors_xyz": [round(beam_factor, 5), round(length_factor, 5), vertical_factor],
    "crew_count": 2,
    "crew_mesh_and_action": "R12 fishermen and R2 cast unchanged; rig origins repositioned on scaled deck",
    "deck_origin_delta_m": round(deck_delta, 5),
    "limit": "Visual scale reference only; no hull redesign, game sprite, path footprint or install.",
}
(OUT / "measurements.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
SCENE.frame_set(0)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(FISHING / "review" / "fishing_boat_work_r4.blend"), compress=True)
print("FISHING_BOAT_SCALE_R4", json.dumps(report), flush=True)
