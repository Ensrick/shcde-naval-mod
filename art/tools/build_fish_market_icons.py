"""Promote the proposed European-mackerel icon into embeddable Fish UI art.

The editable Blender scene and original CC BY fish model remain local.  The
rendered icon is reproduced by the R7 recipe in art/fishing/MACKEREL_R7.md.
"""

from pathlib import Path
from PIL import Image, ImageEnhance


ROOT = Path(__file__).resolve().parents[2]
source = ROOT / "art/fishing/review/mackerel_market_icon_48x32.png"
target = ROOT / "runtime/assets"
target.mkdir(parents=True, exist_ok=True)
normal = Image.open(source).convert("RGBA")
if normal.size != (48, 32):
    raise ValueError(f"Fish icon changed size: {normal.size}")
normal.save(target / "fish_market_normal.png")
alpha = normal.getchannel("A")
hover = ImageEnhance.Brightness(normal).enhance(1.22)
hover.putalpha(alpha)
hover.save(target / "fish_market_hover.png")
print(target)
