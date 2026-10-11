"""Match the R9 standing preview camera/light/sample setup on the R7 source."""

from pathlib import Path

import bpy
from mathutils import Vector

review = Path(__file__).resolve().parents[1] / "fishing" / "review"
scene = bpy.context.scene
assert bpy.data.objects.get("Male_Peasant_Body") is not None
scene.frame_set(15)
scene.render.engine = "CYCLES"
scene.cycles.samples = 24
scene.render.resolution_x = scene.render.resolution_y = 560
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
camera = scene.camera
camera.data.ortho_scale = 2.5
for label, position in (
    ("front", (0, -4.2, 1.75)),
    ("threequarter", (3.1, -4.1, 2)),
):
    camera.location = position
    camera.rotation_euler = (Vector((0, 0, 1.05)) - camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = str(review / f"fisherman_outfit_r9_baseline_{label}.png")
    bpy.ops.render.render(write_still=True)
