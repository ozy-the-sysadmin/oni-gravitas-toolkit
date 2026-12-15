"""Builds the Shielded Sleep Pod's kanim (src/GravitasToolkit/anim/gravitas/gt_sleep_pod) from the approved cut-out,
sleep_pod.png (transparent). The art job is local and git-ignored; the generated kanim is committed.
Run: python tools/SpaceArt/sleep_pod.py <folder of the approved PNG>

A Comfy Bed footprint (4 by 2 cells): the capsule fills the width, stands on the floor, and its cushion meets the body
of a Duplicant playing the game's own sleep animation, which is drawn in front of the bed. Still art: every anim the
Comfy Bed plays shows the one picture."""
import os
import sys
from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SeasonalArt'))
import kanim  # noqa: E402

SRC = sys.argv[1]
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(REPO, 'src', 'GravitasToolkit', 'anim', 'gravitas', 'gt_sleep_pod')
WIDTH = 800                                    # anim units: 4 cells
SINK = 2                                       # below the floor line, so no gap shows under the rounded bottom
ANIMS = ['off', 'working_pre', 'working_loop', 'working_pst', 'place', 'ui']

im = Image.open(os.path.join(SRC, 'sleep_pod.png')).convert('RGBA')
im = im.crop(im.getchannel('A').getbbox())
height = round(im.height * WIDTH / im.width)
im = im.resize((WIDTH, height), Image.LANCZOS)
body = kanim.Frame(im, (-WIDTH / 2, -height + SINK, WIDTH / 2, SINK))
print(kanim.write(OUT, 'gt_sleep_pod', {'pod': [body]}, {a: [[('pod', 0, 1.0)]] for a in ANIMS}))
