"""Placeholder ships: Byzantine dromon, Arabic dhow (qarib), Crusader cog. Bow along -Y, waterline z = 0.

All three sit in a 3 x 6 tile class (tile side 0.789 m at the sprite scale: 2.37 m beam incl. oars, 4.73 m long).
Structure: Turntable (facing) -> Bob (idle bob / pitch / roll) -> parts. Oars hang from pivot empties.
"""
import math

from mathutils import Vector

import kit

WOOD_DARK = (0.22, 0.13, 0.07)
WOOD = (0.42, 0.28, 0.14)
DECK = (0.55, 0.42, 0.25)
ROPE = (0.10, 0.07, 0.04)
BRONZE = (0.55, 0.36, 0.12)
SAILCLOTH = (0.86, 0.82, 0.68)


def _interp(stations, t):
    for a, b in zip(stations, stations[1:]):
        if a[0] <= t <= b[0]:
            f = (t - a[0]) / (b[0] - a[0]) if b[0] > a[0] else 0.0
            return [a[i] + (b[i] - a[i]) * f for i in range(5)]
    return list(stations[-1])


def _side_point(st, length, t, side, f, out=0.012):
    """Point on the hull side between the waterline shoulder (f=0) and the gunwale (f=1)."""
    _, hb, dz, _, flare = _interp(st, t)
    sh = hb * (0.78 + 0.18 * flare)
    x = (sh + (hb - sh) * f + out) * side
    return Vector((x, -length / 2 + t * length, 0.05 + (dz - 0.05) * f))


def sail_grid(name, tl, tr, br, bl, n, belly, team_face, cloth, team, parent):
    """n x n bilinear sail; belly pushes the centre out along the belly vector (sine profile)."""
    tl, tr, br, bl, belly = map(Vector, (tl, tr, br, bl, belly))
    verts = []
    for j in range(n + 1):
        v = j / n
        for i in range(n + 1):
            u = i / n
            p = (tl * (1 - u) + tr * u) * (1 - v) + (bl * (1 - u) + br * u) * v
            verts.append(p + belly * math.sin(math.pi * u) * math.sin(math.pi * v))
    faces, fm = [], []
    for j in range(n):
        for i in range(n):
            a = j * (n + 1) + i
            faces.append((a, a + 1, a + n + 2, a + n + 1))
            fm.append(1 if team_face(i, j) else 0)
    return kit.mesh(name, verts, faces, cloth, parent, face_mats=fm, extra=(team,))


def _rig(name, turntable=None):
    root = kit.empty(f"{name}_Turntable")
    bob = kit.empty(f"{name}_Bob", root)
    return root, bob


def build_dromon():
    root, bob = _rig("Dromon")
    L = 4.6
    st = [(0.0, 0.02, 0.55, -0.05, 0), (0.06, 0.20, 0.50, -0.20, 0.3), (0.2, 0.42, 0.45, -0.30, 0.6),
          (0.5, 0.52, 0.42, -0.32, 0.7), (0.8, 0.45, 0.50, -0.30, 0.6), (0.94, 0.28, 0.65, -0.20, 0.3),
          (1.0, 0.04, 0.85, -0.05, 0)]
    hull_m, deck_m = kit.mat("dromon_hull", (0.30, 0.08, 0.05)), kit.mat("deck", DECK)
    kit.hull("Dromon_Hull", L, st, hull_m, deck_m, bob)
    bronze, dark = kit.mat("bronze", BRONZE), kit.mat("wood_dark", WOOD_DARK)
    gold = kit.mat("trim_gold", (0.70, 0.52, 0.16))
    # gold wale along each side
    for side in (-1, 1):
        pts = [_side_point(st, L, t / 20, side, 0.85, 0.015) for t in range(1, 20)]
        for k, (a, b) in enumerate(zip(pts, pts[1:])):
            kit.rod(f"Dromon_Wale_{side}_{k}", a, b, 0.025, gold, bob, n=4)
    # ram, bow platform, siphon
    kit.cyl("Dromon_Ram", 0.09, 0.45, (0, -2.45, 0.08), bronze, bob, rot=(math.radians(90), 0, 0), r2=0.02)
    kit.box("Dromon_BowDeck", (0.62, 0.55, 0.10), (0, -1.75, 0.55), dark, bob)
    kit.box("Dromon_SiphonPump", (0.26, 0.26, 0.26), (0, -1.60, 0.73), kit.mat("iron", (0.18, 0.18, 0.2)), bob)
    kit.rod("Dromon_Siphon", (0, -1.62, 0.80), (0, -2.30, 0.86), 0.055, bronze, bob, n=8)
    kit.cyl("Dromon_SiphonMouth", 0.06, 0.12, (0, -2.33, 0.865), bronze, bob, rot=(math.radians(95), 0, 0), r2=0.10)
    # stern post, steering oars, awning
    kit.rod("Dromon_SternPost", (0, 2.25, 0.8), (0, 2.45, 1.30), 0.05, dark, bob)
    kit.box("Dromon_SternCabin", (0.62, 0.55, 0.35), (0, 1.75, 0.66), kit.mat("dromon_hull", None), bob)
    for side in (-1, 1):
        kit.rod(f"Dromon_Steer_{side}", (0.45 * side, 1.9, 0.75), (0.62 * side, 2.35, -0.05), 0.03, dark, bob)
        kit.box(f"Dromon_SteerBlade_{side}", (0.03, 0.28, 0.12), (0.61 * side, 2.30, 0.02), dark, bob)
    # mast, lateen yard, team sail and pennant
    team = kit.mat("team_sail")
    kit.rod("Dromon_Mast", (0, -0.4, 0.40), (0, -0.4, 3.25), 0.05, dark, bob)
    kit.rod("Dromon_Yard", (0.08, -2.2, 1.45), (0.08, 1.6, 4.0), 0.035, dark, bob)
    kit.sail("Dromon_Sail", [(0.10, -2.15, 1.50), (0.10, 1.55, 3.95), (0.10, 1.20, 0.75)], team, bob,
             belly=(0.35, 0, 0))
    kit.sail("Dromon_Pennant", [(0, -0.4, 3.25), (0, 0.35, 3.15), (0, -0.4, 3.05)], team, bob)
    # oars: 7 a side, pivots on the gunwale
    oars, oar_m = [], kit.mat("oar", (0.60, 0.46, 0.26))
    for side in (-1, 1):
        for k in range(7):
            y = -1.15 + k * 0.38
            p = kit.empty(f"Dromon_OarPivot_{side}_{k}", bob, loc=(0.50 * side, y, 0.44))
            kit.box(f"Dromon_Oar_{side}_{k}", (1.15, 0.035, 0.035), (0.28, 0, 0), oar_m, p)
            kit.box(f"Dromon_OarBlade_{side}_{k}", (0.20, 0.02, 0.09), (0.78, 0, 0), oar_m, p)
            oars.append((p, side))
    return root, bob, oars


def build_dhow():
    root, bob = _rig("Dhow")
    L = 4.6
    st = [(0.0, 0.02, 0.85, -0.05, 0), (0.08, 0.30, 0.70, -0.25, 0.4), (0.3, 0.58, 0.58, -0.40, 0.8),
          (0.6, 0.62, 0.56, -0.42, 0.8), (0.88, 0.52, 0.70, -0.35, 0.6), (1.0, 0.40, 0.85, -0.20, 0.4)]
    teak, deck = kit.mat("dhow_teak", (0.50, 0.33, 0.16)), kit.mat("deck", DECK)
    kit.hull("Dhow_Hull", L, st, teak, deck, bob)
    rope, dark = kit.mat("stitch", ROPE), kit.mat("wood_dark", WOOD_DARK)
    # stitched planking: dark seams with rows of lashing ticks
    for side in (-1, 1):
        for f in (0.33, 0.66):
            pts = [_side_point(st, L, t / 24, side, f) for t in range(1, 24)]
            for k, (a, b) in enumerate(zip(pts, pts[1:])):
                kit.rod(f"Dhow_Seam_{side}_{f}_{k}", a, b, 0.012, rope, bob, n=4)
            for k in range(26):
                p = _side_point(st, L, 0.05 + k * 0.035, side, f, 0.02)
                kit.box(f"Dhow_Stitch_{side}_{f}_{k}", (0.02, 0.025, 0.09), tuple(p), rope, bob)
    kit.box("Dhow_Transom", (0.78, 0.04, 0.55), (0, 2.31, 0.55), dark, bob)
    kit.box("Dhow_Rudder", (0.04, 0.22, 0.75), (0, 2.40, 0.25), dark, bob)
    kit.rod("Dhow_Tiller", (0, 2.40, 0.62), (0, 1.85, 0.80), 0.025, dark, bob)
    kit.box("Dhow_PoopDeck", (0.95, 0.90, 0.12), (0, 1.75, 0.80), kit.mat("deck", None), bob)
    sack = kit.mat("sacking", (0.62, 0.55, 0.40))
    for k, (x, y) in enumerate([(-0.2, 0.3), (0.18, 0.45), (0.0, 0.85), (-0.15, -1.2)]):
        kit.box(f"Dhow_Bale_{k}", (0.32, 0.28, 0.24), (x, y, 0.68), sack, bob)
    kit.cyl("Dhow_Jar", 0.10, 0.28, (0.25, -0.9, 0.70), kit.mat("clay", (0.60, 0.33, 0.18)), bob, r2=0.06)
    # raked mast, big lateen sail: cloth with a team band along the foot, team pennant
    team, cloth = kit.mat("team_sail"), kit.mat("sailcloth", SAILCLOTH)
    kit.rod("Dhow_Mast", (0, -0.55, 0.45), (0, -0.85, 3.35), 0.05, dark, bob)
    fore, aft, clew = Vector((0.10, -2.45, 1.35)), Vector((0.10, 1.85, 4.15)), Vector((0.10, 1.60, 0.90))
    kit.rod("Dhow_Yard", (0.08, -2.5, 1.30), (0.08, 1.9, 4.2), 0.035, dark, bob)
    p1, p2 = fore + 0.16 * (aft - fore), clew + 0.16 * (aft - clew)
    kit.sail("Dhow_SailFoot", [fore, clew, p2, p1], team, bob, belly=(0.12, 0, 0))
    kit.sail("Dhow_Sail", [p1, p2, aft], cloth, bob, belly=(0.30, 0, 0))
    kit.sail("Dhow_Pennant", [(0, -0.85, 3.35), (0, -0.2, 3.25), (0, -0.85, 3.15)], team, bob)
    return root, bob, []


def build_cog():
    root, bob = _rig("Cog")
    L = 4.4
    st = [(0.0, 0.05, 1.00, -0.10, 0), (0.05, 0.45, 0.95, -0.35, 0.5), (0.25, 0.78, 0.85, -0.45, 0.9),
          (0.6, 0.80, 0.82, -0.45, 0.9), (0.9, 0.70, 0.95, -0.40, 0.7), (1.0, 0.55, 1.05, -0.30, 0.5)]
    tar, deck = kit.mat("cog_tar", (0.15, 0.10, 0.07)), kit.mat("deck", DECK)
    kit.hull("Cog_Hull", L, st, tar, deck, bob)
    light, dark = kit.mat("castle_wood", (0.62, 0.48, 0.30)), kit.mat("wood_dark", WOOD_DARK)
    # clinker strakes
    for side in (-1, 1):
        for f in (0.3, 0.55, 0.8):
            pts = [_side_point(st, L, t / 20, side, f) for t in range(1, 20)]
            for k, (a, b) in enumerate(zip(pts, pts[1:])):
                kit.rod(f"Cog_Strake_{side}_{f}_{k}", a, b, 0.015, dark, bob, n=4)

    def castle(tag, y, sx, sy, z0, h):
        kit.box(f"Cog_{tag}", (sx, sy, h), (0, y, z0 + h / 2), light, bob)
        kit.box(f"Cog_{tag}_Floor", (sx + 0.08, sy + 0.08, 0.06), (0, y, z0 + h), dark, bob)
        n_x, n_y = 4, 3
        for i in range(n_x):
            for s in (-1, 1):
                x = -sx / 2 + (i + 0.5) * sx / n_x
                kit.box(f"Cog_{tag}_MerlonX_{i}_{s}", (sx / n_x * 0.55, 0.06, 0.16),
                        (x, y + s * sy / 2, z0 + h + 0.11), light, bob)
        for i in range(n_y):
            for s in (-1, 1):
                yy = y - sy / 2 + (i + 0.5) * sy / n_y
                kit.box(f"Cog_{tag}_MerlonY_{i}_{s}", (0.06, sy / n_y * 0.55, 0.16),
                        (s * sx / 2, yy, z0 + h + 0.11), light, bob)

    castle("Aftcastle", 1.55, 1.30, 1.00, 0.88, 0.55)
    castle("Forecastle", -1.60, 0.95, 0.75, 0.90, 0.45)
    kit.box("Cog_Rudder", (0.05, 0.25, 1.0), (0, 2.25, 0.35), dark, bob)
    # mast, yard, square sail with a team cross, team pennant
    team, cloth = kit.mat("team_sail"), kit.mat("sailcloth_white", (0.90, 0.88, 0.82))
    kit.rod("Cog_Mast", (0, 0.0, 0.80), (0, 0.0, 4.10), 0.06, dark, bob)
    kit.rod("Cog_Yard", (-1.05, -0.08, 3.65), (1.05, -0.08, 3.65), 0.04, dark, bob)
    sail_grid("Cog_Sail", (-0.98, -0.10, 3.60), (0.98, -0.10, 3.60), (0.90, -0.10, 1.55), (-0.90, -0.10, 1.55),
              5, (0, -0.30, 0), lambda i, j: i == 2 or j == 2, cloth, team, bob)
    kit.sail("Cog_Pennant", [(0, 0.0, 4.10), (0, 0.7, 4.0), (0, 0.0, 3.90)], team, bob)
    return root, bob, []


BUILDERS = {"ship_dromon": build_dromon, "ship_dhow": build_dhow, "ship_cog": build_cog}


def pose(bob, oars, phase):
    """phase 0 = idle rest; 1-4 = the bob (and oar) loop."""
    if phase == 0:
        bob.location = (0, 0, 0)
        bob.rotation_euler = (0, 0, 0)
        t = None
    else:
        t = 2 * math.pi * (phase - 1) / 4
        bob.location = (0, 0, 0.035 * math.sin(t))
        bob.rotation_euler = (math.radians(1.5 * math.cos(t)), math.radians(1.2 * math.sin(t)), 0)
    for p, side in oars:
        if t is None:
            yaw, dip = 0.0, 34.0
        else:
            yaw, dip = 22.0 * math.cos(t), 34.0 - 14.0 * max(0.0, math.sin(t))
        base = 0.0 if side > 0 else 180.0
        z = base + yaw if side > 0 else base - yaw
        p.rotation_euler = (0, math.radians(dip), math.radians(z))
