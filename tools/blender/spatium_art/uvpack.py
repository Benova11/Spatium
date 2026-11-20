"""Deterministic island packer: uniform texel density, shelf first-fit, 90-degree rotation allowed.

Islands are analytic rectangles in metres (from geom.Mesh.islands). The packer finds the largest uniform scale
(px per metre) at which every island fits the square texture with `pad` texels between islands, then returns a
transform per island key that LOD1/LOD2 reuse unchanged.
"""
import math


def _try(rects, S, T, pad):
    """rects: list of (key, w, h, density). Returns placements or None."""
    items = []
    for key, w, h, dens in rects:
        pw, ph = w * S * dens, h * S * dens
        rot = ph > pw
        if rot:
            pw, ph = ph, pw
        items.append((key, pw + pad, ph + pad, rot))
    items.sort(key=lambda it: (-round(it[2], 3), -round(it[1], 3), it[0]))
    limit = T - 2 * pad  # a full pad inside every border: LOD1/2 may overshoot LOD0 bounds by millimetres
    shelves = []  # [y, height, used_x]
    out = {}
    y_top = 0.0
    for key, w, h, rot in items:
        if w > limit:
            return None
        placed = False
        for sh in shelves:
            if h <= sh[1] + 1e-9 and sh[2] + w <= limit:
                out[key] = (pad + sh[2], pad + sh[0], rot)
                sh[2] += w
                placed = True
                break
        if not placed:
            if y_top + h > limit:
                return None
            shelves.append([y_top, h, w])
            out[key] = (pad, pad + y_top, rot)
            y_top += h
    return out


def pack(islands, T, pad):
    """islands: key -> [umin, vmin, umax, vmax, density]. Returns (scale_px_per_m, {key: transform})."""
    rects = [(k, max(b[2] - b[0], 1e-4), max(b[3] - b[1], 1e-4), b[4]) for k, b in sorted(islands.items())]
    hi = T / max(max(w, h) * d for _, w, h, d in rects)
    lo = 0.0
    best = None
    for _ in range(26):
        mid = 0.5 * (lo + hi)
        res = _try(rects, mid, T, pad)
        if res is None:
            hi = mid
        else:
            lo, best = mid, res
    if best is None:
        raise RuntimeError("UV packing failed")
    S = lo
    xf = {}
    for k, b in islands.items():
        x0, y0, rot = best[k]
        xf[k] = (b[0], b[1], b[2], b[3], S * b[4], x0, y0, rot)
    return S, xf


def apply_uv(xf, key, u, v, T, clamp=False):
    umin, vmin, umax, vmax, s, x0, y0, rot = xf[key]
    if clamp:  # LOD1/LOD2: resampled profiles may overshoot the LOD0 island by a few cm
        u, v = min(max(u, umin), umax), min(max(v, vmin), vmax)
    if rot:
        x = x0 + (v - vmin) * s
        y = y0 + (umax - u) * s
    else:
        x = x0 + (u - umin) * s
        y = y0 + (v - vmin) * s
    return x / T, y / T
