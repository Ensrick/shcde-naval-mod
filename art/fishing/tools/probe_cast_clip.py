"""Headless Quaternius OverhandThrow compatibility and pose probe for R12.

Loaded R12 standing scene is the first Blender argument. Output directory is
the argument after --. Writes only temporary views and a compact bone audit.
"""

import json
import sys
from pathlib import Path

import bpy
from mathutils import Vector


root = Path(__file__).resolve().parents[2]
args = sys.argv[sys.argv.index("--") + 1 :]
out = Path(args[0]).resolve()
clip_name = args[1] if len(args) > 1 else "OverhandThrow"
library = args[2] if len(args) > 2 else "UAL2_Standard.glb"
out.mkdir(parents=True, exist_ok=True)
rig = bpy.data.objects["Fisherman_CC0_Rig"]
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=str(root / "fishing" / "assets" / "quaternius" / library))
for obj in set(bpy.data.objects) - before:
    obj.hide_render = True
action = bpy.data.actions[clip_name]
rig.animation_data_create()
rig.animation_data.action = action
rig.animation_data.action_slot = action.slots[0]

scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 12
scene.render.resolution_x = scene.render.resolution_y = 400
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
camera = scene.camera
camera.location = (3.3, -5.0, 2.1)
camera.rotation_euler = (Vector((0, 0, 1.1)) - camera.location).to_track_quat("-Z", "Y").to_euler()
camera.data.ortho_scale = 2.7

audit = []
duration = round(action.frame_range[1])
for frame in (0, round(duration * 0.25), round(duration * 0.5), round(duration * 0.75), duration):
    scene.frame_set(frame)
    poses = {}
    for name in ("root", "pelvis", "upperarm_r", "lowerarm_r", "hand_r", "hand_l", "foot_r", "foot_l"):
        bone = rig.pose.bones[name]
        point = rig.matrix_world @ bone.matrix.translation
        poses[name] = [round(float(v), 4) for v in point]
    audit.append({"frame": frame, "bones": poses})
    scene.render.filepath = str(out / f"throw_{frame:02d}.png")
    bpy.ops.render.render(write_still=True)
(out / "bone_audit.json").write_text(json.dumps(audit, indent=2), encoding="utf-8")
print("CAST_PROBE", json.dumps({"action": action.name, "frames": [r["frame"] for r in audit]}))
