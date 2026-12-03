"""Writes a mod kanim (the game's file format, KGlobalAnimParser "BILD" v10 / "ANIM" v5; the same writer as
tools/HairKanim/HairKanim.cs): <dir>/<name>_0.png, <name>_build.bytes, <name>_anim.bytes.

Symbols: {name: [Frame, ...]}; a Frame is an RGBA PIL image and its box (x0, y0, x1, y1) in anim units around the pivot
(y down; 200 units = one cell). Anims: {name: [[Element, ...], ...]} with one list per frame, element 0 in front;
an Element is (symbol, frame, alpha) or (symbol, frame, alpha, (m00, m01, m02, m10, m11, m12))."""
import os
import struct
from PIL import Image

IDENTITY = (1.0, 0.0, 0.0, 0.0, 1.0, 0.0)


class Frame:
    def __init__(self, image, box):
        self.image, self.box = image, box
        self.ax = self.ay = 0


def khash(s):
    n = 0
    for c in s.lower():
        n = (ord(c) + (n << 6) + (n << 16) - n) & 0xFFFFFFFF
    return n - (1 << 32) if n >= 1 << 31 else n


def _kstr(out, s):
    b = s.encode('utf-8')
    out += struct.pack('<i', len(b)) + b


def _hashes(out, names):
    names = list(dict.fromkeys(names))
    out += struct.pack('<i', len(names))
    for n in names:
        out += struct.pack('<i', khash(n))
        _kstr(out, n)


def _pack(frames, pad=2):
    width = 256
    while True:
        x = y = pad
        row, fits = 0, True
        for f in sorted(frames, key=lambda f: -f.image.size[1]):
            w, h = f.image.size
            if w + 2 * pad > width:
                fits = False
                break
            if x + w + pad > width:
                x, y, row = pad, y + row + pad, 0
            f.ax, f.ay = x, y
            x += w + pad
            row = max(row, h)
        height = 1
        while height < y + row + pad:
            height *= 2
        if fits and height <= width * 2:
            return width, height
        width *= 2
        if width > 8192:
            raise ValueError('atlas too large')


def write(directory, name, symbols, anims, fps=30.0):
    os.makedirs(directory, exist_ok=True)
    frames = [f for fs in symbols.values() for f in fs]
    W, H = _pack(frames)
    atlas = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for f in frames:
        atlas.paste(f.image, (f.ax, f.ay))
    atlas.save(os.path.join(directory, name + '_0.png'))

    b = bytearray(b'BILD')
    b += struct.pack('<iii', 10, len(symbols), len(frames))
    _kstr(b, name)
    for sym, fs in symbols.items():
        b += struct.pack('<iiiii', khash(sym), 0, 0, 0, len(fs))
        for i, f in enumerate(fs):
            x0, y0, x1, y1 = f.box
            w, h = f.image.size
            b += struct.pack('<iii', i, 1, 0)
            b += struct.pack('<4f', (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0)
            b += struct.pack('<4f', f.ax / W, f.ay / H, (f.ax + w) / W, (f.ay + h) / H)
    _hashes(b, list(symbols))
    with open(os.path.join(directory, name + '_build.bytes'), 'wb') as fh:
        fh.write(b)

    a = bytearray(b'ANIM')
    a += struct.pack('<Iii', 5, 0, 0)
    a += struct.pack('<i', len(anims))
    most = 1
    for anim, aframes in anims.items():
        _kstr(a, anim)
        a += struct.pack('<ifi', 0, float(fps), len(aframes))
        for elements in aframes:
            boxes = [symbols[e[0]][e[1]].box for e in elements]
            x0, y0 = min(bx[0] for bx in boxes), min(bx[1] for bx in boxes)
            x1, y1 = max(bx[2] for bx in boxes), max(bx[3] for bx in boxes)
            a += struct.pack('<4f', (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0)
            a += struct.pack('<i', len(elements))
            most = max(most, len(elements))
            for z, e in enumerate(elements):
                sym, fr, alpha = e[0], e[1], e[2]
                m00, m01, m02, m10, m11, m12 = e[3] if len(e) > 3 else IDENTITY
                a += struct.pack('<iiii', khash(sym), fr, 0, 0)
                a += struct.pack('<4f', alpha, 1.0, 1.0, 1.0)
                a += struct.pack('<6f', m00, m10, m01, m11, m02, m12)
                a += struct.pack('<f', float(z))
    a += struct.pack('<i', most)
    _hashes(a, list(anims) + list(symbols))
    with open(os.path.join(directory, name + '_anim.bytes'), 'wb') as fh:
        fh.write(a)
    return f'{name}: {len(symbols)} symbols, {len(frames)} images, {len(anims)} anims, atlas {W}x{H}'
