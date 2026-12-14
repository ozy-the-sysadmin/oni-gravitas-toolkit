"""Builds the starmap markers' kanim (src/GravitasToolkit/anim/gravitas/gt_space_markers) from the approved cut-outs, one
transparent PNG per marker named as below. The art job is local and git-ignored; the generated kanim is committed.
Run: python tools/SpaceArt/space_markers.py <folder of approved PNGs>

One symbol and one single-frame anim per marker, named alike. The game's derelict stations are about 300 anim units
across in a 436-unit hex, centred on the hex; the markers match that, the station section a little bigger."""
import os
import sys
from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SeasonalArt'))
import kanim  # noqa: E402

SRC = sys.argv[1]
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(REPO, 'src', 'GravitasToolkit', 'anim', 'gravitas', 'gt_space_markers')
UNITS = 300                                   # longest side in anim units
BIGGER = {'station_section': 360}
PX_PER_UNIT = 1.0                             # texture density: twice the game's half-resolution atlases
MARKERS = ['research_ship', 'cargo_tug', 'mining_drone', 'observatory', 'comms_relay', 'fuel_depot', 'station_section',
           'cryo_pod_1', 'cryo_pod_2', 'vault', 'seed_vault']


def frame(name):
    im = Image.open(os.path.join(SRC, name + '.png')).convert('RGBA')
    im = im.crop(im.getchannel('A').point(lambda v: 255 if v > 2 else 0).getbbox())
    units = BIGGER.get(name, UNITS)
    scale = units * PX_PER_UNIT / max(im.size)
    im = im.resize((round(im.width * scale), round(im.height * scale)), Image.LANCZOS)
    w, h = im.width / PX_PER_UNIT, im.height / PX_PER_UNIT
    return kanim.Frame(im, (-w / 2, -h / 2, w / 2, h / 2))


symbols = {name: [frame(name)] for name in MARKERS}
anims = {name: [[(name, 0, 1.0)]] for name in MARKERS}
print(kanim.write(OUT, 'gt_space_markers', symbols, anims))
