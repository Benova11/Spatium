"""Per-texel surface programs: palette, procedural noise and feature generators, composed in numpy.

The Cycles bake supplies, per texel, the object-space position P, the shading normal N, a material id, a
surface tag and ambient occlusion. A part's `surface(s)` function then writes base colour, roughness,
metallic, a height field (metres) and emission as functions of P -- so panel lines, welds and markings are
placed in true part space, are seamless across UV islands and identical on every LOD. Height becomes the
tangent-space normal map from texel-space gradients (see `height_to_normal`).

All colours are linear; the writer encodes BaseColor/Emissive to sRGB.
"""
import math
import numpy as np
from . import font

TAU = 2 * math.pi


def s2l(c):
    c = np.asarray(c, float)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def l2s(c):
    c = np.clip(c, 0.0, 1.0)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


# name: (linear base colour, roughness, metallic, variation kind). One home for every material value; the
# style bible's palette.md documents these numbers.
PALETTE = {
    "paint_white":     (tuple(s2l((0.82, 0.82, 0.80))), 0.38, 0.0, "paint"),
    "paint_grey":      (tuple(s2l((0.56, 0.57, 0.58))), 0.50, 0.0, "paint"),
    "paint_dark":      (tuple(s2l((0.27, 0.275, 0.28))), 0.55, 0.0, "paint"),
    "paint_black":     (tuple(s2l((0.20, 0.20, 0.205))), 0.50, 0.0, "paint"),
    "paint_yellow":    (tuple(s2l((0.84, 0.64, 0.10))), 0.55, 0.0, "paint"),
    "paint_red":       (tuple(s2l((0.55, 0.11, 0.08))), 0.55, 0.0, "paint"),
    "stainless":       ((0.56, 0.56, 0.55), 0.36, 1.0, "metal"),
    "al_li":           ((0.80, 0.80, 0.79), 0.38, 1.0, "metal"),
    "composite_black": (tuple(s2l((0.21, 0.21, 0.22))), 0.42, 0.0, "composite"),
    "copper_chamber":  ((0.62, 0.36, 0.26), 0.40, 1.0, "metal"),
    "niobium":         ((0.16, 0.155, 0.165), 0.62, 0.55, "metal"),
    "steel_nozzle":    ((0.36, 0.33, 0.31), 0.48, 1.0, "metal"),
    "inconel":         ((0.50, 0.48, 0.45), 0.44, 1.0, "metal"),
    "titanium":        ((0.50, 0.47, 0.43), 0.40, 1.0, "metal"),
    "ablative_tan":    (tuple(s2l((0.52, 0.43, 0.32))), 0.85, 0.0, "fabric"),
    "blanket_aft":     (tuple(s2l((0.74, 0.72, 0.67))), 0.88, 0.0, "fabric"),
    "mli_gold":        ((0.95, 0.70, 0.30), 0.20, 1.0, "foil"),
    "mli_silver":      ((0.86, 0.86, 0.86), 0.16, 1.0, "foil"),
    "concrete":        (tuple(s2l((0.58, 0.57, 0.54))), 0.92, 0.0, "concrete"),
    "galvanised":      ((0.60, 0.61, 0.62), 0.48, 0.9, "galv"),
    "steel_painted":   (tuple(s2l((0.47, 0.48, 0.48))), 0.60, 0.0, "paint"),
    "rubber_black":    (tuple(s2l((0.15, 0.15, 0.15))), 0.85, 0.0, "paint"),
}
MAT_NAMES = list(PALETTE)
MAT_INDEX = {n: i + 1 for i, n in enumerate(MAT_NAMES)}  # 0 = empty texel


# ----------------------------------------------------------------------------------------------- noise
_M32 = 0xFFFFFFFF


def _hash(ix, iy, iz, seed):
    h = (ix * 0x8DA6B343 + iy * 0xD8163841 + iz * 0xCB1AB31F + seed * 0x165667B1) & _M32
    h ^= h >> 15
    h = (h * 0x2C1B3C6D) & _M32
    h ^= h >> 12
    h = (h * 0x297A2D39) & _M32
    h ^= h >> 15
    return h.astype(np.float32) * (1.0 / 4294967295.0)


def vnoise(P, freq, seed):
    """Smooth 3D value noise in [0, 1]. freq: scalar or 3-vector (cycles per metre)."""
    p = P * np.asarray(freq, np.float64)
    i = np.floor(p)
    f = (p - i).astype(np.float32)
    i = i.astype(np.int64)
    s = f * f * (3 - 2 * f)
    out = np.zeros(len(P), np.float32)
    for dx in (0, 1):
        wx = s[:, 0] if dx else 1 - s[:, 0]
        for dy in (0, 1):
            wy = s[:, 1] if dy else 1 - s[:, 1]
            for dz in (0, 1):
                wz = s[:, 2] if dz else 1 - s[:, 2]
                out += wx * wy * wz * _hash(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz, seed)
    return out


def fbm(P, freq, octaves, seed, gain=0.5, lac=2.03):
    f = np.asarray(freq, np.float64)
    tot = np.zeros(len(P), np.float32)
    amp, norm = 1.0, 0.0
    for o in range(octaves):
        tot += amp * vnoise(P, f, seed + 101 * o)
        norm += amp
        amp *= gain
        f = f * lac
    return tot / norm


def cell_hash(ix, iy, seed):
    return _hash(np.asarray(ix, np.int64), np.asarray(iy, np.int64), np.zeros_like(np.asarray(ix, np.int64)), seed)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


# ----------------------------------------------------------------------------------------------- context
class Surf:
    def __init__(self, P, N, mat, tag, ao, texel, tags, seed=7):
        self.P = P.astype(np.float64)
        self.N = N.astype(np.float32)
        self.mat = mat
        self.tagi = tag
        self.ao = ao.astype(np.float32)
        self.texel = float(texel)
        self.tags = {t: i + 1 for i, t in enumerate(tags)}
        self.seed = seed
        n = len(P)
        self.x, self.y, self.z = self.P[:, 0], self.P[:, 1], self.P[:, 2]
        self.r = np.hypot(self.x, self.y)
        self.th = np.arctan2(self.y, self.x)
        self.base = np.zeros((n, 3), np.float32)
        self.rough = np.zeros(n, np.float32)
        self.metal = np.zeros(n, np.float32)
        self.height = np.zeros(n, np.float32)
        self.cavity = np.ones(n, np.float32)
        self.emis = np.zeros((n, 3), np.float32)
        for name, (col, rough, metal, kind) in PALETTE.items():
            sel = mat == MAT_INDEX[name]
            if not sel.any():
                continue
            self.base[sel] = col
            self.rough[sel] = rough
            self.metal[sel] = metal
            self._variation(sel, kind)

    # selection --------------------------------------------------------------------------------------
    def m(self, *names):
        sel = np.zeros(len(self.P), bool)
        for nme in names:
            sel |= self.mat == MAT_INDEX[nme]
        return sel

    def t(self, *names):
        sel = np.zeros(len(self.P), bool)
        for nme in names:
            if nme in self.tags:
                sel |= self.tagi == self.tags[nme]
        return sel

    # base material variation ------------------------------------------------------------------------
    def _variation(self, sel, kind):
        P = self.P[sel]
        sd = self.seed + sum(ord(ch) * (i + 1) for i, ch in enumerate(kind)) % 997
        if kind == "paint":
            mot = fbm(P, 0.35, 4, sd) - 0.5
            fine = vnoise(P, 9.0, sd + 3) - 0.5
            self.base[sel] *= (1 + 0.05 * mot + 0.012 * fine)[:, None]
            self.rough[sel] += 0.10 * (fbm(P, 0.8, 3, sd + 5) - 0.5) + 0.03 * fine
        elif kind == "metal":
            st = fbm(P, (2.0, 2.0, 0.25), 4, sd)
            self.base[sel] *= (0.95 + 0.08 * st)[:, None]
            self.rough[sel] += 0.14 * (st - 0.5) + 0.05 * (vnoise(P, 6.0, sd + 9) - 0.5)
        elif kind == "composite":
            mot = fbm(P, 0.6, 4, sd) - 0.5
            self.base[sel] *= (1 + 0.18 * mot)[:, None]
            self.rough[sel] += 0.12 * (fbm(P, 1.5, 3, sd + 2) - 0.5)
        elif kind == "fabric":
            mot = fbm(P, 1.2, 4, sd) - 0.5
            self.base[sel] *= (1 + 0.12 * mot)[:, None]
            self.rough[sel] += 0.05 * mot
        elif kind == "foil":
            cr = fbm(P, 9.0, 3, sd)
            self.base[sel] *= (0.85 + 0.25 * cr)[:, None]
            self.rough[sel] += 0.18 * (cr - 0.5)
            self.height[sel] += 0.0015 * (cr - 0.5)
        elif kind == "concrete":
            big = fbm(P, 0.08, 4, sd) - 0.5
            mid = fbm(P, 0.9, 4, sd + 1) - 0.5
            fine = vnoise(P, 14.0, sd + 2) - 0.5
            self.base[sel] *= (1 + 0.16 * big + 0.10 * mid + 0.05 * fine)[:, None]
            self.rough[sel] += 0.05 * mid
            self.height[sel] += 0.0012 * fine + 0.002 * mid
        elif kind == "galv":
            sp = vnoise(P, 18.0, sd)
            big = fbm(P, 0.4, 3, sd + 4)
            self.base[sel] *= (0.88 + 0.16 * sp * big + 0.06 * big)[:, None]
            self.rough[sel] += 0.16 * (sp - 0.5) + 0.1 * (big - 0.5)

    # paint & height ops ---------------------------------------------------------------------------
    def cover(self, d, half_width):
        """Anti-aliased coverage of a band at distance d (metres) with given half-width."""
        return np.clip(0.5 + (half_width - d) / self.texel, 0.0, 1.0).astype(np.float32)

    def paint(self, cov, sel, color=None, rough=None, metal=None):
        c = np.where(sel, cov, 0.0).astype(np.float32)
        if color is not None:
            col = np.asarray(color, np.float32)
            if col.ndim == 1:
                self.base = self.base * (1 - c[:, None]) + col[None, :] * c[:, None]
            else:
                self.base = self.base * (1 - c[:, None]) + col * c[:, None]
        if rough is not None:
            self.rough = self.rough * (1 - c) + np.asarray(rough, np.float32) * c
        if metal is not None:
            self.metal = self.metal * (1 - c) + metal * c
        return c

    def tint(self, amount, sel, factor):
        """Multiply base colour towards `factor` (scalar or RGB) by `amount` (0..1 per texel)."""
        a = np.where(sel, amount, 0.0).astype(np.float32)[:, None]
        f = np.broadcast_to(np.asarray(factor, np.float32), (3,))[None, :]
        self.base *= 1 - a * (1 - f)

    def groove(self, d, width, depth, sel, darken=0.35):
        """Recessed line (panel gap) at distance d; width & depth in metres, widened to >= 2 texels."""
        hw = max(width / 2, 1.0 * self.texel)
        dep = depth * min(1.0, (width / 2) / hw) ** 0.5
        prof = np.clip(1 - (d / hw) ** 2, 0, 1)
        prof = np.where(sel, prof, 0).astype(np.float32)
        self.height -= dep * prof
        self.cavity *= 1 - darken * prof
        return prof

    def bead(self, d, width, height, sel, ripple_coord=None, ripple_pitch=0.006):
        hw = max(width / 2, 1.2 * self.texel)
        prof = np.sqrt(np.clip(1 - (d / hw) ** 2, 0, 1))
        if ripple_coord is not None:
            prof *= 0.85 + 0.15 * np.cos(TAU * ripple_coord / ripple_pitch)
        prof = np.where(sel, prof, 0).astype(np.float32)
        self.height += height * prof
        return prof

    def dots(self, dist, radius, height, sel, cavity_ring=0.25):
        """Rivet/fastener heads given distance to the nearest centre."""
        rr = max(radius, 1.2 * self.texel)
        prof = np.sqrt(np.clip(1 - (dist / rr) ** 2, 0, 1))
        prof = np.where(sel, prof, 0).astype(np.float32)
        self.height += height * prof
        ring = np.where(sel, np.clip(1 - np.abs(dist - rr) / (1.2 * self.texel), 0, 1), 0)
        self.cavity *= 1 - cavity_ring * ring
        return prof

    def text(self, a, b, string, height, sel, color, rough=None):
        """Stencil text in a local frame (a right, b up; metres, origin at the text centre)."""
        w, h = font.text_size(string, height)
        box = sel & (np.abs(a) < w / 2 + 0.05) & (np.abs(b) < h / 2 + 0.05)
        if not box.any():
            return
        cov = np.zeros(len(a), np.float32)
        cov[box] = font.text_coverage(a[box], b[box], string, height, self.texel)
        self.paint(cov, box, color, rough)

    # coordinate helpers ---------------------------------------------------------------------------
    def arc(self, R, theta0=0.0):
        """Arc-length coordinate (metres) on a cylinder of radius R, zero at theta0, in [-pi R, pi R)."""
        d = (self.th - theta0 + math.pi) % TAU - math.pi
        return d * R

    def noise(self, freq, octaves=3, seed=0):
        return fbm(self.P, freq, octaves, self.seed + seed)


def height_to_normal(H, P, valid, gain=1.0):
    """Tangent-space normals (OpenGL, +Y = +v) from a height image using the baked position image for
    true texel spacing. Texels next to island borders fall back to one-sided differences."""
    def slopes(axis):
        Hf = np.diff(H, axis=axis)
        dP = np.linalg.norm(np.diff(P, axis=axis), axis=-1)
        ok = (np.logical_and(np.take(valid, range(0, valid.shape[axis] - 1), axis=axis),
                             np.take(valid, range(1, valid.shape[axis]), axis=axis)))
        med = np.median(dP[ok]) if ok.any() else 1.0
        ok &= (dP > 0.2 * med) & (dP < 5 * med)
        s = np.where(ok, Hf / np.maximum(dP, 1e-9), 0.0)
        cnt = ok.astype(np.float32)
        pad = [(0, 0), (0, 0)]
        padA, padB = list(pad), list(pad)
        padA[axis] = (1, 0)
        padB[axis] = (0, 1)
        tot = np.pad(s, padA + [(0, 0)] * 0) + np.pad(s, padB)
        c = np.pad(cnt, padA) + np.pad(cnt, padB)
        return np.where(c > 0, tot / np.maximum(c, 1), 0.0)
    sx = slopes(1)
    sy = slopes(0)
    n = np.stack([-gain * sx, -gain * sy, np.ones_like(sx)], axis=-1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n.astype(np.float32)


def dilate(img, mask, iters):
    """Grow covered texels outward (8-neighbour average) so filtering/mips never see unrelated values."""
    img = img.copy()
    m = mask.copy()
    H, W = m.shape
    for _ in range(iters):
        acc = np.zeros_like(img)
        cnt = np.zeros((H, W), np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dy == 0 and dx == 0:
                    continue
                ys = slice(max(dy, 0), H + min(dy, 0))
                yd = slice(max(-dy, 0), H + min(-dy, 0))
                xs = slice(max(dx, 0), W + min(dx, 0))
                xd = slice(max(-dx, 0), W + min(-dx, 0))
                mm = m[ys, xs]
                acc[yd, xd] += img[ys, xs] * mm[..., None]
                cnt[yd, xd] += mm
        new = (~m) & (cnt > 0)
        if not new.any():
            break
        img[new] = acc[new] / cnt[new][:, None]
        m |= new
    return img
