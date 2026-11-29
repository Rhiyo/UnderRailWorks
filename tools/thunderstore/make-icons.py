#!/usr/bin/env python3
# Placeholder package icons for Thunderstore (256x256 PNG, required): lettering only, no game art.
# Usage: make-icons.py <out folder> <Name>=<letters>[:<label>] ...   e.g. UnderRailWorks=URW:WORKS WallVision=WV
# A real icon replaces one: put tools/thunderstore/icons/<Name>.png in the repo (package.sh prefers it).
import sys
from PIL import Image, ImageDraw, ImageFont

BOLD = ["/usr/share/fonts/noto/NotoSans-Black.ttf", "/usr/share/fonts/TTF/DejaVuSans-Bold.ttf",
        "/usr/share/fonts/liberation/LiberationSans-Bold.ttf"]

def font(size):
    for f in BOLD:
        try: return ImageFont.truetype(f, size)
        except OSError: pass
    return ImageFont.load_default()

def fit(draw, text, width, start):
    size = start
    while size > 10:
        f = font(size)
        l, t, r, b = draw.textbbox((0, 0), text, font=f)
        if r - l <= width: return f
        size -= 4
    return font(size)

def icon(path, letters, label):
    im = Image.new("RGB", (256, 256), (24, 22, 20))
    d = ImageDraw.Draw(im)
    rust, dim = (214, 110, 32), (120, 66, 24)
    d.rectangle([10, 10, 245, 245], outline=dim, width=4)
    d.rectangle([22, 22, 233, 233], outline=rust, width=6)
    f = fit(d, letters, 180, 120)
    l, t, r, b = d.textbbox((0, 0), letters, font=f)
    y = 128 - (b - t) // 2 - t - (16 if label else 0)
    d.text((128 - (r - l) // 2 - l, y), letters, font=f, fill=rust)
    if label:
        g = fit(d, label, 170, 30)
        l, t, r, b = d.textbbox((0, 0), label, font=g)
        d.text((128 - (r - l) // 2 - l, 186 - t), label, font=g, fill=(200, 190, 175))
    im.save(path)

out = sys.argv[1]
for arg in sys.argv[2:]:
    name, spec = arg.split("=", 1)
    letters, _, label = spec.partition(":")
    icon(f"{out}/{name}.png", letters, label)
