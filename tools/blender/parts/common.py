"""Shared surface-program helpers for batch-1 parts (numpy, per texel)."""
import math
import numpy as np
from spatium_art.surface import PALETTE, s2l, fbm, vnoise

BLACK = PALETTE["paint_black"][0]
GREY = PALETTE["paint_grey"][0]
YELLOW = PALETTE["paint_yellow"][0]


def periodic(x, pitch, offset=0.0):
    """Distance from x to the nearest of the lines offset + k * pitch."""
    return np.abs((x - offset + pitch / 2) % pitch - pitch / 2)


def restyle(s, sel, name):
    """Re-apply a palette material (with its variation) on a selection."""
    col, rough, metal, kind = PALETTE[name]
    if not sel.any():
        return
    s.base[sel] = col
    s.rough[sel] = rough
    s.metal[sel] = metal
    s._variation(sel, kind)


def rivet_ring(s, sel, R, z0, pitch, radius=0.0055, height=0.0007, theta0=0.0):
    a = s.arc(R, theta0)
    d = np.hypot(periodic(a, pitch), s.z - z0)
    s.dots(d, radius, height, sel & (np.abs(s.z - z0) < 0.03))


def rivet_columns(s, sel, R, spacing, z0, z1, pitch, radius=0.005, height=0.0006, theta0=0.0):
    a = s.arc(R, theta0)
    zz = np.clip(s.z, z0, z1)
    d = np.hypot(periodic(a, spacing), periodic(zz, pitch, z0))
    s.dots(d, radius, height, sel & (s.z > z0 - 0.01) & (s.z < z1 + 0.01))


def hatch(s, sel, a, b, w, h, corner=0.04, groove_w=0.006, fastener_pitch=0.06, label=None, label_h=0.035):
    """Access panel in a local (a, b) frame: outline groove, fasteners just inside, optional stencil label."""
    qa, qb = np.abs(a) - (w / 2 - corner), np.abs(b) - (h / 2 - corner)
    outside = np.hypot(np.maximum(qa, 0), np.maximum(qb, 0)) + np.minimum(np.maximum(qa, qb), 0) - corner
    near = sel & (np.abs(outside) < 0.03)
    s.groove(np.abs(outside), groove_w, 0.0012, near)
    # fasteners on an inset rectangle
    inset = 0.022
    ia, ib = w / 2 - inset, h / 2 - inset
    on_a = np.abs(np.abs(a) - ia)
    on_b = np.abs(np.abs(b) - ib)
    da = np.where(np.abs(b) <= ib, np.hypot(on_a, periodic(b, fastener_pitch)), 1.0)
    db = np.where(np.abs(a) <= ia, np.hypot(on_b, periodic(a, fastener_pitch)), 1.0)
    inner = sel & (outside < 0)
    s.dots(np.minimum(da, db), 0.0045, 0.0005, inner)
    s.rough = np.where(inner, s.rough + 0.03, s.rough)
    if label:
        s.text(a, b + h / 2 + label_h * 1.2, label, label_h, sel, BLACK)


def triangle_mark(s, sel, a, b, size, color, down=True):
    """Small filled alignment triangle centred at the local origin."""
    bb = -b if down else b
    inside = (bb > -size / 2) & (np.abs(a) < (bb + size / 2) * 0.5)
    inside &= bb < size / 2
    s.paint(inside.astype(np.float32), sel, color)


def streaks(s, sel, amount, scale=1.0, seed=0, dark=(0.82, 0.80, 0.77)):
    """Faint vertical run-off streaks (gravity is -Z on the pad)."""
    if not sel.any():
        return
    P = s.P[sel]
    n = fbm(P, (14.0 * scale, 14.0 * scale, 0.35 * scale), 3, s.seed + 31 + seed)
    m = np.clip((n - 0.52) * 4.0, 0, 1) * amount
    full = np.zeros(len(s.P), np.float32)
    full[sel] = m
    s.tint(full, sel, dark)
    s.rough = np.where(sel, s.rough + 0.06 * full, s.rough)


def soot(s, sel, amount):
    """Exhaust soot: darkens and roughens; amount per texel 0..1."""
    a = np.where(sel, np.clip(amount, 0, 1), 0).astype(np.float32)
    col = np.array(s2l((0.17, 0.16, 0.15)), np.float32)  # soot albedo ~2.5 % linear
    s.base = s.base * (1 - a[:, None]) + col[None, :] * a[:, None]
    s.rough = s.rough * (1 - a) + 0.9 * a
    s.metal = s.metal * (1 - a)
