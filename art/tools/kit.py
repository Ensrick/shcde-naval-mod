"""Low-poly building blocks for the placeholder models: flat materials, boxes, cylinders, lofted hulls.

Every object is flat-shaded with one plain colour. Materials whose name starts with "team" are the team-colour
region: they render neutral grey (neutral_albedo) in the beauty pass and red in the mask pass.
"""
import math

import bpy
from mathutils import Euler, Vector

_MATS = {}
NEUTRAL = 0.70


def mat(name, rgb=None):
    if name in _MATS:
        return _MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    col = (NEUTRAL, NEUTRAL, NEUTRAL) if name.startswith("team") else rgb
    bsdf.inputs["Base Color"].default_value = (*col, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.85
    _MATS[name] = m
    return m


def link(obj, parent=None):
    bpy.context.scene.collection.objects.link(obj)
    if parent is not None:
        obj.parent = parent
    return obj


def empty(name, parent=None, loc=(0, 0, 0), rot=(0, 0, 0)):
    e = bpy.data.objects.new(name, None)
    e.location, e.rotation_euler = loc, rot
    return link(e, parent)


def mesh(name, verts, faces, material, parent=None, loc=(0, 0, 0), rot=(0, 0, 0), face_mats=None, extra=()):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], [tuple(f) for f in faces])
    me.update()
    me.materials.append(material)
    for m in extra:
        me.materials.append(m)
    if face_mats:
        for p, i in zip(me.polygons, face_mats):
            p.material_index = i
    for p in me.polygons:
        p.use_smooth = False
    o = bpy.data.objects.new(name, me)
    o.location, o.rotation_euler = loc, rot
    return link(o, parent)


def box(name, size, loc, material, parent=None, rot=(0, 0, 0)):
    x, y, z = (s / 2 for s in size)
    v = [(-x, -y, -z), (x, -y, -z), (x, y, -z), (-x, y, -z), (-x, -y, z), (x, -y, z), (x, y, z), (-x, y, z)]
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return mesh(name, v, f, material, parent, loc, rot)


def cyl(name, r, depth, loc, material, parent=None, rot=(0, 0, 0), n=8, r2=None):
    """Cylinder (or cone frustum with r2) along local Z, centred on loc."""
    r2 = r if r2 is None else r2
    v = [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), -depth / 2) for i in range(n)]
    v += [(r2 * math.cos(2 * math.pi * i / n), r2 * math.sin(2 * math.pi * i / n), depth / 2) for i in range(n)]
    f = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    f += [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
    return mesh(name, v, f, material, parent, loc, rot)


def rod(name, a, b, r, material, parent=None, n=6):
    """Cylinder between two points (local to parent)."""
    a, b = Vector(a), Vector(b)
    d = b - a
    o = cyl(name, r, d.length, (a + b) / 2, material, parent, n=n)
    o.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    return o


def hull(name, length, stations, side_mat, deck_mat, parent=None):
    """Lofted hull, bow at -Y. stations: (t 0..1 bow->stern, half_beam, deck_z, keel_z, flare 0..1).
    Each ring: gunwale, waterline shoulder, bilge, keel. Returns the object and the gunwale points."""
    rings, gun = [], []
    for t, hb, dz, kz, flare in stations:
        y = -length / 2 + t * length
        hb = max(hb, 0.015)
        sh = hb * (0.78 + 0.18 * flare)
        ring = [(-hb, y, dz), (-sh, y, 0.05), (-hb * 0.45, y, kz * 0.7), (0.0, y, kz),
                (hb * 0.45, y, kz * 0.7), (sh, y, 0.05), (hb, y, dz)]
        rings.append(ring)
        gun.append(((-hb, y, dz), (hb, y, dz)))
    n = len(rings[0])
    verts = [p for r in rings for p in r]
    faces, fm = [], []
    for i in range(len(rings) - 1):
        a, b = i * n, (i + 1) * n
        for k in range(n - 1):
            faces.append((a + k, b + k, b + k + 1, a + k + 1))
            fm.append(0)
        faces.append((a + n - 1, b + n - 1, b, a))        # deck: starboard gunwale -> port gunwale
        fm.append(1)
    faces.append(tuple(range(n - 1, -1, -1)))           # bow cap
    fm.append(0)
    last = (len(rings) - 1) * n
    faces.append(tuple(range(last, last + n)))          # stern cap
    fm.append(0)
    o = mesh(name, verts, faces, side_mat, parent, face_mats=fm, extra=(deck_mat,))
    return o, gun


def sail(name, pts, material, parent=None, belly=(0, 0, 0)):
    """Flat or bellied sail from 3 or 4 corner points; a centre vertex pushed by belly gives it volume."""
    c = sum((Vector(p) for p in pts), Vector()) / len(pts) + Vector(belly)
    verts = [tuple(p) for p in pts] + [tuple(c)]
    ci = len(pts)
    faces = [(i, (i + 1) % len(pts), ci) for i in range(len(pts))]
    return mesh(name, verts, faces, material, parent)


def tile_frame(tiles_x, tiles_y, s):
    """Offsets of a tiles_x by tiles_y footprint in its own axes (x along one tile axis), centred on 0."""
    return -tiles_x * s / 2, -tiles_y * s / 2


def rot_z(deg):
    return Euler((0, 0, math.radians(deg)))
