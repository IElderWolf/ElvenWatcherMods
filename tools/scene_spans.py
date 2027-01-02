"""Makes mods-source/SceneOutfits/assets/spans from masks/ and fabric-masks/: only the covered pixels, so that a scene opens faster.

Run it after changing any mask: python3 tools/scene_spans.py
A file whose masks have changed since is not used by the mod: it reads the masks themselves, slower but right.
Needs Pillow and numpy. With --check nothing is written, outdated files are listed.
"""
import struct
import sys
import zlib
from pathlib import Path

import numpy as np
from PIL import Image

ASSETS = Path(__file__).resolve().parent.parent / 'mods-source' / 'SceneOutfits' / 'assets'


def pixels(path):
    # Unity counts rows from the bottom
    return np.array(Image.open(path).convert('RGBA'))[::-1]


def stamp(path):
    data = path.read_bytes() if path.exists() else b''
    return struct.pack('<iI', len(data), zlib.crc32(data) if data else 0)


def spans(mask_path, detail_path):
    mask = pixels(mask_path)
    height, width = mask.shape[:2]
    hair, cloth, armor = (mask[..., i].reshape(-1) for i in range(3))
    detail = np.zeros_like(hair)
    if detail_path.exists():
        d = pixels(detail_path)
        if d.shape == mask.shape:
            detail = d[..., 0].reshape(-1)
    covered = ((hair >= 1) & (hair <= 5)) | (cloth != 0) | (armor != 0) | (detail != 0)
    edges = np.flatnonzero(np.diff(np.concatenate(([0], covered.view(np.int8), [0]))))
    starts, ends = edges[::2].astype('<i4'), edges[1::2].astype('<i4')
    body = starts.tobytes() + (ends - starts).astype('<i4').tobytes() + b''.join(c[covered].tobytes() for c in (hair, cloth, armor, detail))
    deflate = zlib.compressobj(9, zlib.DEFLATED, -15)
    return (b'EWS1' + struct.pack('<ii', width, height) + stamp(mask_path) + stamp(detail_path)
            + struct.pack('<ii', len(starts), int(covered.sum())) + deflate.compress(body) + deflate.flush())


def main():
    check = '--check' in sys.argv
    target = ASSETS / 'spans'
    target.mkdir(exist_ok=True)
    stale = 0
    for mask in sorted((ASSETS / 'masks').glob('*.png')):
        file = target / (mask.stem + '.bin')
        data = spans(mask, ASSETS / 'fabric-masks' / mask.name)
        if not file.exists() or file.read_bytes()[:28] != data[:28]:
            stale += 1
            print('outdated:' if check else 'written:', file.name, len(data))
            if not check:
                file.write_bytes(data)
    print('outdated files:' if check else 'files written:', stale)
    return 1 if check and stale else 0


sys.exit(main())
