"""Finish the raw naval renders and build review sheets (system Python 3 + Pillow + numpy).

Per asset, from art/out/<asset>/raw/ (render_assets.py):
  final/<key>.png     beauty over the ground shadow (sheared silhouette, black at alpha 149, 3x supersampled)
  final/<key>_m.png   team mask: R = team region, G = lower-sprite cutaway ramp, B = 0, A = colour A
  <asset>_sheet.png   contact sheet (ships: 8 facings x idle + 4 loop phases, red team, mask; buildings: on
                      terrain, footprint debug overlay, team variants, mask)
and art/out/REVIEW.png combining the sheets.
Mask and shadow rules mirror shcde-byzantine-mod art/hoplite/sprites/finish_sprites.py (read, not imported).
"""
import argparse
import json
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ART = Path(__file__).resolve().parents[1]
OUT = ART / "out"
TEAM_BLUE = np.array([0.30, 0.50, 1.00])
TEAM_RED = np.array([1.00, 0.25, 0.20])
WATER = (58, 104, 122)
LAND = (118, 128, 78)
PAPER = (40, 40, 44)
FONT = ImageFont.load_default(size=14)
FONT_BIG = ImageFont.load_default(size=22)


def shadow_coverage(pts, tris, size, ss):
    w, h = size
    big = Image.new("L", (w * ss, h * ss), 0)
    draw = ImageDraw.Draw(big)
    p = pts * ss - 0.5
    for a, b, c in tris:
        draw.polygon([tuple(p[a]), tuple(p[b]), tuple(p[c])], fill=255)
    return np.asarray(big.resize((w, h), Image.Resampling.LANCZOS), dtype=np.float64) / 255.0


def finish_frame(raw, fin, key, man, cfg):
    W, H = man["camera"]["canvas"]
    py_top = man["camera"]["pivot_px_top_left"][1]
    beauty = np.asarray(Image.open(raw / f"{key}.png").convert("RGBA"), dtype=np.float64) / 255.0
    team = np.asarray(Image.open(raw / f"{key}_team.png").convert("RGBA"), dtype=np.float64) / 255.0
    sh = np.load(raw / f"{key}.shadow.npz")
    cov = shadow_coverage(sh["pts32"] / 32.0, sh["tris"], (W, H), cfg["shadow"]["supersample"])
    sa = cov * cfg["shadow"]["alpha"] / 255.0
    ba = beauty[..., 3]
    out_a = ba + sa * (1 - ba)
    rgb = np.where(out_a[..., None] > 0, beauty[..., :3] * ba[..., None] / np.maximum(out_a, 1e-9)[..., None], 0)
    final = np.dstack([rgb, out_a])
    Image.fromarray(np.rint(final * 255).astype(np.uint8), "RGBA").save(fin / f"{key}.png")
    rows = np.arange(H, dtype=np.float64)[:, None]
    mk = cfg["mask"]
    green = np.clip(np.rint(mk["green_intercept"] + mk["green_slope_per_px"] * (rows - py_top)), 0, 255)
    red = np.rint(np.clip(team[..., 0] / np.maximum(ba, 1e-9), 0, 1) * 255) * (ba > 0)
    mask = np.dstack([red, np.broadcast_to(green, (H, W)), np.zeros((H, W)), np.rint(out_a * 255)])
    Image.fromarray(mask.astype(np.uint8), "RGBA").save(fin / f"{key}_m.png")
    return final, red / 255.0


def tint(final, red, colour):
    k = 1 - red[..., None] + red[..., None] * np.clip(colour / 0.85, 0, 1.4)
    rgb = np.clip(final[..., :3] * k, 0, 1)
    return Image.fromarray(np.rint(np.dstack([rgb, final[..., 3]]) * 255).astype(np.uint8), "RGBA")


def mask_view(final, red):
    """Team region shown white, rest of the sprite dark grey, for reading the mask at a glance."""
    v = 0.18 + 0.82 * red
    return Image.fromarray(np.rint(np.dstack([v, v * 0.2 + 0.0 * red, v * 0.2, final[..., 3]]) * 255)
                           .astype(np.uint8), "RGBA")


# ------------------------------------------------------------------ ground projection for terrain / footprint

class Ground:
    """Footprint-axis metres -> canvas pixels (top-left origin), the same projection as rig.Camera."""

    def __init__(self, man, cfg):
        c = man["camera"]
        self.W, self.H = c["canvas"]
        self.px, self.py = c["pivot_px_top_left"]
        self.ppm = cfg["px_per_m"]
        self.se = math.sin(math.radians(cfg["camera"]["elevation_deg"]))
        self.T = cfg["tile"]["screen_w_px"] / (self.ppm * math.sqrt(2))

    def px_of(self, x, y):
        c = math.cos(math.radians(45))
        wx, wy = x * c - y * c, x * c + y * c
        return self.px + wx * self.ppm, self.py - wy * self.se * self.ppm

    def tile_poly(self, i, j, n, m):
        T = self.T
        x0, y0 = -n * T / 2 + i * T, -m * T / 2 + j * T
        return [self.px_of(x0, y0), self.px_of(x0 + T, y0), self.px_of(x0 + T, y0 + T), self.px_of(x0, y0 + T)]


def terrain(g, n, m, water_rows, coastal):
    """Background: land tiles, water tiles on the seaward side (j < water_rows, or j < 0 for a shore building)."""
    img = Image.new("RGBA", (g.W, g.H), LAND + (255,))
    d = ImageDraw.Draw(img)
    edge = water_rows if water_rows else (0 if coastal else -99)
    R = 12
    if edge > -R:                                           # one water polygon first, so tile seams never gap
        T, x0, y0 = g.T, -n * g.T / 2, -m * g.T / 2
        d.polygon([g.px_of(x0 - R * T, y0 - R * T), g.px_of(x0 + (n + R) * T, y0 - R * T),
                   g.px_of(x0 + (n + R) * T, y0 + edge * T), g.px_of(x0 - R * T, y0 + edge * T)], fill=WATER + (255,))
    for i in range(-R, n + R):
        for j in range(-R, m + R):
            col = WATER if j < edge else LAND
            shade = 6 if (i + j) % 2 else 0
            c = tuple(max(0, v - shade) for v in col) + (255,)
            d.polygon(g.tile_poly(i, j, n, m), fill=c, outline=c)
    return img


def footprint_overlay(g, n, m, water_rows):
    under = Image.new("RGBA", (g.W, g.H), (0, 0, 0, 0))
    over = Image.new("RGBA", (g.W, g.H), (0, 0, 0, 0))
    du, do = ImageDraw.Draw(under), ImageDraw.Draw(over)
    for i in range(n):
        for j in range(m):
            water = j < water_rows
            du.polygon(g.tile_poly(i, j, n, m), fill=(60, 140, 255, 150) if water else (120, 230, 90, 150))
            do.polygon(g.tile_poly(i, j, n, m), outline=(255, 255, 255, 150))
    corners = [g.px_of(sx * n * g.T / 2, sy * m * g.T / 2) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    do.line(corners + [corners[0]], fill=(255, 230, 0, 255), width=2)
    if water_rows:
        a = g.px_of(-n * g.T / 2, -m * g.T / 2 + water_rows * g.T)
        b = g.px_of(n * g.T / 2, -m * g.T / 2 + water_rows * g.T)
        do.line([a, b], fill=(0, 220, 255, 255), width=2)
    x, y = g.px, g.py
    do.line([(x - 8, y), (x + 8, y)], fill=(255, 0, 255, 255), width=2)
    do.line([(x, y - 8), (x, y + 8)], fill=(255, 0, 255, 255), width=2)
    return under, over


# ------------------------------------------------------------------ sheets

def crop_box(man, pad=10):
    W, H = man["camera"]["canvas"]
    b = np.array([f["bounds_px"] for f in man["frames"]])
    x0, y0 = max(0, int(b[:, 0].min()) - pad), max(0, int(b[:, 1].min()) - pad)
    x1, y1 = min(W, int(b[:, 2].max()) + pad), min(H, int(b[:, 3].max()) + pad)
    return x0, y0, x1, y1


def label(img, xy, text, big=False):
    ImageDraw.Draw(img).text(xy, text, fill=(235, 235, 235), font=FONT_BIG if big else FONT)


def ship_sheet(asset, man, done, facings):
    x0, y0, x1, y1 = crop_box(man)
    cw, ch = x1 - x0, y1 - y0
    rows = [("idle (p0)", 0, "blue"), ("loop p1", 1, "blue"), ("loop p2", 2, "blue"), ("loop p3", 3, "blue"),
            ("loop p4", 4, "blue"), ("idle, red team", 0, "red"), ("idle, team mask R", 0, "mask")]
    lw, th = 130, 44
    sheet = Image.new("RGBA", (lw + cw * facings, th + 20 + ch * len(rows)), PAPER + (255,))
    label(sheet, (8, 8), f"{asset}  PLACEHOLDER  footprint {man['footprint_tiles'][0]}x{man['footprint_tiles'][1]} tiles"
          f"  canvas {man['camera']['canvas']} pivot {man['camera']['pivot_px_top_left']} (top-left)  crop shown", True)
    for f in range(facings):
        label(sheet, (lw + f * cw + 6, th), f"facing {f}")
    for r, (name, phase, mode) in enumerate(rows):
        y = th + 20 + r * ch
        label(sheet, (8, y + ch // 2 - 8), name)
        for f in range(facings):
            final, red = done[f"p{phase}_f{f}"]
            tile = Image.new("RGBA", (cw, ch), WATER + (255,))
            spr = {"blue": lambda: tint(final, red, TEAM_BLUE), "red": lambda: tint(final, red, TEAM_RED),
                   "mask": lambda: mask_view(final, red)}[mode]()
            tile.alpha_composite(spr.crop((x0, y0, x1, y1)))
            d = ImageDraw.Draw(tile)
            d.rectangle([0, 0, cw - 1, ch - 1], outline=(20, 20, 20))
            sheet.alpha_composite(tile, (lw + f * cw, y))
    return sheet


def building_sheet(asset, man, done, cfg):
    g = Ground(man, cfg)
    n, m = man["footprint_tiles"]
    wr = man["water_rows"]
    final, red = done["idle"]
    blue = tint(final, red, TEAM_BLUE)
    panels = []
    p = terrain(g, n, m, wr, coastal=True)
    p.alpha_composite(blue)
    panels.append(("on terrain (blue team)", p))
    under, over = footprint_overlay(g, n, m, wr)
    p = Image.new("RGBA", (g.W, g.H), PAPER + (255,))
    p.alpha_composite(under)
    p.alpha_composite(blue)
    p.alpha_composite(over)
    panels.append((f"footprint debug {n}x{m} (green land, blue water)", p))
    p = terrain(g, n, m, wr, coastal=True)
    p.alpha_composite(tint(final, red, TEAM_RED))
    panels.append(("red team", p))
    p = Image.new("RGBA", (g.W, g.H), PAPER + (255,))
    p.alpha_composite(mask_view(final, red))
    panels.append(("team mask R", p))
    th = 70
    sheet = Image.new("RGBA", (g.W * len(panels), g.H + th), PAPER + (255,))
    label(sheet, (8, 8), f"{asset}  PLACEHOLDER  {n}x{m} tiles, water rows {wr}  canvas {[g.W, g.H]} "
          f"pivot {[g.px, g.py]} (top-left) = footprint centre on the ground", True)
    for k, (name, img) in enumerate(panels):
        label(sheet, (k * g.W + 6, 44), name)
        sheet.alpha_composite(img, (k * g.W, th))
    return sheet


def review(sheets):
    width = 2400
    scaled = []
    for s in sheets:
        f = min(1.0, width / s.width)
        scaled.append(s.resize((int(s.width * f), int(s.height * f)), Image.Resampling.LANCZOS))
    H = sum(s.height for s in scaled) + 60 + 10 * len(scaled)
    img = Image.new("RGBA", (width, H), PAPER + (255,))
    label(img, (10, 14), "SHCDE naval mod - PLACEHOLDER art review (Blender low-poly, not final)", True)
    y = 60
    for s in scaled:
        img.alpha_composite(s, (0, y))
        y += s.height + 10
    return img


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--assets", nargs="+", required=True)
    args = ap.parse_args()
    cfg = json.loads((ART / "sprite_config.json").read_text(encoding="utf-8"))
    for asset in args.assets:
        raw = OUT / asset / "raw"
        fin = OUT / asset / "final"
        fin.mkdir(parents=True, exist_ok=True)
        man = json.loads((raw / "frames.json").read_text(encoding="utf-8"))
        done = {f["key"]: finish_frame(raw, fin, f["key"], man, cfg) for f in man["frames"]}
        if man["kind"] == "ship":
            sheet = ship_sheet(asset, man, done, cfg["facings"])
        else:
            sheet = building_sheet(asset, man, done, cfg)
        sheet.convert("RGB").save(OUT / f"{asset}_sheet.png")
        print("sheet", OUT / f"{asset}_sheet.png", sheet.size, "clipped:", man["clipped"])
    order = ["ship_dromon", "ship_dhow", "ship_cog", "bld_dock", "bld_fisherman"]
    have = [OUT / f"{a}_sheet.png" for a in order if (OUT / f"{a}_sheet.png").is_file()]
    review([Image.open(p).convert("RGBA") for p in have]).convert("RGB").save(OUT / "REVIEW.png")
    print("review", OUT / "REVIEW.png")


if __name__ == "__main__":
    main()
