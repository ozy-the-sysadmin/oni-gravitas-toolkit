"""Shrinks option preview pictures for shipping (src/GravitasToolkit/previews/<FeatureId>.png).

Reads the 480x270 pictures that tests/PreviewShots.cs writes (ToolkitProbe's state folder, "previews"), turns each
into a 256-colour palette PNG (no dithering: the pictures are interface and flat game art) and writes it to the
target folder. Needs Pillow (`python -m pip install Pillow`, in a virtual environment of your choice).

    python tools/previews.py <from folder> <to folder> [FeatureId ...]

Without ids, every PNG in the source folder is converted. No metadata is written.
"""
import os
import sys

from PIL import Image


def shrink(src: str, dst: str) -> int:
    with Image.open(src) as img:
        rgb = img.convert("RGB")
        if rgb.size != (480, 270):
            raise SystemExit(f"{src}: {rgb.size[0]}x{rgb.size[1]}, expected 480x270")
        pal = rgb.quantize(colors=256, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
        pal.save(dst, format="PNG", optimize=True)
    return os.path.getsize(dst)


def main(argv: list) -> None:
    if len(argv) < 3:
        raise SystemExit(__doc__)
    src_dir, dst_dir = argv[1], argv[2]
    ids = argv[3:] or sorted(os.path.splitext(f)[0] for f in os.listdir(src_dir) if f.lower().endswith(".png"))
    total = 0
    for fid in ids:
        size = shrink(os.path.join(src_dir, fid + ".png"), os.path.join(dst_dir, fid + ".png"))
        total += size
        print(f"{fid}.png {size // 1024} KB")
    print(f"{len(ids)} pictures, {total // 1024} KB")


if __name__ == "__main__":
    main(sys.argv)
