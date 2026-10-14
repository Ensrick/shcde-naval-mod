"""Headless, non-destructive crew-to-hull scale audition from fishing R2.

Run against the R2 review blend. This only widens and lengthens the boat and
its floorboards; the approved fishermen and their cast action are untouched.
The output is a separate local blend and same-camera comparison renders.
"""

import json
from pathlib import Path

import bpy
from mathutils import Vector


FISHING = Path(__file__).resolve().parents[1] / "fishing"
OUT = FISHING / "boat_work_r3"
OUT.mkdir(parents=True, exist_ok=True)
REVIEW = FISHING / "review"
SCALE = 1.45
scene = bpy.context.scene
boat = bpy.data.objects["Iolla_Hull_Rigging_Sail_Source"]
caster = bpy.data.objects["Net_Caster_R12"]
crew = bpy.data.objects["Second_Fisherman_R12_Static"]
net = bpy.data.objects["Cast_Net_R1"]
cord = bpy.data.objects["Net_Recovery_Cord"]
floorboards = sorted((obj for obj in bpy.data.objects if obj.name.startswith("Added_Floorboard_")), key=lambda o: o.name)
assert len(floorboards) == 26
assert caster.animation_data.action.name == "Fishing_Net_Cast_R2_Planted_Lower_Body"
assert tuple(round(v, 2) for v in caster.location) == (-0.22, -1.25, 0.20)
assert tuple(round(v, 2) for v in crew.location) == (0.25, -0.22, 0.20)


def world_bounds(obj):
    points = [obj.matrix_world @ Vector(corner) for corner in obj.bound_box]
    return [[round(min(point[axis] for point in points), 4), round(max(point[axis] for point in points), 4)]
            for axis in range(3)]


def dimensions(bounds):
    return [round(high - low, 4) for low, high in bounds]


camera = scene.camera
camera.data.type = "ORTHO"
camera.data.ortho_scale = 10.7
scene.render.engine = "CYCLES"
scene.cycles.samples = 12
scene.cycles.use_denoising = True
scene.render.threads_mode = "FIXED"
scene.render.threads = 4
scene.render.resolution_x = 900
scene.render.resolution_y = 680
scene.render.resolution_percentage = 100

shots = {
    "port": ((-10, -7, 5.3), (0, -0.35, 1.6)),
    "bow": ((0, -11, 5.1), (0, -0.25, 1.6)),
    "stern": ((6, 8, 5.3), (0, -0.25, 1.7)),
}


def render(view, frame, name):
    position, target = shots[view]
    camera.location = position
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.frame_set(frame)
    scene.render.filepath = str(OUT / name)
    bpy.ops.render.render(write_still=True)


scene.frame_set(0)
before = world_bounds(boat)
assert 6.2 < dimensions(before)[1] < 6.4, before
for frame in (0, 24):
    render("port", frame, f"before_port_{frame:02d}.png")

# Uniform horizontal enlargement keeps the measured deck height and the
# two fishermen's foot positions unchanged. The original R2 blend is intact.
boat.scale.x *= SCALE
boat.scale.y *= SCALE
for board in floorboards:
    board.location.x *= SCALE
    board.location.y *= SCALE
    board.scale.x *= SCALE
    board.scale.y *= SCALE
scene.frame_set(0)
after = world_bounds(boat)
assert 9.0 < dimensions(after)[1] < 9.3, after

# The throw must still clear the new bow. Keep the initial net-in-hand keys.
for frame, y, height in ((24, -5.45, 0.63), (36, -6.15, 0.045), (64, -6.15, 0.045)):
    scene.frame_set(frame)
    net.location = (-0.40, y, height)
    net.keyframe_insert(data_path="location", frame=frame)

# Refit the recovery line at quarter-frames to the unchanged hand action and
# revised net path, including the interpolation between keyed phases.
cord.animation_data_clear()
cord.rotation_mode = "QUATERNION"
for quarter in range(257):
    frame = quarter / 4
    scene.frame_set(quarter // 4, subframe=(quarter % 4) / 4)
    hand = caster.matrix_world @ caster.pose.bones["hand_r"].head
    direction = net.location - hand
    cord.location = hand
    cord.rotation_quaternion = direction.to_track_quat("Z", "Y") if direction.length > 0.001 else (1, 0, 0, 0)
    cord.scale = (1, 1, max(0.001, direction.length))
    for path in ("location", "rotation_quaternion", "scale"):
        cord.keyframe_insert(data_path=path, frame=frame)

for view, frames in (("port", (0, 24, 52)), ("bow", (24,)), ("stern", (24,))):
    for frame in frames:
        render(view, frame, f"larger_{view}_{frame:02d}.png")

report = {
    "status": "PROPOSED_3D_ONLY",
    "source": "fishing_boat_work_r2.blend",
    "horizontal_scale_factor": SCALE,
    "hull_bounds_before_m": before,
    "hull_bounds_after_m": after,
    "hull_dimensions_before_m": dimensions(before),
    "hull_dimensions_after_m": dimensions(after),
    "crew_count": 2,
    "crew_action": caster.animation_data.action.name,
    "floorboards": len(floorboards),
    "note": "All boat mesh components and boards scale in XY; no crew mesh, rig or action changed. No game art installed.",
}
(OUT / "measurements.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
scene.frame_set(0)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(REVIEW / "fishing_boat_work_r3.blend"), compress=True)
print("FISHING_BOAT_SCALE_R3", json.dumps(report), flush=True)
