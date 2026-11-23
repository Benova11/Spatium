#!/usr/bin/env python3
"""Billowing steam/smoke sprite sheet (Sprint 6 T2), our own output: a 2x2 atlas of cauliflower puffs — clusters of spheres with a
noisy surface, their height field lit from above. RGBA: R = the puff's top-lit shading (0.5 = side-on), G = its thickness, B = R,
A = coverage. The smoke shader (Spatium/FX/Smoke) uses R for a dense billow's sunlit side and A for its coverage.
Usage: gen_billow.py <out.png> [tile=256] [seed=11]"""
import sys, zlib, struct
import numpy as np


def value_noise(rng, n, cells_list):
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    noise = np.zeros((n, n), np.float32)
    amp, total = 1.0, 0.0
    for cells in cells_list:
        g = rng.random((cells + 1, cells + 1)).astype(np.float32)
        gx = x / n * cells
        gy = y / n * cells
        x0 = np.floor(gx).astype(int)
        y0 = np.floor(gy).astype(int)
        fx = gx - x0
        fy = gy - y0
        fx = fx * fx * (3 - 2 * fx)
        fy = fy * fy * (3 - 2 * fy)
        v = (g[y0, x0] * (1 - fx) + g[y0, x0 + 1] * fx) * (1 - fy) + (g[y0 + 1, x0] * (1 - fx) + g[y0 + 1, x0 + 1] * fx) * fy
        noise += amp * v
        total += amp
        amp *= 0.55
    return noise / total


def tile(rng, n):
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    u = (x + 0.5) / n * 2 - 1
    v = 1 - (y + 0.5) / n * 2          # +v up (PNG rows run top to bottom)
    height = np.full((n, n), -1.0, np.float32)
    count = rng.integers(14, 22)
    for _ in range(count):
        a = rng.random() * 2 * np.pi
        d = np.sqrt(rng.random()) * 0.5
        cx, cy = np.cos(a) * d, np.sin(a) * d * 0.85 + 0.05
        r = 0.16 + rng.random() * 0.26
        r = min(r, 0.95 - np.hypot(cx, cy))
        dd = (u - cx) ** 2 + (v - cy) ** 2
        h = np.sqrt(np.clip(r * r - dd, 0, None)) - np.where(dd > r * r, 1.0, 0.0)
        height = np.maximum(height, h)
    detail = value_noise(rng, n, (8, 16, 32, 64)) - 0.5
    inside = height > 0
    height = np.where(inside, height + detail * 0.07, height)
    # Coverage: the union's footprint, eroded at the rim by the noise (wispy edges).
    edge = np.clip(height * 4.0 + detail * 1.1, 0, 1)
    # Soft, wispy rims: the billows of a cloud overlap and merge; a hard rim reads as a cut-out.
    alpha = edge ** 1.7 * np.clip((1.0 - np.hypot(u, v)) * 2.5, 0, 1)
    # Normals from the height field; top light (from +v, a little toward the viewer).
    gy_, gx_ = np.gradient(np.where(inside, height, 0.0))
    nx = -gx_ * n * 0.5
    ny = gy_ * n * 0.5                 # rows run down: flip
    nz = np.ones_like(nx)
    norm = np.sqrt(nx * nx + ny * ny + nz * nz)
    light = np.array([0.15, 0.75, 0.64])
    light /= np.linalg.norm(light)
    lambert = (nx * light[0] + ny * light[1] + nz * light[2]) / norm
    shade = np.clip(0.5 + 0.5 * lambert, 0, 1)
    thickness = np.clip(height / 0.4, 0, 1)
    return np.stack([shade, thickness, shade, alpha], -1)


def main():
    out = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 256
    seed = int(sys.argv[3]) if len(sys.argv) > 3 else 11
    rng = np.random.default_rng(seed)
    atlas = np.zeros((2 * n, 2 * n, 4), np.float32)
    for k in range(4):
        r, c = divmod(k, 2)
        atlas[r * n:(r + 1) * n, c * n:(c + 1) * n] = tile(rng, n)
    data = (np.clip(atlas, 0, 1) * 255 + 0.5).astype(np.uint8)
    raw = b''.join(b'\x00' + data[i].tobytes() for i in range(2 * n))

    def chunk(t, d):
        return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)

    with open(out, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', 2 * n, 2 * n, 8, 6, 0, 0, 0))
                + chunk(b'IDAT', zlib.compress(raw, 6)) + chunk(b'IEND', b''))
    print(out, 2 * n)


main()
