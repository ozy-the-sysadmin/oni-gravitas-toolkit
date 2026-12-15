"""Builds the anomaly marker's kanim (src/GravitasToolkit/anim/gravitas/gt_anomaly) from the approved cut-out,
anomaly.png (transparent, lifted off Gemini's dark background). The art job is local and git-ignored; the generated
kanim is committed.
Run: python tools/SpaceArt/anomaly.py <folder of the approved PNG>

One symbol and one single-frame anim, "anomaly", still. Centred on the hex, its glow a little wider than the wormholes
(280 units in a 436-unit hex) since the crack is thin. A soft fade at the rim guarantees no visible square edge."""
import os
import sys
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SeasonalArt'))
import kanim  # noqa: E402

SRC = sys.argv[1]
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(REPO, 'src', 'GravitasToolkit', 'anim', 'gravitas', 'gt_anomaly')
UNITS = 280
FADE = 0.80                                   # alpha untouched inside this share of the radius, 0 at the rim


def frame():
    im = Image.open(os.path.join(SRC, 'anomaly.png')).convert('RGBA')
    im = im.resize((UNITS, UNITS), Image.LANCZOS)
    yy, xx = np.mgrid[0:UNITS, 0:UNITS]
    r = np.hypot(xx - (UNITS - 1) / 2, yy - (UNITS - 1) / 2) / (UNITS / 2)
    t = np.clip((r - FADE) / (1 - FADE), 0, 1)
    alpha = np.asarray(im.getchannel('A'), dtype=float) * (1 - t) ** 2 * (1 + 2 * t)
    im.putalpha(Image.fromarray(alpha.astype(np.uint8)))
    half = UNITS / 2
    return kanim.Frame(im, (-half, -half, half, half))


print(kanim.write(OUT, 'gt_anomaly', {'anomaly': [frame()]}, {'anomaly': [[('anomaly', 0, 1.0)]]}))
