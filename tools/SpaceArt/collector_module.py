"""Builds the Radiation Collector Module's kanim (src/GravitasToolkit/anim/gravitas/gt_collector_module) from the
approved picture, one transparent PNG of the whole module. The art job is local and git-ignored; the generated kanim is
committed.
Run: python tools/SpaceArt/collector_module.py <approved PNG>

It takes the place of rocket_solar_panel_module_kanim, whose set-up the module keeps, so it has the same anims:
- grounded, launch_pre, launch, pre_ready_to_launch, ready_to_launch, pst_ready_to_launch: the module, still, with a
  light glint that sweeps across the glass now and then (our own streak, drawn here);
- place and ui: the module alone (the building placer and the build menu);
- meter: an empty frame for the power meter ModuleSolarPanel attaches at the "meter_target" symbol.
The module covers the game module's box (800 x 246 anim units, x -399..401, y -223..23 around the building's pivot)."""
import os
import sys
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SeasonalArt'))
import kanim  # noqa: E402

SRC = sys.argv[1]
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(REPO, 'src', 'GravitasToolkit', 'anim', 'gravitas', 'gt_collector_module')
BOX = (-399, -223, 401, 23)                   # the game module's art box, anim units
GLASS = (-262, -170, 262, -27)                # the window's glass in that box, inset from its rim
SWEEP, HOLD, LOOP = 8, 2, 120                 # glint drawings, frames each is shown, loop length at 30 fps (4 s)

module = Image.open(SRC).convert('RGBA')
module = module.crop(module.getchannel('A').point(lambda v: 255 if v > 2 else 0).getbbox())
module = module.resize((BOX[2] - BOX[0], BOX[3] - BOX[1]), Image.LANCZOS)   # 1 px per anim unit
body = kanim.Frame(module, BOX)


def glint(k):
    """The streak at step k of the sweep: two slanted bands of light, clipped to the glass."""
    w, h = GLASS[2] - GLASS[0], GLASS[3] - GLASS[1]
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    x = -h * 0.6 + (w + h * 0.6 - 60) * k / (SWEEP - 1)
    for off, width, alpha in ((0, 34, 70), (52, 12, 55)):
        x0 = x + off
        d.polygon([(x0, h), (x0 + width, h), (x0 + width + h * 0.6, 0), (x0 + h * 0.6, 0)], fill=(255, 255, 255, alpha))
    x0, y0, x1, y1 = im.getbbox()
    return kanim.Frame(im.crop((x0, y0, x1, y1)), (GLASS[0] + x0, GLASS[1] + y0, GLASS[0] + x1, GLASS[1] + y1))


empty = kanim.Frame(Image.new('RGBA', (2, 2), (0, 0, 0, 0)), (-1, -1, 1, 1))
target = kanim.Frame(Image.new('RGBA', (2, 2), (0, 0, 0, 0)), (329, -101, 331, -99))

symbols = {'body': [body], 'glint': [glint(k) for k in range(SWEEP)], 'meter_target': [target], 'meter_fill': [empty]}
still = [('meter_target', 0, 1.0), ('body', 0, 1.0)]
loop = [([('glint', f // HOLD, 1.0)] if f < SWEEP * HOLD else []) + still for f in range(LOOP)]
anims = {name: loop for name in ('grounded', 'launch_pre', 'launch', 'pre_ready_to_launch', 'ready_to_launch',
                                 'pst_ready_to_launch')}
anims['place'] = [[('body', 0, 1.0)]]
anims['ui'] = [[('body', 0, 1.0)]]
anims['meter'] = [[('meter_fill', 0, 1.0)]]
print(kanim.write(OUT, 'gt_collector_module', symbols, anims))
