"""Builds the Christmas skin and artwork kanims (src/GravitasToolkit/anim/gravitas/) from the approved Gemini sheets,
cut at their full resolution and placed in anim units as the in-game mock-up placed them
(documentation/seasonal-content.md):
  gt_xmas_bed    Comfy Bed skin: gingerbread house (bed-shape sheet, cell B, 60 units right of the bed's origin)
  gt_xmas_light  Ceiling Light skin: striped bauble (light sheet, variant D, on and off)
  gt_xmas_snowman  Ice Sculpture artwork, okay quality (snowman sheet, S3)
  gt_xmas_snowpile Ice Sculpture artwork, ugly quality (snowman sheet, S7)
The art job (sheets, the vanilla exports the variants are fitted to) is local and git-ignored; the kanims are committed.
Run: python tools/SeasonalArt/skins.py <art job folder> <light sheet> <snowman sheet> <bed-shape sheet>"""
import json
import os
import sys
from collections import deque

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kanim  # noqa: E402

JOB, LIGHT, SNOW, BEDS = sys.argv[1:5]
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(REPO, 'src', 'GravitasToolkit', 'anim', 'gravitas')


def render(folder, anim):
    """Frame 0 of an exported anim at 1 px per anim unit -> (RGBA array, origin x, origin y in px)."""
    d = json.load(open(os.path.join(JOB, folder, 'data.json')))
    items = []
    for sym, fr, a, b, tx, c, dd, ty, alpha in d['anims'][anim]['frames'][0]:
        key = f'{sym}_{fr}'
        x0, y0, x1, y1 = d['sprites'][key][:4]
        pts = [(a * x + b * y + tx, c * x + dd * y + ty) for x, y in ((x0, y0), (x1, y0), (x0, y1), (x1, y1))]
        items.append((key, (a, b, tx, c, dd, ty), (x0, y0, x1, y1), pts))
    xs = [p[0] for it in items for p in it[3]]
    ys = [p[1] for it in items for p in it[3]]
    minx, miny = min(xs) - 4, min(ys) - 4
    W, H = int(max(xs) + 4 - minx) + 1, int(max(ys) + 4 - miny) + 1
    canvas = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for key, (a, b, tx, c, dd, ty), (x0, y0, x1, y1), _ in reversed(items):
        spr = Image.open(os.path.join(JOB, folder, key + '.png')).convert('RGBA')
        ku, kv = (x1 - x0) / spr.size[0], (y1 - y0) / spr.size[1]
        A = np.array([[a * ku, b * kv, a * x0 + b * y0 + tx], [c * ku, dd * kv, c * x0 + dd * y0 + ty], [0, 0, 1]])
        S = np.array([[1, 0, -minx], [0, 1, -miny], [0, 0, 1]])
        M = np.linalg.inv(S @ A)
        canvas = Image.alpha_composite(canvas, spr.transform((W, H), Image.AFFINE, tuple(M[:2].flatten()), resample=Image.BICUBIC))
    return np.array(canvas), -minx, -miny


def key_green(img):
    a = np.array(img.convert('RGB')).astype(np.int32)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    dom = g - np.maximum(r, b)
    alpha = np.clip((100 - dom) * 255 / 75, 0, 255)
    out = a.copy()
    out[..., 1] = np.where(dom > 0, np.maximum(r, b), g)
    return np.dstack([out, alpha]).astype(np.uint8)


def objects(rgba, min_px):
    """Opaque blobs surrounded by green (4-neighbour on a 1/4 grid), in reading order, as (x0, y0, x1, y1)."""
    m = rgba[::4, ::4, 3] > 128
    seen = np.zeros_like(m)
    boxes = []
    H, W = m.shape
    for y in range(H):
        for x in range(W):
            if m[y, x] and not seen[y, x]:
                q = deque([(y, x)])
                seen[y, x] = True
                pts = []
                while q:
                    cy, cx = q.popleft()
                    pts.append((cy, cx))
                    for ny, nx in ((cy + 1, cx), (cy - 1, cx), (cy, cx + 1), (cy, cx - 1)):
                        if 0 <= ny < H and 0 <= nx < W and m[ny, nx] and not seen[ny, nx]:
                            seen[ny, nx] = True
                            q.append((ny, nx))
                touches = any(p[0] in (0, H - 1) or p[1] in (0, W - 1) for p in pts)
                if len(pts) * 16 >= min_px and not touches:
                    ys = [p[0] for p in pts]
                    xs = [p[1] for p in pts]
                    boxes.append((min(xs) * 4, min(ys) * 4, max(xs) * 4 + 4, max(ys) * 4 + 4))
    boxes.sort(key=lambda b: (b[1] + b[3]) / 2)
    rows = []
    for b in boxes:
        if rows and (b[1] + b[3]) / 2 < max(r[3] for r in rows[-1]):
            rows[-1].append(b)
        else:
            rows.append([b])
    return [b for r in rows for b in sorted(r)]


def fit(var, ref, region=None):
    """(scale, dx, dy) with ref px = var px * scale + (dx, dy), by best mask agreement (the mock-up's fit)."""
    refm, varm = ref[..., 3] > 128, var[..., 3] > 128
    rh, rw = refm.shape
    ys, xs = np.nonzero(refm)
    ry1, rx0, rx1, ry0 = ys.max(), xs.min(), xs.max(), ys.min()
    vys, vxs = np.nonzero(varm)
    vy0, vy1, vx0, vx1 = vys.min(), vys.max(), vxs.min(), vxs.max()
    base = (ry1 - ry0) / max(1, vy1 - vy0) if region is None else (rx1 - rx0) / max(1, vx1 - vx0)
    small = 0.25
    refS = np.array(Image.fromarray(refm.astype(np.uint8) * 255).resize((int(rw * small), int(rh * small)))) > 128
    rows = np.ones(refS.shape[0], bool)
    if region:
        rows[:] = False
        rows[int(region[0] * refS.shape[0]):int(region[1] * refS.shape[0])] = True
    best = (-1, None)
    for s in np.linspace(base * 0.85, base * 1.15, 31):
        vw, vh = int(varm.shape[1] * s * small), int(varm.shape[0] * s * small)
        if vw < 4 or vh < 4:
            continue
        v = np.array(Image.fromarray(varm.astype(np.uint8) * 255).resize((vw, vh))) > 128
        cy0 = int(ry1 * small - vy1 * s * small)
        cx0 = int((rx0 + rx1) / 2 * small - (vx0 + vx1) / 2 * s * small)
        for dy in range(cy0 - 10, cy0 + 11):
            for dx in range(cx0 - 10, cx0 + 11):
                canvas = np.zeros_like(refS)
                y0, x0 = max(0, dy), max(0, dx)
                y1, x1 = min(refS.shape[0], dy + vh), min(refS.shape[1], dx + vw)
                if y1 <= y0 or x1 <= x0:
                    continue
                canvas[y0:y1, x0:x1] = v[y0 - dy:y1 - dy, x0 - dx:x1 - dx]
                a, b = canvas[rows], refS[rows]
                iou = (a & b).sum() / max(1, (a | b).sum())
                if iou > best[0]:
                    best = (iou, (s, dx / small, dy / small))
    return best[1]


def frame(rgba, x0u, y0u, units_per_px):
    """A kanim frame from an RGBA crop whose top-left is at (x0u, y0u) anim units; trimmed to its opaque part."""
    im = Image.fromarray(rgba)
    bx0, by0, bx1, by1 = im.getchannel('A').point(lambda v: 255 if v > 8 else 0).getbbox()
    im = im.crop((bx0, by0, bx1, by1))
    k = units_per_px
    return kanim.Frame(im, (x0u + bx0 * k, y0u + by0 * k, x0u + bx1 * k, y0u + by1 * k))


def fitted(var, ref_key, region=None):
    ref, ox, oy = refs[ref_key]
    s, dx, dy = fit(var, ref, region)
    return frame(var, dx - ox, dy - oy, s)


def still(symbol, frames):
    return [[(symbol, 0, 1.0)]] * frames


refs = {
    'light_on': render('ceilinglight', 'on'),
    'light_off': render('ceilinglight', 'off'),
    'ice_good': render('icesculpture', 'idle'),
}
report = []

# the bed: cell B of the bed-shape sheet, its bed origin and scale from the sheet's cells, 60 units right
cells = {c['id']: c for c in json.load(open(os.path.join(JOB, 'sheet-bed-shape.cells.json')))}
shapes = Image.open(BEDS).convert('RGB')
ss = shapes.size[0] / 1500
c = cells['B']
cx, cy, cw, ch = c['cell']
bx, by = c['origin']
part = key_green(shapes.crop((round(cx * ss) + 3, round(cy * ss) + 3, round((cx + cw) * ss) - 3, round((cy + ch) * ss) - 3)))
bed = frame(part, ((cx * ss + 3) / ss - bx) / c['scale'] + 60, ((cy * ss + 3) / ss - by) / c['scale'], 1 / (c['scale'] * ss))
report.append(kanim.write(os.path.join(OUT, 'gt_xmas_bed'), 'gt_xmas_bed', {'bed': [bed]}, {
    'off': still('bed', 5), 'working_pre': still('bed', 10), 'working_loop': still('bed', 60),
    'working_pst': still('bed', 12), 'place': still('bed', 5), 'ui': still('bed', 4)}))

# the light: variant D (the 7th and 8th lamps of the sheet: on, off)
light = key_green(Image.open(LIGHT))
lamps = objects(light, 5000)
assert len(lamps) == 8, f'{len(lamps)} lamps on the light sheet'
on = fitted(light[lamps[6][1]:lamps[6][3], lamps[6][0]:lamps[6][2]], 'light_on')
off = fitted(light[lamps[7][1]:lamps[7][3], lamps[7][0]:lamps[7][2]], 'light_off')
report.append(kanim.write(os.path.join(OUT, 'gt_xmas_light'), 'gt_xmas_light', {'lit': [on], 'unlit': [off]}, {
    'off': still('unlit', 4), 'on': still('lit', 4), 'place': still('unlit', 4), 'ui': still('lit', 4)}))

# the snowmen: S3 (okay) and S7 (ugly), fitted on the vanilla okay sculpture's base
snow = key_green(Image.open(SNOW))
snows = objects(snow, 20000)
for name, idx, anim in (('gt_xmas_snowman', 2, 'snowman'), ('gt_xmas_snowpile', 6, 'snowpile')):
    x0, y0, x1, y1 = snows[idx]
    f = fitted(snow[y0:y1, x0:x1], 'ice_good', region=(0.62, 1.0))
    report.append(kanim.write(os.path.join(OUT, name), name, {anim: [f]},
                              {anim: still(anim, 4), 'ui': still(anim, 4), 'place': still(anim, 4)}))
for line in report:
    print(line)
for name, fr in (('bed', bed), ('light on', on), ('light off', off)):
    print(name, 'box', [round(v) for v in fr.box], 'px', fr.image.size)
