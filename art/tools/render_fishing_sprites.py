"""Render five staffed Iolla boat frames from the licensed source blend.

Run headlessly with fishing_source_review.blend open. This deliberately reuses
the naval camera, lighting, shadow and mask pipeline; it never modifies source
assets or the game. Use --keys p0_f3 for a single preview frame.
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
sys.path.insert(0, str(HERE))
import bpy  # noqa: E402
import numpy as np  # noqa: E402
import render_assets as common  # noqa: E402


def parse():
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument('--samples', type=int, default=16)
    p.add_argument('--keys', nargs='*')
    return p.parse_args(args)


def setup_crew():
    rig = bpy.data.objects['Fisherman_CC0_Rig']
    originals = [o for o in bpy.data.objects if o.parent == rig and
                 o.type == 'MESH' and not o.name.startswith('Icosphere')]
    for index, (x, y, turn) in enumerate([(-.31, -.62, -.15), (.31, .16, .12),
                                          (-.30, .96, -.10), (.31, 1.75, .08)], start=2):
        copy = rig.copy()
        copy.data = rig.data.copy()
        copy.name = 'Fisherman_CC0_Rig_%02d' % index
        bpy.context.scene.collection.objects.link(copy)
        copy.location = (x, y, .20)
        copy.rotation_euler.z = math.pi + turn
        for source in originals:
            mesh = source.copy()
            mesh.data = source.data.copy()
            mesh.name = '%s_Crew%02d' % (source.name, index)
            bpy.context.scene.collection.objects.link(mesh)
            mesh.parent = copy
            mesh.matrix_parent_inverse.identity()
            for mod in mesh.modifiers:
                if mod.type == 'ARMATURE':
                    mod.object = copy
    for o in list(bpy.data.objects):
        if o.name.startswith('Icosphere'):
            bpy.data.objects.remove(o, do_unlink=True)
    root = bpy.data.objects.new('Fishing_Boat_and_Crew', None)
    bpy.context.scene.collection.objects.link(root)
    for o in list(bpy.data.objects):
        if o != root and o.parent is None and o.type in {'MESH', 'ARMATURE'}:
            o.parent = root
            o.matrix_parent_inverse.identity()
    return root


def main():
    args = parse()
    if 'Iolla_Hull_Rigging_Sail_Source' not in bpy.data.objects:
        raise RuntimeError('Open the approved fishing_source_review.blend first')
    cfg = json.loads((ART / 'sprite_config.json').read_text(encoding='utf-8'))
    asset = cfg['assets']['ship_fishing']
    for o in list(bpy.data.objects):
        if o.type in {'LIGHT', 'CAMERA'} or o.name == 'Preview_Water':
            bpy.data.objects.remove(o, do_unlink=True)
    root = setup_crew()
    common.rig.setup_render(cfg, args.samples)
    cam = common.rig.Camera(cfg, asset['canvas'], asset['pivot_px'])
    common.rig.setup_lights(cfg)
    common.water_holdout(cfg)
    passes = common.Passes()
    out = ART / 'out' / 'ship_fishing' / 'raw'
    out.mkdir(parents=True, exist_ok=True)
    records, clipped = [], []
    t0 = time.time()
    for phase in range(5):
        for facing in range(8):
            key = 'p%d_f%d' % (phase, facing)
            if args.keys and key not in args.keys:
                continue
            root.rotation_euler.z = math.radians((3 - facing) * 45)
            root.rotation_euler.x = [0.0, -.012, 0.0, .012, 0.0][phase]
            root.location.z = [0.0, .018, .033, .018, 0.0][phase]
            bpy.context.view_layer.update()
            body, pts, tris = common.shadow_geometry(cam, cfg)
            np.savez_compressed(out / (key + '.shadow.npz'),
                                pts32=np.round(pts * 32).astype(np.int32), tris=tris)
            x0, y0 = body.min(axis=0)
            x1, y1 = body.max(axis=0)
            bounds = [round(float(v), 2) for v in (x0, y0, x1, y1)]
            if x0 < 2 or y0 < 2 or x1 > cam.W - 2 or y1 > cam.H - 2:
                clipped.append((key, bounds))
            common.rig.set_view(cfg['render']['view_transform'])
            common.render(out / (key + '.png'))
            passes.team()
            common.rig.set_view('Raw')
            common.render(out / (key + '_team.png'))
            passes.restore()
            records.append({'key':key, 'phase':phase, 'facing':facing, 'bounds_px':bounds})
            print('## ship_fishing %s %.1fs bounds %s' % (key, time.time()-t0, bounds), flush=True)
    man = {'schema':'naval_placeholder_raw/1','asset':'ship_fishing','kind':'ship',
           'camera':cam.info(),'footprint_tiles':asset['footprint_tiles'],'water_rows':0,
           'tile_px':[cfg['tile']['screen_w_px'],cfg['tile']['screen_h_px']],
           'shadow':cfg['shadow'],'mask':cfg['mask'],'samples':args.samples,
           'blender':bpy.app.version_string,'clipped':clipped,'frames':records,
           'source':'art/fishing/review/fishing_source_review.blend; Iolla CC BY 4.0; Quaternius CC0'}
    (out / 'frames.json').write_text(json.dumps(man,indent=1),encoding='utf-8')
    if clipped: print('## CLIPS',clipped[:10],flush=True)


if __name__ == '__main__':
    main()
