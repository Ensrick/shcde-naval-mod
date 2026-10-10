"""Render the saved mackerel carry proposal at game speed for author review."""
from pathlib import Path

import bpy
from mathutils import Vector


review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
scene = bpy.context.scene
assert len([o for o in bpy.data.objects if o.name.startswith('Randibu_Mackerel_Tub_')]) == 14
camera = scene.camera
camera.location = (3.1, -4.1, 2.0)
camera.rotation_euler = (Vector((0, -.1, 1.05))-camera.location).to_track_quat('-Z','Y').to_euler()
camera.data.ortho_scale = 2.5
scene.render.engine = 'CYCLES'
scene.cycles.samples = 12
scene.render.resolution_x = scene.render.resolution_y = 320
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
for frame in range(0, 60, 5):
    scene.frame_set(frame)
    scene.render.filepath = str(review / f'mackerel_r7_final_{frame:02d}.png')
    bpy.ops.render.render(write_still=True)
print('MACKEREL_R7_LOOP_FRAMES', 12)
