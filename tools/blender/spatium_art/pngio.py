"""Minimal deterministic PNG writer/reader (8-bit), no colour-management surprises.

Arrays are (H, W, C) uint8 with row 0 = UV v = 0 (Blender convention); the writer flips to PNG top-first.
"""
import struct
import zlib
import numpy as np

_CT = {1: 0, 2: 4, 3: 2, 4: 6}


def _chunk(tag, data):
    return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)


def write_png(path, arr):
    a = np.ascontiguousarray(np.flipud(arr))
    if a.ndim == 2:
        a = a[:, :, None]
    h, w, c = a.shape
    # PNG "Up" filter (type 2) on every row: compresses smooth texture data well and is fully vectorised.
    up = a.astype(np.int16)
    up[1:] -= a[:-1].astype(np.int16)
    rows = (up % 256).astype(np.uint8).reshape(h, w * c)
    raw = np.concatenate([np.full((h, 1), 2, np.uint8), rows], axis=1)
    raw[0, 0] = 0
    raw[0, 1:] = a[0].reshape(-1)
    data = zlib.compress(raw.tobytes(), 7)
    png = b"\x89PNG\r\n\x1a\n" + _chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, _CT[c], 0, 0, 0))
    png += _chunk(b"IDAT", data) + _chunk(b"IEND", b"")
    with open(path, "wb") as fh:
        fh.write(png)


def read_header(path):
    with open(path, "rb") as fh:
        head = fh.read(33)
    if head[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError(f"{path} is not a PNG")
    w, h, depth, ctype = struct.unpack(">IIBB", head[16:26])
    channels = {0: 1, 4: 2, 2: 3, 6: 4}[ctype]
    return w, h, depth, channels


def read_png(path):
    """Reads PNGs written by write_png (8-bit, filters 0-4). Returns (H, W, C) uint8, row 0 = bottom."""
    with open(path, "rb") as fh:
        buf = fh.read()
    pos, idat = 8, b""
    w = h = c = None
    while pos < len(buf):
        ln, = struct.unpack(">I", buf[pos:pos + 4])
        tag = buf[pos + 4:pos + 8]
        data = buf[pos + 8:pos + 8 + ln]
        if tag == b"IHDR":
            w, h, depth, ctype = struct.unpack(">IIBB", data[:10])
            c = {0: 1, 4: 2, 2: 3, 6: 4}[ctype]
        elif tag == b"IDAT":
            idat += data
        pos += 12 + ln
    raw = np.frombuffer(zlib.decompress(idat), np.uint8).reshape(h, 1 + w * c)
    out = np.zeros((h, w * c), np.int32)
    for y in range(h):
        f, row = raw[y, 0], raw[y, 1:].astype(np.int32)
        prev = out[y - 1] if y else np.zeros(w * c, np.int32)
        if f == 0:
            out[y] = row
        elif f == 2:
            out[y] = (row + prev) % 256
        elif f == 1:
            r = row.copy()
            for x in range(c, w * c):
                r[x] = (r[x] + r[x - c]) % 256
            out[y] = r
        else:
            raise ValueError("unsupported PNG filter")
    return np.flipud(out.reshape(h, w, c).astype(np.uint8))
