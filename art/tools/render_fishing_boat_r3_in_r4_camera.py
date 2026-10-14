"""Render R3 unchanged from the fixed R4 review camera for honest comparison."""

from pathlib import Path

import bpy
from mathutils import Vector


out = Path(__file__).resolve().parents[1] / "fishing" / "boat_work_r4"
out.mkdir(parents=True, exist_ok=True)
scene = bpy.context.scene
assert bpy.data.objects["Net_Caster_R12"].animation_data.action.name == "Fishing_Net_Cast_R2_Planted_Lower_Body"
camera = scene.camera
camera.data.type = "ORTHO"
camera.data.ortho_scale = 16.8
camera.location = (-20, -16, 10.5)
camera.rotation_euler = (Vector((0, -0.9, 2.1)) - camera.location).to_track_quat("-Z", "Y").to_euler()
scene.render.engine = "CYCLES"
scene.cycles.samples = 12
scene.cycles.use_denoising = True
scene.render.threads_mode = "FIXED"
scene.render.threads = 4
scene.render.resolution_x = 1100
scene.render.resolution_y = 760
scene.render.resolution_percentage = 100
scene.frame_set(0)
scene.render.filepath = str(out / "before_r3_port_00.png")
bpy.ops.render.render(write_still=True)
print("FISHING_BOAT_R3_R4_SAME_CAMERA", scene.render.filepath, flush=True)
