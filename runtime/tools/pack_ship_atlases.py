"""Pack the rendered placeholder ship frames into one atlas per ship for the ByzantineNaval plugin.

Input:  art/out/ship_<kind>/final/p{0..4}_f{0..7}.png (+ _m.png masks), 512x448, pivot (256,128) bottom-left
        (art/PIPELINE.md, art/sprite_config.json).
Output: art/out/packed/<ship_folder>/atlas.png, atlas_m.png, atlas.txt and
        art/out/packed/assets/menu_<kind>.png (44x55 editor icon from the p0_f3 frame).
atlas.txt lines: kind, width, height, ppu, sha256, masksha256, then "frame phase facing x y w h pivotX pivotY"
with the rect in Unity texture space (origin bottom-left) and the pivot normalised to the rect
(ShipArtLoader in runtime/src/ShipArt.cs). Frames are trimmed to their alpha bounding box.
"""
import hashlib
import json
import os
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "art", "out")
CONFIG = os.path.join(ROOT, "art", "sprite_config.json")
SHIPS = [("dromon", "ship_dromon"), ("dhow", "ship_dhow"), ("cog", "ship_cog"), ("fishing", "ship_fishing")]
PHASES, FACINGS = 5, 8
MAX_WIDTH = 4096
PAD = 2


def sha256(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest().upper()


def pack(kind, folder, pivot):
    src = os.path.join(OUT, folder, "final")
    if not os.path.isdir(src):
        print(f"{kind}: no renders at {src}; skipped")
        return False
    frames = []
    for p in range(PHASES):
        for f in range(FACINGS):
            colour_path = os.path.join(src, f"p{p}_f{f}.png")
            mask_path = os.path.join(src, f"p{p}_f{f}_m.png")
            if not os.path.exists(colour_path) or not os.path.exists(mask_path):
                print(f"{kind}: missing p{p}_f{f}; skipped")
                return False
            colour = Image.open(colour_path).convert("RGBA")
            mask = Image.open(mask_path).convert("RGBA")
            if colour.size != mask.size:
                raise SystemExit(f"{kind}: p{p}_f{f} colour {colour.size} and mask {mask.size} differ")
            bbox = colour.getbbox()
            if bbox is None:
                raise SystemExit(f"{kind}: p{p}_f{f} is empty")
            l, t, r, b = bbox
            frames.append((p, f, colour.crop(bbox), mask.crop(bbox), l, t, r, b, colour.size))
    # Shelf packing, tallest first, deterministic order.
    order = sorted(range(len(frames)), key=lambda i: (-(frames[i][7] - frames[i][5]), frames[i][0], frames[i][1]))
    placements = {}
    x = y = shelf_h = 0
    width = 0
    for i in order:
        _, _, col, _, l, t, r, b, _ = frames[i]
        w, h = col.size
        if x + w + PAD > MAX_WIDTH:
            x = 0
            y += shelf_h + PAD
            shelf_h = 0
        placements[i] = (x, y)
        x += w + PAD
        shelf_h = max(shelf_h, h)
        width = max(width, x)
    height = y + shelf_h
    width = max(1, width)
    atlas = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    atlas_m = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    lines = [f"kind {kind}", f"width {width}", f"height {height}", "ppu 64",
             f"# source canvas {frames[0][8][0]}x{frames[0][8][1]}, pivot {pivot[0]},{pivot[1]} bottom-left; frames trimmed to alpha bbox"]
    for i, (p, f, col, msk, l, t, r, b, (cw, ch)) in enumerate(frames):
        px, py = placements[i]
        atlas.paste(col, (px, py))
        atlas_m.paste(msk, (px, py))
        w, h = col.size
        unity_y = height - (py + h)
        pivot_x = (pivot[0] - l) / w
        pivot_y = (pivot[1] - (ch - b)) / h
        lines.append(f"frame {p} {f} {px} {unity_y} {w} {h} {pivot_x:.6f} {pivot_y:.6f}")
    dest = os.path.join(OUT, "packed", folder)
    os.makedirs(dest, exist_ok=True)
    atlas_path = os.path.join(dest, "atlas.png")
    mask_out = os.path.join(dest, "atlas_m.png")
    atlas.save(atlas_path, optimize=True)
    atlas_m.save(mask_out, optimize=True)
    lines.insert(4, f"sha256 {sha256(atlas_path)}")
    lines.insert(5, f"masksha256 {sha256(mask_out)}")
    with open(os.path.join(dest, "atlas.txt"), "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(lines) + "\n")
    # Editor icon: the front rest pose scaled into 44x55.
    icon_dir = os.path.join(OUT, "packed", "assets")
    os.makedirs(icon_dir, exist_ok=True)
    icon_facing = 1 if kind == "fishing" else 3  # side view reads as a boat at 44 pixels
    front = [fr for fr in frames if fr[0] == 0 and fr[1] == icon_facing][0][2].copy()
    front.thumbnail((44, 55), Image.LANCZOS)
    icon = Image.new("RGBA", (44, 55), (0, 0, 0, 0))
    icon.paste(front, ((44 - front.size[0]) // 2, (55 - front.size[1]) // 2))
    icon.save(os.path.join(icon_dir, f"menu_{kind}.png"))
    print(f"{kind}: {len(frames)} frames -> {width}x{height} atlas at {dest}")
    return True


def main():
    with open(CONFIG, "r", encoding="utf-8") as fh:
        config = json.load(fh)
    ok = True
    for kind, folder in SHIPS:
        asset = config["assets"][folder]
        ok &= pack(kind, folder, tuple(asset["pivot_px"]))
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
