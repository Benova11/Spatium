"""3.7 m propellant tank sections: tank_3m7_l16, tank_3m7_l8 and the upper-stage tank_3m7_l6_upper.

One generator, length parameter. Each section is a complete propellant pair (CH4 below, LOX above a common
bulkhead) with skirts at both ends, recessed ellipsoidal domes, a raceway on +Y on standoff brackets.
"""
import math
import numpy as np

from spatium_art import geom
from spatium_art.geom import Mesh, lathe, prism, box, fillet, dome_profile
from . import PartSpec, Geo, register, family as F
from .common import (BLACK, periodic, restyle, rivet_ring, rivet_columns, hatch, triangle_mark, streaks)

R, W = F.R, F.WALL
TAGS = ["shell", "dome", "raceway", "bracket", "cone", "copv"]


def _shell_profile(L, lod):
    fs = F.FIL[lod]
    pts = [(R - W, 0.0), (R, 0.0)]
    rad = [0.0, 0.008]
    if lod < 2:
        for zg in (0.10, L - 0.10):
            pts += [(R, zg - 0.02), (R - 0.008, zg - 0.012), (R - 0.008, zg + 0.012), (R, zg + 0.02)]
            rad += [0.0, 0.0, 0.0, 0.0]
    pts += [(R, L), (R - W, L)]
    rad += [0.008, 0.0]
    if lod == 0:  # raised joint rings at the skirt/barrel stations (silhouette break, catch light)
        out = []
        for p in pts:
            out.append(p)
        ring = lambda zc: [(R, zc - 0.045), (R + 0.007, zc - 0.035), (R + 0.007, zc + 0.035), (R, zc + 0.045)]
        k_lo = next(i for i, p in enumerate(pts) if p[1] > F.SKIRT) 
        pts = pts[:k_lo] + ring(F.SKIRT) + pts[k_lo:]
        rad = rad[:k_lo] + [0, 0, 0, 0] + rad[k_lo:]
        k_hi = next(i for i, p in enumerate(pts) if p[1] > L - F.SKIRT)
        pts = pts[:k_hi] + ring(L - F.SKIRT) + pts[k_hi:]
        rad = rad[:k_hi] + [0, 0, 0, 0] + rad[k_hi:]
    return fillet(pts, rad, fs, closed=True)


def _dome_lens(m, rim_z, h, up, seg, n, key):
    rim = R - W - 0.004
    prof = dome_profile(rim, h, rim_z, n, up=up)  # rim -> pole
    if up:
        prof = [(0.0, rim_z)] + prof  # flat underside (axis -> rim), dome rim -> pole
    else:
        prof = list(reversed(prof)) + [(0.0, rim_z)]  # pole -> rim, flat top back to the axis
    lathe(m, prof, seg, key, "al_li", "dome", density=0.45)


def _raceway(m, L, lod):
    z0, z1 = 0.04, L - 0.04
    yb = R - 0.004
    sec = [(-0.13, yb), (0.13, yb), (0.13, yb + 0.03), (0.11, yb + 0.115), (-0.11, yb + 0.115), (-0.13, yb + 0.03)]
    sec = fillet(sec, [0, 0, 0.0, 0.025, 0.025, 0.0], max(1, F.FIL[lod]), closed=True)
    # extrude along +Z: prism works in local XY -> place directly (local X = part X, local Y = part Y)
    prism(m, sec, z0, z1, "raceway", "paint_white", "raceway", max_w=1.0)
    if lod == 0:
        n = int((L - 0.6) / 0.9)
        for k in range(n + 1):
            z = 0.3 + k * (L - 0.6) / n
            box(m, (0.30, 0.05, 0.07), f"brk{k}", "paint_white", "bracket",
                M=geom.mat_t(0, yb + 0.005, z), chamfer=0.006, density=0.6)


def tank_geo(L, lod, upper=False):
    seg = F.SEG[lod]
    m = Mesh("tank")
    lathe(m, _shell_profile(L, lod), seg, "shell", "paint_white", "shell", closed=True,
          density=lambda rmin, rmax, kind: 0.4 if rmax < R - W + 1e-3 else 1.0)
    dn = (6, 4, 2)[lod]
    dseg = (48, 24, 16)[lod]
    _dome_lens(m, L - F.SKIRT, F.DOME_H, True, dseg, dn, "dome_top")
    if not upper:
        _dome_lens(m, F.SKIRT, F.DOME_H, False, dseg, dn, "dome_bot")
    else:
        _dome_lens(m, F.SKIRT, 1.20, False, dseg, dn, "dome_bot")
        d = F.THRUST_CONE_DEPTH
        cone = [(0.42, -d), (0.52, -d), (0.52, -d + 0.09), (R - W - 0.003, 0.48), (R - W - 0.003, 0.54),
                (R - W - 0.035, 0.54), (0.44, -d + 0.09)]
        cone = fillet(cone, [0, 0.01, 0.02, 0, 0, 0, 0.0], F.FIL[lod], closed=True)
        lathe(m, cone, (48, 24, 12)[lod], "cone", "al_li", "cone", closed=True, density=0.6)
        if lod < 2:
            for k, ang in enumerate((math.radians(20), math.radians(200))):
                cx, cy, cz = 1.35 * math.cos(ang), 1.35 * math.sin(ang), 0.36
                prof = [(0.0, -0.22)] + [(0.22 * math.sin(t), -0.22 * math.cos(t)) for t in
                                         np.linspace(0.0, math.pi, (10, 6)[lod] + 1)[1:-1]] + [(0.0, 0.22)]
                lathe(m, prof, (20, 12)[lod], f"copv{k}", "composite_black", "copv", M=geom.mat_t(cx, cy, cz),
                      density=0.6)
    _raceway(m, L, lod)
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 3.7},
        {"name": "node_stack_top", "pos": (0, 0, L), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 3.7},
        {"name": "node_radial_0", "pos": (R, 0, L / 2), "axis_z": (1, 0, 0), "kind": "radial", "diameter": 1.25},
        {"name": "node_radial_1", "pos": (-R, 0, L / 2), "axis_z": (-1, 0, 0), "kind": "radial", "diameter": 1.25},
    ]
    if upper:
        nodes.append({"name": "node_engine_0", "pos": (0, 0, -F.THRUST_CONE_DEPTH), "axis_z": (0, 0, -1),
                      "kind": "engine", "diameter": 1.25, "note": "vacuum engine gimbal interface, engine hangs along -Z"})
    return Geo(root=m, nodes=nodes)


# ----------------------------------------------------------------------------------------------- surface
def tank_surface(s, L, upper=False):
    z, N = s.z, s.N
    shell = s.t("shell")
    skin = shell & (s.r > R - 0.0125) & (np.abs(N[:, 2]) < 0.75)
    ringband = skin & (s.r > R + 0.002)
    flange = shell & (np.abs(N[:, 2]) > 0.75)
    skirt_in = shell & ~skin & ~flange
    restyle(s, flange | skirt_in, "al_li")
    a = s.arc(R, -math.pi / 2)        # arc coordinate, zero on the -Y (camera/marking) side
    a_y = s.arc(R, math.pi / 2)       # zero on the raceway side
    restyle(s, ringband, "paint_grey")

    # --- barrel construction: skirts, weld stations, common bulkhead
    z_cb = F.SKIRT + 0.45 * (L - 2 * F.SKIRT)
    nb = max(1, round((L - 2 * F.SKIRT) / 2.6))
    stations = sorted(set([F.SKIRT, L - F.SKIRT, round(z_cb, 3)] +
                          [F.SKIRT + k * (L - 2 * F.SKIRT) / nb for k in range(1, nb)]))
    stations = [st for i, st in enumerate(stations) if i == 0 or st - stations[i - 1] > 0.5]
    barrel = skin & (z > F.SKIRT) & (z < L - F.SKIRT)
    for i, zw in enumerate(stations):
        if zw in (F.SKIRT, L - F.SKIRT):
            continue
        s.bead(np.abs(z - zw), 0.016, 0.0006, barrel & (np.abs(z - zw) < 0.03), ripple_coord=a)
        s.rough = np.where(barrel & (np.abs(z - zw) < 0.02), s.rough + 0.04, s.rough)
    rng = np.random.default_rng(s.seed)
    for b in range(len(stations) - 1):
        z0, z1 = stations[b], stations[b + 1]
        ths = [0.7 * b + k * 2 * math.pi / 3 + 0.35 for k in range(3)]
        for k in range(3):  # each welded panel has its own slightly different paint batch / sheen
            t0, t1 = ths[k], ths[(k + 1) % 3] + (2 * math.pi if k == 2 else 0)
            rel = (s.th - t0) % (2 * math.pi)
            sel = barrel & (z > z0) & (z < z1) & (rel < (t1 - t0))
            f = 1.0 + rng.uniform(-0.035, 0.02)
            s.base[sel] *= np.array([f, f, f * rng.uniform(0.99, 1.01)], np.float32)
            s.rough[sel] += rng.uniform(-0.04, 0.05)
        for k in range(3):
            th = 0.7 * b + k * 2 * math.pi / 3 + 0.35
            d = np.abs(s.arc(R, th))
            sel = barrel & (z > z0) & (z < z1) & (d < 0.03)
            s.bead(d, 0.014, 0.0005, sel, ripple_coord=z)
    # skirt joints: double rivet rows (skirt-to-barrel Y-ring) and end-flange bolt rows
    for zj in (F.SKIRT, L - F.SKIRT):
        for dz in (-0.028, 0.028):
            rivet_ring(s, skin, R, zj + dz, 0.042, theta0=0.01 if dz > 0 else 0.031)
        s.groove(np.abs(z - zj), 0.004, 0.0008, skin & (np.abs(z - zj) < 0.02))
    for zb in (0.045, L - 0.045):  # end-flange bolts
        rivet_ring(s, skin, R, zb, 0.06, radius=0.0075, height=0.0012)
    skirts = skin & ((z < F.SKIRT - 0.06) | (z > L - F.SKIRT + 0.06)) & ((z > 0.16) & (z < L - 0.16))
    lo = skirts & (z < L / 2)
    hi = skirts & (z > L / 2)
    rivet_columns(s, lo, R, 0.235, 0.20, F.SKIRT - 0.09, 0.055)
    rivet_columns(s, hi, R, 0.235, L - F.SKIRT + 0.09, L - 0.20, 0.055)
    for th in np.arange(0, 2 * math.pi, math.pi / 2) + math.pi / 4:   # skirt panel seams
        d = np.abs(s.arc(R, th))
        s.groove(d, 0.004, 0.0008, skirts & (d < 0.02))

    # --- access hatches & small service labels (generic only)
    hatches = [(math.radians(-60), 0.75, "ACCESS 1A"), (math.radians(150), 0.70, "ACCESS 1B"),
               (math.radians(-120), L - 0.72, "ACCESS 2A"), (math.radians(30), L - 0.75, "ACCESS 2B")]
    for th, zc, lab in hatches:
        ha = s.arc(R, th)
        hatch(s, skin, ha, z - zc, 0.46, 0.36, label=lab)

    # --- markings on the -Y side: LOX / CH4, tank numbers, quadrant marks
    lox_c = 0.5 * (z_cb + L - F.SKIRT)
    ch4_c = 0.5 * (F.SKIRT + z_cb)
    big = min(0.42, 0.11 * (L - 2 * F.SKIRT) / 2.0 + 0.12)
    s.text(a, z - lox_c, "LOX", big, skin, BLACK)
    s.text(a, z - (lox_c - big * 0.95), "TANK 2", big * 0.22, skin, BLACK)
    s.text(a, z - ch4_c, "CH4", big, skin, BLACK)
    s.text(a, z - (ch4_c - big * 0.95), "TANK 1", big * 0.22, skin, BLACK)
    for q, lab in enumerate(("I", "II", "III", "IV")):
        th = -math.pi / 2 + q * math.pi / 2
        qa = s.arc(R, th + 0.05)
        s.text(qa, z - (L - 0.36), lab, 0.09, skin, BLACK)
        s.text(qa, z - 0.36, lab, 0.09, skin, BLACK)
        ta = s.arc(R, th)
        triangle_mark(s, skin, ta, z - (L - 0.22), 0.07, BLACK, down=False)
        triangle_mark(s, skin, ta, z - 0.22, 0.07, BLACK, down=True)
    s.text(a_y, z - 0.62, "GN2 PURGE", 0.035, skin & (np.abs(a_y) > 0.2), BLACK)
    s.text(s.arc(R, math.pi / 2 + 0.16), z - (L - 0.62), "VENT", 0.04, skin, BLACK)

    # --- LOX section: subtle cold-soak colouring and condensation run-off
    lox = skin & (z > z_cb) & (z < L - F.SKIRT)
    if lox.any():
        w = np.clip((z - z_cb) / 0.4, 0, 1) * np.clip((L - F.SKIRT - z) / 0.4, 0, 1)
        s.tint(0.035 * w, lox, (0.92, 0.96, 1.0))
        streaks(s, lox, 0.10, scale=1.4, seed=3, dark=(0.86, 0.88, 0.90))
    streaks(s, skin, 0.06, seed=1)
    # streaks below each raceway bracket
    below = skin & (np.abs(s.arc(R, math.pi / 2)) < 0.16)
    s.tint(0.05 * np.clip(1 - periodic(z, (L - 0.6) / max(1, int((L - 0.6) / 0.9)), 0.3) / 0.35, 0, 1), below, (0.85, 0.83, 0.80))

    # --- raceway: cover joints and edge fasteners
    rw = s.t("raceway")
    s.groove(periodic(z, 1.2, 0.04), 0.005, 0.001, rw)
    side = rw & (s.y > R + 0.09)
    s.dots(np.hypot(np.abs(np.abs(s.x) - 0.085), periodic(z, 0.15, 0.1)), 0.005, 0.0006, side)
    s.text(s.x, z - (L / 2), "RACEWAY", 0.035, rw & (s.y > R + 0.10), BLACK)
    br = s.t("bracket")
    restyle(s, br, "paint_grey")

    # --- domes: gore welds; flange: bolt holes; skirt interior: stringers + frames
    dm = s.t("dome")
    for k in range(8):
        th = k * math.pi / 4
        d = np.abs(s.arc(1.0, th)) * s.r
        s.bead(d, 0.018, 0.0012, dm & (d < 0.03) & (s.r > 0.5))
    s.bead(np.abs(s.r - 0.5), 0.018, 0.0012, dm & (np.abs(s.r - 0.5) < 0.03))
    s.rough = np.where(dm, s.rough + 0.05 * (s.noise(3.0, 2, 41) - 0.5), s.rough)
    hole = np.hypot(np.abs(s.r - (R - W / 2)), periodic(s.arc(R - W / 2), 0.06))
    s.groove(hole, 0.012, 0.004, flange & (hole < 0.012), darken=0.8)
    stringer = periodic(s.arc(R - W, 0.0), 0.235)
    s.bead(stringer, 0.03, 0.0025, skirt_in & (stringer < 0.03))
    rivet_columns(s, skirt_in, R - W, 0.235, 0.15, L - 0.15, 0.06, radius=0.004)
    for zf in (0.7, L - 0.7):
        s.bead(np.abs(z - zf), 0.05, 0.006, skirt_in & (np.abs(z - zf) < 0.05))
    if upper:
        cone = s.t("cone")
        s.rough = np.where(cone, s.rough + 0.04, s.rough)
        for k in range(12):
            d = np.abs(s.arc(1.0, k * math.pi / 6)) * s.r
            s.bead(d, 0.03, 0.006, cone & (d < 0.04))
        cp = s.t("copv")
        s.bead(np.abs(s.z - 0.36), 0.03, 0.004, cp & (np.abs(s.z - 0.36) < 0.03))


def _spec(id_, L, tex, desc, upper=False):
    det = ((0.0, -0.4, -0.2), 20.0, -28.0, 5.0) if upper else ((0.0, -R, 1.1), 25.0, 6.0, 3.2)
    return register(PartSpec(
        id=id_, category="tank", budget_class="tank", out_dir="Parts", tex=tex,
        build=lambda lod, L=L, u=upper: tank_geo(L, lod, u),
        surface=lambda s, L=L, u=upper: tank_surface(s, L, u),
        tags=TAGS, description=desc,
        shell={"paint_white": (0.0075, 2700.0), "al_li": (0.004, 2700.0), "composite_black": (0.012, 1600.0)},
        seed={"tank_3m7_l16": 11, "tank_3m7_l8": 12}.get(id_, 13),
        preview={"portrait": True, "detail": det, "lift": 3.0 if upper else 0.0}))


_spec("tank_3m7_l16", 16.0, 4096, "3.7 m propellant tank section, 16 m: CH4 (lower) / LOX (upper) with a common "
      "bulkhead, recessed ellipsoidal domes, skirts at both ends, raceway on +Y.")
_spec("tank_3m7_l8", 8.0, 2048, "3.7 m propellant tank section, 8 m: same family as tank_3m7_l16.")
_spec("tank_3m7_l6_upper", F.UPPER_L, 2048, "Second-stage tank, 6 m: LOX/CH4 with a thrust cone below the bottom "
      "plane carrying node_engine_0 for the vacuum engine, two helium COPVs.", upper=True)
