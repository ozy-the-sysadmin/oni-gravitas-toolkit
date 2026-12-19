"""Builds the holiday tree's kanim (src/GravitasToolkit/anim/gravitas/gt_holidaytree) from the approved cut: a "dim"
drawing (the lit tree with its bulbs darkened) and four bulb layers (three twinkle groups and the star). The art job is
local and git-ignored (documentation/seasonal-content.md); the generated kanim is committed.
Run: python tools/SeasonalArt/holiday_tree.py <cut folder> [cut id]

Anims: off (dim, unpowered), on (looping twinkle over the dim drawing), place, ui. Symbol "ui": the build-menu icon."""
import json
import math
import os
import sys
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kanim  # noqa: E402

CUT = sys.argv[1]
ID = sys.argv[2] if len(sys.argv) > 2 else 'F'
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(REPO, 'src', 'GravitasToolkit', 'anim', 'gravitas', 'gt_holidaytree')
FPS = 30
LOOP = 6.6                                   # seconds; the group rhythms divide it so the loop has no jump
GROUPS = [(2.2, 0.0), (3.3, 0.37), (6.6, 0.71)]
GAME_PX_PER_UNIT = 130.909 * 0.005           # the mock's scale: game px per anim unit

meta = json.load(open(os.path.join(CUT, ID + '.json')))
units = meta['full_scale'] / GAME_PX_PER_UNIT  # anim units per full-res px
ox, oy = meta['full_origin']                   # the pot's bottom centre: the building's origin


def frame(layer, im=None):
    im = im or Image.open(os.path.join(CUT, f'{ID}_full_{layer}.png')).convert('RGBA')
    x0, y0, x1, y1 = im.getchannel('A').point(lambda v: 255 if v > 2 else 0).getbbox()
    im = im.crop((x0, y0, x1, y1))
    return kanim.Frame(im, ((x0 - ox) * units, (y0 - oy) * units, (x1 - ox) * units, (y1 - oy) * units))


def level(t, period, phase):
    """A bulb group: lit for about half its period, a quick fade out, dark, a quick fade in."""
    x = (t / period + phase) % 1
    if x < 0.55:
        return 1.0
    if x < 0.62:
        return 1 - (x - 0.55) / 0.07
    if x < 0.93:
        return 0.0
    return (x - 0.93) / 0.07


symbols = {'tree': [frame('dim')], 'bulbs_a': [frame('g1')], 'bulbs_b': [frame('g2')], 'bulbs_c': [frame('g3')],
           'star': [frame('g4')]}
# The build menu takes its icon from a symbol named "ui" (Def.GetSpriteFromKAnimFile): the lit tree, flattened.
flat = Image.open(os.path.join(CUT, f'{ID}_full_dim.png')).convert('RGBA')
for layer in ('g1', 'g2', 'g3', 'g4'):
    flat = Image.alpha_composite(flat, Image.open(os.path.join(CUT, f'{ID}_full_{layer}.png')).convert('RGBA'))
icon = frame(None, flat)
icon.image = icon.image.resize((icon.image.width // 4, icon.image.height // 4), Image.LANCZOS)  # menu size: a quarter is plenty
symbols['ui'] = [icon]
on = []
for i in range(round(LOOP * FPS)):
    t = i / FPS
    star = 0.75 + 0.25 * math.sin(2 * math.pi * 2 * t / LOOP)
    on.append([('star', 0, star)] +
              [(s, 0, level(t, p, ph)) for s, (p, ph) in zip(('bulbs_c', 'bulbs_b', 'bulbs_a'), GROUPS[::-1])] +
              [('tree', 0, 1.0)])
lit = [[('star', 0, 1.0), ('bulbs_c', 0, 1.0), ('bulbs_b', 0, 1.0), ('bulbs_a', 0, 1.0), ('tree', 0, 1.0)]]
dim = [[('tree', 0, 1.0)]]
print(kanim.write(OUT, 'gt_holidaytree', symbols, {'off': dim, 'on': on, 'place': dim, 'ui': lit}, FPS))
box = symbols['tree'][0].box
print('tree box (units)', [round(v, 1) for v in box], 'tiles', round((box[2] - box[0]) / 200, 2), 'x',
      round((box[3] - box[1]) / 200, 2))
