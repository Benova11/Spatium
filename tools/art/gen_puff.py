#!/usr/bin/env python3
"""Soft smoke puff sprite (RGBA: white, alpha = noisy blob), our own output. Usage: gen_puff.py <out.png> [size=256] [seed=3]"""
import sys, zlib, struct
import numpy as np

def main():
    out = sys.argv[1]; n = int(sys.argv[2]) if len(sys.argv) > 2 else 256; seed = int(sys.argv[3]) if len(sys.argv) > 3 else 3
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    u = (x + 0.5) / n * 2 - 1; v = (y + 0.5) / n * 2 - 1
    r = np.sqrt(u * u + v * v)
    # value-noise octaves by upsampling random grids
    noise = np.zeros((n, n), np.float32); amp = 1.0; total = 0.0
    for cells in (4, 8, 16, 32):
        g = rng.random((cells + 1, cells + 1)).astype(np.float32)
        gx = x / n * cells; gy = y / n * cells
        x0 = np.floor(gx).astype(int); y0 = np.floor(gy).astype(int)
        fx = gx - x0; fy = gy - y0
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
        v00 = g[y0, x0]; v10 = g[y0, x0 + 1]; v01 = g[y0 + 1, x0]; v11 = g[y0 + 1, x0 + 1]
        noise += amp * ((v00 * (1 - fx) + v10 * fx) * (1 - fy) + (v01 * (1 - fx) + v11 * fx) * fy)
        total += amp; amp *= 0.5
    noise /= total
    edge = np.clip(1.0 - (r + (noise - 0.5) * 0.55), 0, 1)
    alpha = np.clip(edge * 1.6, 0, 1) ** 1.8 * np.clip((1 - r) * 3, 0, 1)
    shade = 0.82 + 0.18 * noise
    img = np.stack([shade, shade, shade, alpha], -1)
    data = (np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8)
    raw = b''.join(b'\x00' + data[i].tobytes() for i in range(n))
    def chunk(t, d): return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    with open(out, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', n, n, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 6)) + chunk(b'IEND', b''))
    print(out, n)

main()
