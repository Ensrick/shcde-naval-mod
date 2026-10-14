"""R2 audition: reduce the UAL2 throw's boat-deck kneel without hand posing.

Run with fishing_boat_work_r1.blend open. Source body and first-pass scene stay
unchanged; only the copied action's root/lower-body motion and hand-bound prop
trajectory are adjusted, then rendered for separate review.
"""

import json
import math
import os
from pathlib import Path

import bpy
from mathutils import Vector


FISHING = Path(__file__).resolve().parents[1] / "fishing"
OUT = FISHING / "boat_work_r2"
OUT.mkdir(parents=True, exist_ok=True)
scene = bpy.context.scene
rig = bpy.data.objects["Net_Caster_R12"]
net = bpy.data.objects["Cast_Net_R1"]
rope = bpy.data.objects["Net_Recovery_Cord"]
source_action = rig.animation_data.action
assert source_action.name == "Fishing_Net_Cast_R1_UAL2_OverhandThrow"
action = source_action.copy()
action.name = "Fishing_Net_Cast_R2_Planted_Lower_Body"
action.use_fake_user = True
rig.animation_data.action = action

lower = ("thigh_", "calf_", "foot_", "ball_")
weights = {"root": 0.70, "pelvis": 0.78}
weights.update({bone.name: 0.70 for bone in rig.pose.bones if bone.name.startswith(lower)})
scene.frame_set(0)
rest = {name: (rig.pose.bones[name].location.copy(),
               rig.pose.bones[name].rotation_quaternion.copy()) for name in weights}

# Apply each original full-body frame, then blend only gross lower-body motion
# toward its own starting stance. Do not key any finger, wrist, or elbow edit.
for frame in range(65):
    scene.frame_set(frame)
    for name, amount in weights.items():
        bone = rig.pose.bones[name]
        position, rotation = rest[name]
        bone.location = bone.location.lerp(position, amount)
        bone.rotation_quaternion = bone.rotation_quaternion.slerp(rotation, amount)
        bone.keyframe_insert(data_path="location", frame=frame)
        bone.keyframe_insert(data_path="rotation_quaternion", frame=frame)

# Bind the small bundled net to the newly evaluated hand until release.
for frame in (0, 6, 12):
    scene.frame_set(frame)
    hand = rig.matrix_world @ rig.pose.bones["hand_r"].head
    net.location = hand + Vector((0, 0, -0.05))
    net.keyframe_insert(data_path="location", frame=frame)
rope.animation_data_clear()
rope.rotation_mode = "QUATERNION"
for quarter in range(257):
    frame = quarter / 4
    scene.frame_set(quarter // 4, subframe=(quarter % 4) / 4)
    hand = rig.matrix_world @ rig.pose.bones["hand_r"].head
    direction = net.location - hand
    rope.location = hand
    rope.rotation_quaternion = direction.to_track_quat("Z", "Y") if direction.length > 0.001 else (1, 0, 0, 0)
    rope.scale = (1, 1, max(0.001, direction.length))
    for path in ("location", "rotation_quaternion", "scale"):
        rope.keyframe_insert(data_path=path, frame=frame)

camera = scene.camera
camera.data.type = "ORTHO"
camera.data.ortho_scale = 8.6
scene.render.engine = "CYCLES"
scene.cycles.samples = 12
scene.cycles.use_denoising = True
scene.render.threads_mode = "FIXED"
scene.render.threads = 4
scene.render.resolution_x = 720
scene.render.resolution_y = 600
scene.render.resolution_percentage = 100
shots = {
    "port": ((-10, -7, 5.3), (0, -0.35, 1.6)),
    "bow": ((0, -11, 5.1), (0, -0.25, 1.6)),
    "stern": ((6, 8, 5.3), (0, -0.25, 1.7)),
}
samples = {}
for view, (position, target) in shots.items():
    camera.location = position
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    frames = (0, 12, 24, 36, 52, 64) if view == "port" else (24,)
    for frame in frames:
        scene.frame_set(frame)
        hand = rig.matrix_world @ rig.pose.bones["hand_r"].head
        left_foot = rig.matrix_world @ rig.pose.bones["foot_l"].head
        right_foot = rig.matrix_world @ rig.pose.bones["foot_r"].head
        samples[f"{view}_{frame:02d}"] = {
            "hand_r": list(map(lambda x: round(x, 4), hand)),
            "foot_l_z": round(left_foot.z, 4),
            "foot_r_z": round(right_foot.z, 4),
        }
        if not os.environ.get("FISHING_BOAT_R2_SKIP_RENDER"):
            scene.render.filepath = str(OUT / f"{view}_{frame:02d}.png")
            bpy.ops.render.render(write_still=True)

(OUT / "measurements.json").write_text(json.dumps({"blend": weights, "samples": samples}, indent=2), encoding="utf-8")
scene.frame_set(0)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(FISHING / "review" / "fishing_boat_work_r2.blend"), compress=True)
print("FISHING_CAST_R2", len(samples), "views")
