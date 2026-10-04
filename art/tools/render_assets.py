"""Render the naval placeholder sprites (headless Blender 4.4). Nothing is saved as .blend; the scene is built
from art/models/*.py every run.

Per asset, under art/out/<asset>/raw/:
  <key>.png          beauty (Cycles, hoplite-b lights, team region neutral grey)
  <key>_team.png     team pass (Raw view: team region white, everything else black, alpha as beauty)
  <key>.shadow.npz   posed meshes sheared onto the ground in pixel coords (pts32 = px x 32, tris)
  frames.json        camera, canvas, pivot and one record per frame
finish_sprites.py (system Python) then writes the finished frames, masks and the contact sheets.

  blender --background -t 2 --factory-startup --python-exit-code 1 --python art/tools/render_assets.py -- \
      --assets ship_dromon bld_dock [--samples 16] [--keys ...]
"""
import argparse
import json
import math
import sys
import time
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ART = HERE.parent
sys.path[:0] = [str(HERE), str(ART / "models")]

import bpy  # noqa: E402
import numpy as np  # noqa: E402

import buildings  # noqa: E402
import kit  # noqa: E402
import rig  # noqa: E402
import ships  # noqa: E402

PHASES = range(5)                     # 0 idle, 1-4 bob / oar loop


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--assets", nargs="+", required=True)
    ap.add_argument("--out", type=Path, default=ART / "out")
    ap.add_argument("--samples", type=int)
    ap.add_argument("--keys", nargs="*")
    return ap.parse_args(argv)


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.lights, bpy.data.cameras, bpy.data.worlds):
        for d in list(coll):
            coll.remove(d)
    kit._MATS.clear()


def water_holdout(cfg):
    """Holdout plane at the waterline: whatever is below the water (hull bottom, piles, oar blades) renders
    transparent, as the game's own water is drawn under the sprite."""
    m = bpy.data.materials.new("Water_Holdout")
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(nt.nodes.new("ShaderNodeHoldout").outputs[0], out.inputs["Surface"])
    s = 40.0
    return kit.mesh("Water_Holdout", [(-s, -s, cfg["water_z"]), (s, -s, cfg["water_z"]), (s, s, cfg["water_z"]),
                                      (-s, s, cfg["water_z"])], [(0, 1, 2, 3)], m)


class Passes:
    """Swap every material for the team pass (white emission on team faces, black elsewhere) and back."""

    def __init__(self):
        self.white = self._emit("Pass_White", 1.0)
        self.black = self._emit("Pass_Black", 0.0)
        self.saved = {}

    @staticmethod
    def _emit(name, v):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        for n in list(nt.nodes):
            nt.nodes.remove(n)
        e = nt.nodes.new("ShaderNodeEmission")
        e.inputs["Color"].default_value = (v, v, v, 1)
        e.inputs["Strength"].default_value = 1.0
        nt.links.new(e.outputs[0], nt.nodes.new("ShaderNodeOutputMaterial").inputs["Surface"])
        return m

    def team(self):
        for me in bpy.data.meshes:
            if me.name == "Water_Holdout":
                continue
            self.saved[me.name] = list(me.materials)
            for i, m in enumerate(me.materials):
                me.materials[i] = self.white if m.name.startswith("team") else self.black

    def restore(self):
        for name, mats in self.saved.items():
            me = bpy.data.meshes[name]
            for i, m in enumerate(mats):
                me.materials[i] = m
        self.saved = {}


def shadow_geometry(cam, cfg):
    shear, gz = cfg["shadow"]["shear"], cfg["ground_z"]
    dg = bpy.context.evaluated_depsgraph_get()
    body, pts, tris, off = [], [], [], 0
    for o in bpy.data.objects:
        if o.type != "MESH" or o.name == "Water_Holdout":
            continue
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        co = np.empty(len(me.vertices) * 3)
        me.vertices.foreach_get("co", co)
        m = np.array(ev.matrix_world)
        world = co.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3]
        me.calc_loop_triangles()
        t = np.empty(len(me.loop_triangles) * 3, dtype=np.int32)
        me.loop_triangles.foreach_get("vertices", t)
        above = world[world[:, 2] >= cfg["water_z"] - 1e-6]
        if len(above):
            body.append(above)
        z = np.maximum(0.0, world[:, 2] - gz)
        g = np.stack([world[:, 0] + shear[0] * z, world[:, 1] + shear[1] * z, np.full(len(world), gz)], axis=1)
        pts.append(cam.to_px(g))
        tris.append(t.reshape(-1, 3) + off)
        off += len(world)
        ev.to_mesh_clear()
    return cam.to_px(np.vstack(body)), np.vstack(pts), np.vstack(tris)


def render(path):
    bpy.context.scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)
    assert path.is_file(), path


def run_asset(name, cfg, args):
    a = cfg["assets"][name]
    clear_scene()
    rig.setup_render(cfg, args.samples)
    cam = rig.Camera(cfg, a["canvas"], a["pivot_px"])
    rig.setup_lights(cfg)
    water_holdout(cfg)
    if a["kind"] == "ship":
        root, bob, oars = ships.BUILDERS[name]()
        frames = [(p, f) for p in PHASES for f in range(cfg["facings"])]
    else:
        buildings.BUILDERS[name]()
        root, bob, oars, frames = None, None, [], [(0, None)]
    passes = Passes()
    out = args.out / name / "raw"
    out.mkdir(parents=True, exist_ok=True)
    records, clipped = [], []
    t0 = time.time()
    for phase, facing in frames:
        key = f"p{phase}_f{facing}" if facing is not None else "idle"
        if args.keys and key not in args.keys:
            continue
        if root is not None:
            root.rotation_euler.z = math.radians((3 - facing) * 45)
            ships.pose(bob, oars, phase)
        bpy.context.view_layer.update()
        body, pts, tris = shadow_geometry(cam, cfg)
        np.savez_compressed(out / f"{key}.shadow.npz", pts32=np.round(pts * 32).astype(np.int32), tris=tris)
        x0, y0 = body.min(axis=0)
        x1, y1 = body.max(axis=0)
        if x0 < 2 or y0 < 2 or x1 > cam.W - 2 or y1 > cam.H - 2:
            clipped.append((key, [round(float(v), 1) for v in (x0, y0, x1, y1)]))
        rig.set_view(cfg["render"]["view_transform"])
        render(out / f"{key}.png")
        passes.team()
        rig.set_view("Raw")
        render(out / f"{key}_team.png")
        passes.restore()
        records.append({"key": key, "phase": phase, "facing": facing,
                        "bounds_px": [round(float(v), 2) for v in (x0, y0, x1, y1)]})
        print(f"## {name} {key} {time.time() - t0:.1f}s", flush=True)
    man = {"schema": "naval_placeholder_raw/1", "asset": name, "kind": a["kind"], "camera": cam.info(),
           "footprint_tiles": a["footprint_tiles"], "water_rows": a.get("water_rows", 0),
           "tile_px": [cfg["tile"]["screen_w_px"], cfg["tile"]["screen_h_px"]], "shadow": cfg["shadow"],
           "mask": cfg["mask"], "samples": bpy.context.scene.cycles.samples, "blender": bpy.app.version_string,
           "clipped": clipped, "frames": records, "written": time.strftime("%Y-%m-%d %H:%M:%S")}
    (out / "frames.json").write_text(json.dumps(man, indent=1), encoding="utf-8")
    if clipped:
        print("## CLIPS", name, clipped[:10], flush=True)


def main():
    args = parse()
    cfg = json.loads((ART / "sprite_config.json").read_text(encoding="utf-8"))
    for name in args.assets:
        run_asset(name, cfg, args)


if __name__ == "__main__":
    main()
