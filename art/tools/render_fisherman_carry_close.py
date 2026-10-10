"""Render close front/side proof views of the open hand and carried vessel."""
from pathlib import Path
import os
import bpy
from mathutils import Vector

scene = bpy.context.scene
camera = scene.camera
scene.cycles.samples = int(os.environ.get('FISH_TUB_CLOSE_SAMPLES', '12'))
scene.render.resolution_percentage = 85
camera.data.ortho_scale = 1.0
scene.frame_set(30)
review = Path(__file__).resolve().parents[1] / 'fishing' / 'review'
name = Path(bpy.data.filepath).stem
for angle, location in (('front',(0,-3.0,1.6)), ('side',(3.0,-.1,1.6))):
    if os.environ.get('FISH_TUB_CLOSE_VIEW') not in (None, angle):
        continue
    camera.location = location
    camera.rotation_euler = (Vector((0,-.1,1.15))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath = str(review/f'{name}_hands_{angle}.png')
    bpy.ops.render.render(write_still=True)
