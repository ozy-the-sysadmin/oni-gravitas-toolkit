"""Builds the wormhole markers' kanim (src/GravitasToolkit/anim/gravitas/gt_wormholes) from the approved cut-outs,
wormhole.png and white_hole.png (transparent). The art job is local and git-ignored; the generated kanim is committed.
Run: python tools/SpaceArt/wormholes.py <folder of approved PNGs>

One symbol and one single-frame anim per mouth, named alike, still. Centred on the hex and smaller than the derelicts
(300 units in a 436-unit hex), so the hex shows around them. The outer edge fades out (FADE, shares of the radius):
the drawn outline and the rim's outside go, so the rim glows out into space."""
import os
import sys
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SeasonalArt'))
import kanim  # noqa: E402

SRC = sys.argv[1]
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(REPO, 'src', 'GravitasToolkit', 'anim', 'gravitas', 'gt_wormholes')
UNITS = 240                                   # diameter in anim units
PX_PER_UNIT = 1.0
MOUTHS = ['wormhole', 'white_hole']
# Alpha 1 inside the first radius, 0 beyond the second: the wormhole keeps its gold rim, the white hole glows out.
FADE = {'wormhole': (0.80, 1.0), 'white_hole': (0.62, 0.98)}


def frame(name):
    im = Image.open(os.path.join(SRC, name + '.png')).convert('RGBA')
    im = im.crop(im.getchannel('A').point(lambda v: 255 if v > 2 else 0).getbbox())
    size = round(UNITS * PX_PER_UNIT)
    im = im.resize((size, size), Image.LANCZOS)
    yy, xx = np.mgrid[0:size, 0:size]
    r = np.hypot(xx - (size - 1) / 2, yy - (size - 1) / 2) / (size / 2)
    inner, outer = FADE[name]
    t = np.clip((r - inner) / (outer - inner), 0, 1)
    fade = 1 - t * t * (3 - 2 * t)
    a = np.asarray(im.getchannel('A'), dtype=float) * fade
    im.putalpha(Image.fromarray(a.astype(np.uint8)))
    half = UNITS / 2
    return kanim.Frame(im, (-half, -half, half, half))


symbols = {name: [frame(name)] for name in MOUTHS}
anims = {name: [[(name, 0, 1.0)]] for name in MOUTHS}
print(kanim.write(OUT, 'gt_wormholes', symbols, anims))
