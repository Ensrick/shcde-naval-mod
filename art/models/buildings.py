"""Placeholder buildings: Dock (6 x 6, landward half on the ground, seaward half a pier over water) and
Fisherman's hut (4 x 4, drying racks, a beached boat).

Buildings are modelled in footprint axes: local +X runs along one tile axis, +Y along the other, 1 tile = TILE m.
The Footprint empty turns those axes by +45 deg about Z so tile edges land on the 64 x 32 screen diamond.
Local Y < 0 is the seaward half of the dock (the lower-right edge on screen).
"""
import math

import kit

TILE = 64 / (57.37 * math.sqrt(2))   # 0.7889 m: a 64 px screen diagonal at 57.37 px/m

STONE = (0.52, 0.49, 0.44)
PLANK = (0.50, 0.36, 0.20)
PLANK_OLD = (0.40, 0.30, 0.18)
WOOD_DARK = (0.22, 0.13, 0.07)
ROOF = (0.45, 0.20, 0.12)
THATCH = (0.58, 0.47, 0.24)
PLASTER = (0.78, 0.72, 0.60)
ROPE = (0.45, 0.38, 0.26)


def _footprint(name):
    return kit.empty(f"{name}_Footprint", rot=(0, 0, math.radians(45)))


def _flag(prefix, base, h, parent):
    dark = kit.mat("wood_dark", WOOD_DARK)
    x, y, z = base
    kit.rod(f"{prefix}_FlagPole", (x, y, z), (x, y, z + h), 0.03, dark, parent)
    kit.sail(f"{prefix}_Flag", [(x, y, z + h), (x + 0.45, y + 0.05, z + h - 0.12), (x, y, z + h - 0.30)],
             kit.mat("team_flag"), parent)


def _gable_roof(prefix, cx, cy, sx, sy, z, rise, overhang, material, parent):
    """Ridge along local X."""
    hx, hy = sx / 2 + overhang, sy / 2 + overhang
    v = [(cx - hx, cy - hy, z), (cx + hx, cy - hy, z), (cx + hx, cy + hy, z), (cx - hx, cy + hy, z),
         (cx - hx, cy, z + rise), (cx + hx, cy, z + rise)]
    f = [(0, 1, 5, 4), (3, 4, 5, 2), (0, 4, 3), (1, 2, 5)]
    return kit.mesh(f"{prefix}_Roof", v, f, material, parent)


def _gable_walls(prefix, cx, cy, sx, sy, h, rise, material, parent):
    kit.box(f"{prefix}_Walls", (sx, sy, h), (cx, cy, h / 2), material, parent)
    for s in (-1, 1):                                       # gable triangles on the X ends
        x = cx + s * sx / 2
        kit.mesh(f"{prefix}_Gable_{s}", [(x, cy - sy / 2, h), (x, cy + sy / 2, h), (x, cy, h + rise)],
                 [(0, 1, 2)], material, parent)


def build_dock():
    fp = _footprint("Dock")
    T, N = TILE, 6
    half = N * T / 2
    stone, plank, old, dark = (kit.mat("stone", STONE), kit.mat("plank", PLANK), kit.mat("plank_old", PLANK_OLD),
                               kit.mat("wood_dark", WOOD_DARK))
    # landward half: stone quay slab across the full width, a shipwright's shed, crates, a crane on the quay edge
    kit.box("Dock_Quay", (N * T, 3 * T, 0.18), (0, 1.5 * T, 0.09), stone, fp)
    kit.box("Dock_QuayEdge", (N * T, 0.18, 0.30), (0, 0.09, 0.05), stone, fp)
    _gable_walls("Dock_Shed", -0.55, 1.75 * T + 0.2, 2.7, 1.5, 1.05, 0.75, kit.mat("plaster", PLASTER), fp)
    _gable_roof("Dock_Shed", -0.55, 1.75 * T + 0.2, 2.7, 1.5, 1.05, 0.75, 0.12, kit.mat("roof_tile", ROOF), fp)
    kit.box("Dock_ShedDoor", (0.60, 0.04, 0.80), (-0.55, 1.75 * T + 0.2 - 0.76, 0.40), dark, fp)
    for k, (x, y, s) in enumerate([(1.35, 0.75, 0.34), (1.62, 0.95, 0.28), (1.45, 1.12, 0.30), (-1.9, 0.45, 0.3)]):
        kit.box(f"Dock_Crate_{k}", (s, s, s), (x, y, 0.18 + s / 2), plank, fp)
    for k, (x, y) in enumerate([(1.0, 1.7), (1.25, 1.95)]):
        kit.cyl(f"Dock_Barrel_{k}", 0.14, 0.34, (x, y, 0.35), old, fp)
    # crane on the quay edge: post, jib over the water, rope and hook
    kit.rod("Dock_CranePost", (1.55, 0.35, 0.18), (1.55, 0.35, 2.4), 0.07, dark, fp)
    kit.rod("Dock_CraneJib", (1.55, 0.35, 2.2), (1.55, -1.0, 2.55), 0.05, dark, fp)
    kit.rod("Dock_CraneBrace", (1.55, 0.35, 1.5), (1.55, -0.4, 2.35), 0.035, dark, fp)
    kit.rod("Dock_CraneRope", (1.55, -1.0, 2.55), (1.55, -1.0, 1.1), 0.012, kit.mat("rope", ROPE), fp)
    kit.box("Dock_CraneLoad", (0.3, 0.3, 0.25), (1.55, -1.0, 0.98), plank, fp)
    _flag("Dock", (-1.85, 2.05, 0.18), 2.2, fp)
    # seaward half: a pier running out to the footprint edge plus a berth deck, piles into the water
    deck_z = 0.30
    kit.box("Dock_Pier", (2.1 * T, 3 * T, 0.10), (0.9 * T, -1.5 * T, deck_z), plank, fp)
    kit.box("Dock_Berth", (N * T - 0.1, 0.9 * T, 0.10), (0, -0.45 * T, deck_z + 0.03), old, fp)
    for k in range(9):                                     # plank joints on the pier
        y = -0.8 - k * 0.19
        kit.box(f"Dock_Joint_{k}", (2.1 * T, 0.02, 0.012), (0.9 * T, y, deck_z + 0.056), dark, fp)
    piles = [(0.9 * T + sx * 0.95 * T, -0.8 * T - k * 0.5) for k in range(4) for sx in (-1, 1)]
    piles += [(x, -0.85 * T) for x in (-2.6 * T, -1.6 * T, -0.6 * T)]
    for k, (x, y) in enumerate(piles):
        kit.cyl(f"Dock_Pile_{k}", 0.07, 0.9, (x, y, deck_z - 0.2), dark, fp)
        kit.cyl(f"Dock_PileTop_{k}", 0.075, 0.12, (x, y, deck_z + 0.08), dark, fp)
    for k, x in enumerate((-2.2 * T, -0.9 * T)):
        kit.cyl(f"Dock_Bollard_{k}", 0.07, 0.18, (x, -0.7 * T, deck_z + 0.14), kit.mat("iron", (0.18, 0.18, 0.2)), fp)
    kit.cyl("Dock_RopeCoil", 0.16, 0.06, (0.9 * T, -2.6 * T, deck_z + 0.08), kit.mat("rope", ROPE), fp)
    return fp


def build_shipyard():
    """Original naval workshop candidate for the one-slot warship building.

    The stone building and timber yard occupy the landward half; a narrow
    launch slip runs seaward.  This is art only until the coastal carrier and
    69-cell clear-water berth pass the native placement audit.
    """
    fp = _footprint("Shipyard")
    t = TILE
    stone = kit.mat("shipyard_stone", (0.55, 0.52, 0.47))
    pale = kit.mat("shipyard_plaster", (0.76, 0.70, 0.59))
    tile = kit.mat("shipyard_roof", (0.45, 0.22, 0.14))
    timber = kit.mat("shipyard_timber", (0.48, 0.33, 0.19))
    dark = kit.mat("shipyard_dark_wood", (0.22, 0.14, 0.08))
    iron = kit.mat("shipyard_iron", (0.21, 0.22, 0.23))

    # Solid landward yard; the wide central opening faces the slip and sea.
    kit.box("Shipyard_StoneYard", (6*t, 3*t, 0.14), (0, 1.5*t, 0.07), stone, fp)
    kit.box("Shipyard_QuayLip", (6*t, 0.13, 0.25), (0, 0.07, 0.10), stone, fp)
    cx, cy = -0.45, 1.64*t
    kit.box("Shipyard_BackWall", (3.4, 0.23, 1.30), (cx, cy+0.78, 0.79), pale, fp)
    for side in (-1, 1):
        kit.box(f"Shipyard_SideWall_{side}", (0.28, 1.72, 1.30),
                (cx+side*1.58, cy, 0.79), pale, fp)
        kit.box(f"Shipyard_Pier_{side}", (0.22, 0.30, 1.45),
                (cx+side*1.28, cy-0.79, 0.86), stone, fp)
        kit.rod(f"Shipyard_RoofBeam_{side}",
                (cx+side*1.56, cy-0.86, 1.48),
                (cx+side*1.56, cy+0.87, 1.48), 0.065, dark, fp)
    _gable_roof("Shipyard", cx, cy, 3.7, 1.83, 1.46, 0.77, 0.12, tile, fp)
    kit.rod("Shipyard_Lintel", (cx-1.42, cy-0.85, 1.49),
            (cx+1.42, cy-0.85, 1.49), 0.075, dark, fp)
    # A visible unfinished hull in the open-front workshop signals shipbuilding.
    kit.box("Shipyard_Keel", (0.15, 1.38, 0.11), (cx, cy-0.28, 0.28), dark, fp)
    for k, y in enumerate((cy-0.72, cy-0.40, cy-0.08, cy+0.24)):
        width = (0.48, 0.67, 0.64, 0.43)[k]
        kit.rod(f"Shipyard_RibL_{k}", (cx, y, 0.29),
                (cx-width, y, 0.79), 0.035, timber, fp)
        kit.rod(f"Shipyard_RibR_{k}", (cx, y, 0.29),
                (cx+width, y, 0.79), 0.035, timber, fp)

    # Timber slipway is deliberately narrow; its sea-space must later be
    # reserved as pier collision, never as part of the sailing berth.
    for side in (-1, 1):
        kit.box(f"Shipyard_SlipRail_{side}", (0.19, 3.0*t, 0.13),
                (cx+side*0.53, -1.5*t, 0.27), dark, fp)
    for k in range(9):
        y = -0.15 - k*0.25
        kit.box(f"Shipyard_SlipTie_{k}", (1.42, 0.12, 0.08),
                (cx, y, 0.22), timber, fp)
    for k, y in enumerate((-0.35, -1.08, -1.78)):
        for side in (-1, 1):
            kit.cyl(f"Shipyard_SlipPile_{side}_{k}", 0.07, 0.66,
                    (cx+side*0.58, y, 0.01), dark, fp)

    # Supplies, hoist and an understated team pennant sit outside the doorway.
    kit.rod("Shipyard_HoistPost", (1.67, 0.43, 0.15),
            (1.67, 0.43, 2.22), 0.075, dark, fp)
    kit.rod("Shipyard_HoistJib", (1.67, 0.43, 2.10),
            (1.67, -0.53, 2.33), 0.058, dark, fp)
    kit.rod("Shipyard_HoistBrace", (1.67, 0.43, 1.38),
            (1.67, -0.40, 2.26), 0.035, dark, fp)
    kit.rod("Shipyard_HoistRope", (1.67, -0.53, 2.33),
            (1.67, -0.53, 1.00), 0.014, kit.mat("shipyard_rope", ROPE), fp)
    kit.box("Shipyard_HoistHook", (0.12, 0.08, 0.15),
            (1.67, -0.53, 0.94), iron, fp)
    for k in range(5):
        kit.box(f"Shipyard_StockTimber_{k}", (1.15, 0.11, 0.12),
                (1.47, 1.20+k*0.15, 0.22+(k%2)*0.13), timber, fp)
    for k, (x, y) in enumerate(((-2.00, 1.36), (-1.83, 1.74))):
        kit.box(f"Shipyard_Crate_{k}", (0.35, 0.35, 0.34),
                (x, y, 0.31), dark, fp)
    _flag("Shipyard", (-2.15, 2.15, 0.14), 1.92, fp)
    return fp


def build_fisherman():
    fp = _footprint("Fisher")
    T = TILE
    dark, plaster, thatch = kit.mat("wood_dark", WOOD_DARK), kit.mat("plaster", PLASTER), kit.mat("thatch", THATCH)
    kit.box("Fisher_Yard", (4 * T - 0.1, 4 * T - 0.1, 0.03), (0, 0, 0.015), kit.mat("packed_earth", (0.46, 0.38, 0.26)), fp)
    hx, hy = -0.35, 0.55
    _gable_walls("Fisher_Hut", hx, hy, 1.6, 1.2, 0.85, 0.65, plaster, fp)
    _gable_roof("Fisher_Hut", hx, hy, 1.6, 1.2, 0.85, 0.65, 0.14, thatch, fp)
    kit.box("Fisher_Door", (0.40, 0.04, 0.62), (hx + 0.3, hy - 0.61, 0.31), dark, fp)
    kit.box("Fisher_Chimney", (0.18, 0.18, 0.45), (hx - 0.5, hy + 0.2, 1.35), kit.mat("stone", STONE), fp)
    # two drying racks: A-frame ends, three bars, hanging fish
    fish = kit.mat("fish", (0.62, 0.64, 0.66))
    for r, (x0, y0) in enumerate([(0.55, -0.35), (0.55, -1.05)]):
        w = 1.0
        for s in (-1, 1):
            x = x0 + s * w / 2
            kit.rod(f"Fisher_Rack{r}_LegA_{s}", (x, y0 - 0.18, 0.0), (x, y0, 0.85), 0.025, dark, fp)
            kit.rod(f"Fisher_Rack{r}_LegB_{s}", (x, y0 + 0.18, 0.0), (x, y0, 0.85), 0.025, dark, fp)
        for b, z in enumerate((0.85, 0.62)):
            kit.rod(f"Fisher_Rack{r}_Bar{b}", (x0 - w / 2, y0, z), (x0 + w / 2, y0, z), 0.02, dark, fp)
            for k in range(6):
                x = x0 - w / 2 + 0.1 + k * 0.16
                kit.box(f"Fisher_Rack{r}_Fish{b}_{k}", (0.07, 0.03, 0.20), (x, y0, z - 0.12), fish, fp)
    # beached rowing boat at the seaward edge, turned a little, with oars and a net heap
    boat = kit.empty("Fisher_Boat", fp, loc=(-0.75, -1.05, 0.0), rot=(0, math.radians(-8), math.radians(12)))
    st = [(0.0, 0.03, 0.34, 0.02, 0), (0.15, 0.20, 0.30, -0.06, 0.4), (0.5, 0.30, 0.28, -0.08, 0.8),
          (0.85, 0.24, 0.30, -0.06, 0.5), (1.0, 0.18, 0.33, 0.0, 0.3)]
    kit.hull("Fisher_BoatHull", 1.3, st, kit.mat("boat_paint", (0.20, 0.33, 0.42)), kit.mat("plank_old", PLANK_OLD), boat)
    boat.rotation_euler = (0, math.radians(-8), math.radians(102))
    for s in (-1, 1):
        kit.rod(f"Fisher_BoatOar_{s}", (0.08 * s, -0.4, 0.30), (0.12 * s, 0.55, 0.30), 0.018, dark, boat)
    kit.cyl("Fisher_Net", 0.28, 0.10, (0.1, -1.55, 0.06), kit.mat("net", (0.35, 0.40, 0.30)), fp, r2=0.12)
    kit.cyl("Fisher_Basket", 0.14, 0.2, (-1.1, 0.0, 0.10), kit.mat("wicker", (0.62, 0.50, 0.28)), fp, r2=0.17)
    kit.cyl("Fisher_Barrel", 0.13, 0.32, (0.3, 1.1, 0.16), kit.mat("plank_old", PLANK_OLD), fp)
    _flag("Fisher", (1.2, 1.2, 0.0), 1.8, fp)
    return fp


BUILDERS = {"bld_dock": build_dock, "bld_shipyard": build_shipyard,
            "bld_fisherman": build_fisherman}
