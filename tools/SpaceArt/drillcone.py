"""Builds the Gravitas Drillcone's kanim (src/GravitasToolkit/anim/gravitas/gt_drillcone) from the approved cut-out,
drillcone.png (transparent). The art job is local and git-ignored; the generated kanim is committed.
Run: python tools/SpaceArt/drillcone.py <folder of the approved PNG>

It takes the place of rocket_nosecone_gathering_kanim on a Drillcone marked as Gravitas, so it has that kanim's anims,
all showing the one still picture (the game's folds its gears when the rocket is ready to launch; ours stays as is).
The diamond meter stays the game's own: the meter keeps the game kanim, and our "meter_target" symbol, invisible,
repeats the game's (same box, same place) so the meter sits where it does on the game module.
The picture covers the game module's box (848 x 932 anim units, x -420..428, y -914..18 around the pivot)."""
import os
import sys
from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SeasonalArt'))
import kanim  # noqa: E402

SRC = sys.argv[1]
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(REPO, 'src', 'GravitasToolkit', 'anim', 'gravitas', 'gt_drillcone')
BOX = (-420, -914, 428, 18)
TARGET_BOX = (-69.925, -196.25, 70.075, 7.75)            # the game's meter_target symbol
TARGET_AT = (1, 0, 189.9, 0, 1, -349.25)                 # and its place in the game's anims

im = Image.open(os.path.join(SRC, 'drillcone.png')).convert('RGBA')
im = im.crop(im.getchannel('A').point(lambda v: 255 if v > 2 else 0).getbbox())
body = kanim.Frame(im.resize((BOX[2] - BOX[0], BOX[3] - BOX[1]), Image.LANCZOS), BOX)
target = kanim.Frame(Image.new('RGBA', (2, 2), (0, 0, 0, 0)), TARGET_BOX)

still = [[('meter_target', 0, 1.0, TARGET_AT), ('body', 0, 1.0)]]
anims = {name: still for name in ('grounded', 'launch_pre', 'launch', 'ready_to_launch')}
anims['place'] = [[('body', 0, 1.0)]]
anims['ui'] = [[('body', 0, 1.0)]]
print(kanim.write(OUT, 'gt_drillcone', {'body': [body], 'meter_target': [target]}, anims))
