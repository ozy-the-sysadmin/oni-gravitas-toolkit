"""Builds the Large Gravitas Habitat's kanim (src/GravitasToolkit/anim/gravitas/gt_habitat) from the approved cut-out,
habitat.png (transparent). The art job is local and git-ignored; the generated kanim is committed.
Run: python tools/SpaceArt/habitat.py <folder of the approved PNG>

The habitat keeps the game's rocket_habitat_medium_module_kanim and its anims (the door opening, Duplicants walking in,
the gas puff): only its still symbols are overridden at run time with this build's. "part", the hull, becomes the whole
picture, doorway open and empty for the game's door drawn over it; "windows", "floor" and "railing_fg" become empty
(the picture has its own windows and base). Symbol frames are placed by the game's anim elements, so each frame box is
given in its symbol's own space: the picture's box in the anim (x -506..480, y -800..26) minus the "part" element's
offset (-6.2, 10.9)."""
import os
import sys
from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SeasonalArt'))
import kanim  # noqa: E402

SRC = sys.argv[1]
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(REPO, 'src', 'GravitasToolkit', 'anim', 'gravitas', 'gt_habitat')
BOX = (-506, -800, 480, 26)
PART_AT = (-6.2, 10.9)

im = Image.open(os.path.join(SRC, 'habitat.png')).convert('RGBA')
im = im.crop(im.getchannel('A').point(lambda v: 255 if v > 2 else 0).getbbox())
im = im.resize((BOX[2] - BOX[0], BOX[3] - BOX[1]), Image.LANCZOS)
part = kanim.Frame(im, (BOX[0] - PART_AT[0], BOX[1] - PART_AT[1], BOX[2] - PART_AT[0], BOX[3] - PART_AT[1]))
empty = kanim.Frame(Image.new('RGBA', (2, 2), (0, 0, 0, 0)), (-1, -1, 1, 1))
symbols = {'part': [part], 'windows': [empty], 'floor': [empty], 'railing_fg': [empty]}
print(kanim.write(OUT, 'gt_habitat', symbols, {'ui': [[('part', 0, 1.0)]]}))
