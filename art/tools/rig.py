"""Sprite camera, render settings and lights for the naval placeholders (Blender 4.4, --background).

Mirrors shcde-byzantine-mod art/hoplite/sprites/render_sprites.py (Camera, setup_render, setup_lights) with the
values of its sprite_config.json: orthographic, 30 deg down from -Y, 57.37 px per metre, the ground origin on a
whole pixel. The byzantine file is only read; nothing is imported from it. Our canvas and pivot are per asset.
"""
import math

import bpy
import numpy as np
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Vector


class Camera:
    def __init__(self, cfg, canvas, pivot):
        scene = bpy.context.scene
        cc = cfg["camera"]
        self.W, self.H = canvas
        self.px, self.py = pivot                      # from the bottom-left, like the byzantine config
        self.ppm = cfg["px_per_m"]
        e = math.radians(cc["elevation_deg"])
        self.d = Vector((0.0, math.cos(e), -math.sin(e)))
        self.up = Vector((0.0, math.sin(e), math.cos(e)))
        self.right = Vector((1.0, 0.0, 0.0))
        self.ground = Vector((0.0, 0.0, cfg["ground_z"]))
        self.loc = (self.ground - self.right * ((self.px - self.W / 2) / self.ppm)
                    - self.up * ((self.py - self.H / 2) / self.ppm) - self.d * cc["distance_m"])
        cam = bpy.data.objects.get("Sprite_Camera")
        if cam is None:
            cam = bpy.data.objects.new("Sprite_Camera", bpy.data.cameras.new("Sprite_Camera"))
            scene.collection.objects.link(cam)
        cam.data.type = "ORTHO"
        cam.data.sensor_fit = "AUTO"
        cam.data.ortho_scale = max(self.W, self.H) / self.ppm
        cam.data.shift_x = cam.data.shift_y = 0.0
        cam.data.clip_start, cam.data.clip_end = 0.1, 2.0 * cc["distance_m"]
        cam.location = self.loc
        cam.rotation_euler = self.d.to_track_quat("-Z", "Y").to_euler()
        scene.camera = cam
        scene.render.resolution_x, scene.render.resolution_y = self.W, self.H
        bpy.context.view_layer.update()
        self.cam = cam
        m = cam.matrix_world.to_3x3()
        assert (m.col[0] - self.right).length < 1e-6 and (m.col[1] - self.up).length < 1e-6, "camera axes"
        x, y, _z = world_to_camera_view(scene, cam, self.ground)
        self.pivot_check = [x * self.W, y * self.H]
        assert abs(self.pivot_check[0] - self.px) < 1e-3 and abs(self.pivot_check[1] - self.py) < 1e-3, \
            ("pivot does not land on its pixel", self.pivot_check)
        self.R, self.U, self.C = np.array(self.right), np.array(self.up), np.array(self.loc)

    def to_px(self, pts):
        """World points (N, 3) -> pixel coords (N, 2), x from the left, y from the TOP."""
        rel = pts - self.C
        x = self.W / 2 + (rel @ self.R) * self.ppm
        y = self.H - (self.H / 2 + (rel @ self.U) * self.ppm)
        return np.stack([x, y], axis=1)

    def info(self):
        return {"type": "ORTHO", "elevation_deg": 30.0, "looks_from": "-Y", "px_per_m": self.ppm,
                "ortho_scale_m": round(self.cam.data.ortho_scale, 9), "canvas": [self.W, self.H],
                "pivot_px_bottom_left": [self.px, self.py], "pivot_px_top_left": [self.px, self.H - self.py],
                "pivot_projected_check": [round(v, 6) for v in self.pivot_check],
                "location_m": [round(v, 6) for v in self.loc], "view_dir": [round(v, 6) for v in self.d]}


def setup_render(cfg, samples=None):
    scene = bpy.context.scene
    r, c = cfg["render"], scene.cycles
    scene.render.engine = "CYCLES"
    c.device = "CPU"
    c.samples = samples or r["samples"]
    c.use_adaptive_sampling = r["adaptive_sampling"]
    c.use_denoising = r["denoise"]
    c.filter_width = r["filter_width"]
    c.seed = r["seed"]
    c.use_animated_seed = False
    scene.render.threads_mode = "FIXED"
    scene.render.threads = r["threads"]
    scene.render.film_transparent = True
    scene.render.use_compositing = False
    scene.render.use_sequencer = False
    scene.render.resolution_percentage = 100
    scene.render.pixel_aspect_x = scene.render.pixel_aspect_y = 1.0
    s = scene.render.image_settings
    s.file_format, s.color_mode, s.color_depth, s.compression = "PNG", "RGBA", "8", 15
    scene.display_settings.display_device = "sRGB"
    set_view(r["view_transform"])


def set_view(transform):
    vs = bpy.context.scene.view_settings
    vs.view_transform = transform
    vs.look = "None"
    vs.exposure, vs.gamma = 0.0, 1.0
    vs.use_curve_mapping = False


def setup_lights(cfg):
    """hoplite-b key and fill (disk area lights aimed at the target) and world."""
    scene = bpy.context.scene
    lcfg = cfg["lighting"]
    target = Vector(lcfg["target_m"])
    for role in ("key", "fill"):
        spec = lcfg[role]
        name = f"Sprite_{role.capitalize()}"
        obj = bpy.data.objects.new(name, bpy.data.lights.new(name, "AREA"))
        scene.collection.objects.link(obj)
        obj.data.shape, obj.data.size = "DISK", spec["size_m"]
        obj.data.energy = spec["energy_w"]
        obj.location = target + Vector(spec["offset_m"])
        obj.rotation_euler = (target - obj.location).to_track_quat("-Z", "Y").to_euler()
    world = bpy.data.worlds.new("Sprite_World")
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (*lcfg["world"]["color"], 1.0)
    bg.inputs["Strength"].default_value = lcfg["world"]["strength"]
    scene.world = world
