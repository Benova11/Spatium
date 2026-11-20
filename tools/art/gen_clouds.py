#!/usr/bin/env python3
"""Procedural global cloud-cover map (equirectangular, seamless on the sphere), our own output.
Usage: python3 tools/art/gen_clouds.py <out.png> [width=4096] [seed=7]"""
import sys, zlib, struct
import numpy as np

def perlin3(p, seed):
    rng = np.random.default_rng(seed)
    perm = rng.permutation(256).astype(np.int32)
    perm = np.concatenate([perm, perm])
    grads = rng.normal(size=(256, 3)); grads /= np.linalg.norm(grads, axis=1, keepdims=True)
    pi = np.floor(p).astype(np.int32); pf = p - pi
    u = pf * pf * pf * (pf * (pf * 6 - 15) + 10)
    def g(dx, dy, dz):
        h = perm[(perm[(perm[(pi[..., 0] + dx) & 255] + pi[..., 1] + dy) & 255] + pi[..., 2] + dz) & 255]
        d = pf - np.array([dx, dy, dz], dtype=np.float32)
        return np.einsum('...k,...k->...', grads[h].astype(np.float32), d)
    x0 = g(0,0,0)*(1-u[...,0]) + g(1,0,0)*u[...,0]
    x1 = g(0,1,0)*(1-u[...,0]) + g(1,1,0)*u[...,0]
    x2 = g(0,0,1)*(1-u[...,0]) + g(1,0,1)*u[...,0]
    x3 = g(0,1,1)*(1-u[...,0]) + g(1,1,1)*u[...,0]
    y0 = x0*(1-u[...,1]) + x1*u[...,1]; y1 = x2*(1-u[...,1]) + x3*u[...,1]
    return y0*(1-u[...,2]) + y1*u[...,2]

def fbm(p, seed, octaves, lac=2.03, gain=0.5):
    a, f, s, n = 1.0, 1.0, 0.0, 0.0
    for o in range(octaves):
        s += a * perlin3(p * f, seed + o); n += a; a *= gain; f *= lac
    return s / n

def main():
    out = sys.argv[1]; w = int(sys.argv[2]) if len(sys.argv) > 2 else 4096; seed = int(sys.argv[3]) if len(sys.argv) > 3 else 7
    h = w // 2
    rows = []
    for y0 in range(0, h, 128):                      # strips keep memory modest
        ys = np.arange(y0, min(y0 + 128, h))
        lat = (0.5 - (ys + 0.5) / h) * np.pi
        lon = ((np.arange(w) + 0.5) / w) * 2 * np.pi - np.pi
        LON, LAT = np.meshgrid(lon, lat)
        p = np.stack([np.cos(LAT)*np.cos(LON), np.sin(LAT), np.cos(LAT)*np.sin(LON)], -1).astype(np.float32)
        # domain warp: large swirls, stretched along latitude circles (zonal flow)
        warp = np.stack([fbm(p*2.1 + 11.3, seed+100, 3), fbm(p*2.1 + 37.7, seed+200, 3), fbm(p*2.1 + 71.9, seed+300, 3)], -1)
        q = p * np.array([1.0, 1.9, 1.0], dtype=np.float32) + 0.55 * warp
        base = fbm(q * 3.2, seed, 7)                 # weather systems
        detail = fbm(q * 14.0 + 5.0, seed + 50, 5)   # cells / streets
        n = base * 0.75 + detail * 0.25
        # climatology: ITCZ near the equator, clear subtropics, storm tracks at mid latitudes, polar stratus
        al = np.abs(LAT)
        bias = (0.10*np.exp(-(al/0.14)**2) - 0.10*np.exp(-((al-0.44)/0.16)**2)
                + 0.12*np.exp(-((al-0.92)/0.22)**2) + 0.05*np.exp(-((al-1.4)/0.25)**2))
        c = np.clip((n + bias + 0.03) * 3.4, 0, 1)
        c = c * c * (3 - 2 * c)
        rows.append((c * 255 + 0.5).astype(np.uint8))
    img = np.concatenate(rows, 0)
    raw = b''.join(b'\x00' + img[y].tobytes() for y in range(h))
    def chunk(t, d): return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    with open(out, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 0, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 6)) + chunk(b'IEND', b''))
    print(f'{out}: {w}x{h}, mean cover {img.mean()/255:.2f}')

main()
