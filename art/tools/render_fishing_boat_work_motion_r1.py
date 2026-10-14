"""Render and package the R1 boat/net-cast 3D motion from its review blend."""

import os
from pathlib import Path

import bpy
from mathutils import Vector


round_name = os.environ.get("FISHING_BOAT_REVIEW_ROUND", "r1")
assert round_name in {"r1", "r2"}
OUT = Path(__file__).resolve().parents[1] / "fishing" / f"boat_work_{round_name}"
OUT.mkdir(parents=True, exist_ok=True)
scene = bpy.context.scene
assert bpy.data.objects.get("Net_Caster_R12") is not None
assert bpy.data.objects.get("Cast_Net_R1") is not None
assert bpy.data.objects.get("Icosphere.001_SecondCrew") is None
scene.render.engine = "CYCLES"
scene.cycles.samples = 8
scene.cycles.use_denoising = True
scene.render.threads_mode = "FIXED"
scene.render.threads = 4
scene.render.resolution_x = 480
scene.render.resolution_y = 400
scene.render.resolution_percentage = 100
camera = scene.camera
camera.data.type = "ORTHO"
camera.data.ortho_scale = 8.6
camera.location = (-10, -7, 5.3)
camera.rotation_euler = (Vector((0, -0.35, 1.6)) - camera.location).to_track_quat("-Z", "Y").to_euler()

for frame in range(0, 65, 4):
    scene.frame_set(frame)
    scene.render.filepath = str(OUT / f"motion_{frame:02d}.png")
    bpy.ops.render.render(write_still=True)
print("BOAT_MOTION_FRAMES", 17)
