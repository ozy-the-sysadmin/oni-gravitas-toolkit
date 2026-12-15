"""Builds the wormhole markers' kanim (src/GravitasToolkit/anim/gravitas/gt_wormholes) from the approved cut-outs,
wormhole.png and white_hole.png (transparent). The art job is local and git-ignored; the generated kanim is committed.
Run: python tools/SpaceArt/wormholes.py <folder of approved PNGs>

One symbol and one single-frame anim per mouth, named alike, still. Centred on the hex and smaller than the derelicts
(300 units in a 436-unit hex), so the hex shows around them."""
import os
import sys
from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SeasonalArt'))
import kanim  # noqa: E402

SRC = sys.argv[1]
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(REPO, 'src', 'GravitasToolkit', 'anim', 'gravitas', 'gt_wormholes')
UNITS = 240                                   # diameter in anim units
PX_PER_UNIT = 1.0
MOUTHS = ['wormhole', 'white_hole']


def frame(name):
    im = Image.open(os.path.join(SRC, name + '.png')).convert('RGBA')
    im = im.crop(im.getchannel('A').point(lambda v: 255 if v > 2 else 0).getbbox())
    size = round(UNITS * PX_PER_UNIT)
    im = im.resize((size, size), Image.LANCZOS)
    half = UNITS / 2
    return kanim.Frame(im, (-half, -half, half, half))


symbols = {name: [frame(name)] for name in MOUTHS}
anims = {name: [[(name, 0, 1.0)]] for name in MOUTHS}
print(kanim.write(OUT, 'gt_wormholes', symbols, anims))
