"""LV-9 launcher parts (9.0 m family, methalox): tank_9m_l8, mount_9m_34, engine_heavy, interstage_9m,
adapter_9m_3m7, fairing_lander_5m2, decoupler_3m7.

Look: bare stainless tank barrels with white-painted skirts, raceways and markings, consistent with the 3.7 m family.
The 8 m tank section stacks 11 + 3 high: its features are deliberately rotationally asymmetric (7 sheets per weld
ring at seeded, irregular angles; hatches at odd angles) so a 45 deg twist per section hides repetition.
"""
import math
import numpy as np

from spatium_art import geom
from spatium_art.geom import Mesh, lathe, prism, box, fillet, circle2d, tube, fillet3d
from spatium_art.surface import s2l, PALETTE
from . import PartSpec, Geo, register, family as F
from .common import (BLACK, periodic, restyle, rivet_ring, rivet_columns, hatch, triangle_mark, streaks, soot)
from .engines import pipe, actuator, bell_r, nozzle_heat, core_surface
from .structures import ogive_profile

R9, W9 = F.R9, F.WALL9
TAGS = ["shell", "dome", "raceway", "bracket", "plate", "shield", "boot", "lug", "vent", "post", "frame", "half",
        "base", "sep", "pusher", "body", "band", "tp", "pb", "duct", "line", "act_body", "act_rod", "mount", "manifold",
        "collar", "harness", "valve", "gg", "ext", "bolt"]
SEG9 = (128, 64, 32)
WHITE = PALETTE["paint_white"][0]


def seeded_angles(n, seed, jitter=0.45):
    rng = np.random.default_rng(seed)
    base = np.arange(n) * 2 * math.pi / n
    return (base + rng.uniform(-jitter, jitter, n) * 2 * math.pi / n + rng.uniform(0, 2 * math.pi)) % (2 * math.pi)


def raceway9(m, z0, z1, lod, key="raceway"):
    yb = R9 - 0.006
    sec = [(-0.26, yb), (0.26, yb), (0.26, yb + 0.05), (0.22, yb + 0.22), (-0.22, yb + 0.22), (-0.26, yb + 0.05)]
    sec = fillet(sec, [0, 0, 0.0, 0.04, 0.04, 0.0], max(1, F.FIL[lod]), closed=True)
    prism(m, sec, z0, z1, key, "paint_white", "raceway", max_w=1.6)


# ----------------------------------------------------------------------------------------------- tank_9m_l8
def tank9_geo(lod):
    L = F.TANK9_L
    m = Mesh("tank9")
    fs = F.FIL[lod]
    pts = [(R9 - W9, 0.0), (R9, 0.0)]
    rad = [0.0, 0.01]
    if lod == 0:
        for zc in (F.SKIRT9, L - F.SKIRT9):
            pts += [(R9, zc - 0.07), (R9 + 0.01, zc - 0.055), (R9 + 0.01, zc + 0.055), (R9, zc + 0.07)]
            rad += [0, 0, 0, 0]
    pts += [(R9, L), (R9 - W9, L)]
    rad += [0.01, 0.0]
    lathe(m, fillet(pts, rad, fs, closed=True), SEG9[lod], "shell", "stainless", "shell", closed=True, max_w=4.0,
          density=lambda rmin, rmax, kind: 0.3 if rmax < R9 - W9 + 1e-3 else 1.0)
    dn, dseg = (6, 4, 2)[lod], (64, 32, 16)[lod]
    rim = R9 - W9 - 0.005
    top = [(0.0, L - F.SKIRT9)] + geom.dome_profile(rim, F.DOME9_H, L - F.SKIRT9, dn, up=True)
    lathe(m, top, dseg, "dome_top", "stainless", "dome", density=0.2, max_w=6.0)
    bot = list(reversed(geom.dome_profile(rim, F.DOME9_H, F.SKIRT9, dn, up=False))) + [(0.0, F.SKIRT9)]
    lathe(m, bot, dseg, "dome_bot", "stainless", "dome", density=0.2, max_w=6.0)
    raceway9(m, 0.05, L - 0.05, lod)
    if lod < 2:
        for k in range(4 if lod == 0 else 2):
            z = 1.0 + k * (L - 2.0) / (3 if lod == 0 else 1)
            box(m, (0.62, 0.08, 0.12), f"brk{k}", "paint_grey", "bracket", M=geom.mat_t(0, R9 + 0.0, z), chamfer=0.01,
                density=0.6)
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 9.0},
        {"name": "node_stack_top", "pos": (0, 0, L), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 9.0},
    ]
    return Geo(root=m, nodes=nodes)


def tank9_surface(s):
    L = F.TANK9_L
    z = s.z
    sh = s.t("shell")
    skin = sh & (s.r > R9 - 0.012) & (np.abs(s.N[:, 2]) < 0.75)
    inner = sh & ~skin
    ring_band = skin & (s.r > R9 + 0.003)
    rng = np.random.default_rng(91)
    # stainless sheet rings (1.2 m tall rolled rings butt-welded), 7 sheets per ring at irregular seeded angles
    stations = [0.0] + list(np.linspace(F.SKIRT9, L - F.SKIRT9, 4)) + [L]
    stations = sorted(set([round(x, 3) for x in stations] + [1.1, L - 1.1]))
    for i in range(len(stations) - 1):
        z0, z1 = stations[i], stations[i + 1]
        band = skin & (z > z0) & (z < z1)
        angs = seeded_angles(7, 300 + i)
        for k in range(7):
            a0, a1 = angs[k], angs[(k + 1) % 7] + (2 * math.pi if k == 6 else 0)
            rel = (s.th - a0) % (2 * math.pi)
            sel = band & (rel < ((a1 - a0) % (2 * math.pi) or 2 * math.pi))
            f = 1.0 + rng.uniform(-0.05, 0.04)
            s.base[sel] *= np.array([f, f, f * rng.uniform(0.985, 1.015)], np.float32)
            s.rough[sel] += rng.uniform(-0.06, 0.07)
            d = np.abs(s.arc(R9, a0))
            weld = band & (d < 0.04)
            s.bead(d, 0.014, 0.0007, weld, ripple_coord=z)
            s.tint(np.clip(1 - d / 0.035, 0, 1) * 0.35, weld, s2l((0.86, 0.72, 0.52)))
        if 0 < i:
            d = np.abs(z - z0)
            s.bead(d, 0.016, 0.0008, skin & (d < 0.04), ripple_coord=s.arc(R9, 0.0))
            s.tint(np.clip(1 - d / 0.03, 0, 1) * 0.4, skin & (d < 0.04), s2l((0.82, 0.68, 0.55)))
    # brushed grain: faint vertical streaking in roughness, a few handling scuffs
    s.rough = np.where(skin, s.rough + 0.05 * (s.noise((6.0, 6.0, 0.3), 3, 51) - 0.5), s.rough)
    scuff = np.clip((s.noise(1.6, 3, 52) - 0.72) * 4, 0, 1)
    s.rough = np.where(skin, s.rough + 0.12 * scuff, s.rough)
    # end flanges: bolt rows; skirts: welded stringer lines visible as faint seams
    for zb in (0.05, L - 0.05):
        rivet_ring(s, skin, R9, zb, 0.075, radius=0.009, height=0.0015)
    for zc in (F.SKIRT9, L - F.SKIRT9):
        rivet_ring(s, ring_band, R9 + 0.01, zc, 0.06, radius=0.008, height=0.0012)
    # white-painted skirts with access doors at irregular angles; small service stencils
    skirt = skin & ((z < 1.1) | (z > L - 1.1)) & ~ring_band
    for th, zc, lab in ((math.radians(-37), 0.62, "ACCESS 9-1"), (math.radians(163), L - 0.6, "ACCESS 9-2"),
                        (math.radians(71), 0.6, None)):
        ha = s.arc(R9, th)
        door = skirt & (np.abs(ha) < 0.31) & (np.abs(z - zc) < 0.24)
        restyle(s, door, "paint_white")
        hatch(s, skirt, ha, z - zc, 0.62, 0.48, label=lab, label_h=0.04)
    for q, lab in enumerate(("I", "II", "III", "IV")):
        th = -math.pi / 2 + q * math.pi / 2
        s.text(s.arc(R9, th + 0.03), z - (L - 0.42), lab, 0.12, skirt, BLACK)
        triangle_mark(s, skirt, s.arc(R9, th), z - (L - 0.22), 0.09, BLACK, down=False)
        triangle_mark(s, skirt, s.arc(R9, th), z - 0.22, 0.09, BLACK, down=True)
    s.text(s.arc(R9, math.radians(-112)), z - 0.85, "GN2 PURGE", 0.05, skirt, BLACK)
    s.text(s.arc(R9, math.radians(23)), z - (L - 0.86), "VENT", 0.05, skirt, BLACK)
    # LOX region (upper part of each section): faint cold-soak colouring and condensation streaks
    lox = skin & (z > 3.6) & (z < L - 1.1)
    streaks(s, lox, 0.10, scale=1.0, seed=8, dark=(0.82, 0.84, 0.86))
    rw = s.t("raceway")
    s.groove(periodic(z, 1.6, 0.05), 0.006, 0.0012, rw)
    s.dots(np.hypot(np.abs(np.abs(s.x) - 0.18), periodic(z, 0.2, 0.1)), 0.006, 0.0008, rw & (s.y > R9 + 0.2))
    restyle(s, inner | s.t("dome"), "stainless")
    s.rough = np.where(inner | s.t("dome"), s.rough + 0.1, s.rough)
    dm = s.t("dome")
    for k in range(10):
        d = np.abs(s.arc(1.0, k * math.pi / 5 + 0.2)) * s.r
        s.bead(d, 0.02, 0.0015, dm & (d < 0.04) & (s.r > 1.2))


register(PartSpec(
    id="tank_9m_l8", category="tank", budget_class="tank", out_dir="Parts", tex=4096,
    build=tank9_geo, surface=tank9_surface, tags=TAGS,
    description="9.0 m propellant tank section, 8 m: bare stainless barrel of welded sheet rings (7 sheets per ring at "
                "irregular seeded angles, so 45-degree twists between stacked sections hide repetition), white "
                "painted skirts with raised joint rings, recessed domes, raceway on +Y.",
    shell={"stainless": (0.006, 7900.0), "paint_white": (0.006, 7900.0), "paint_grey": (0.004, 7900.0)},
    seed=81, preview={"az": 30.0, "el": 12.0, "detail": ((0.0, -R9, 2.0), 25.0, 6.0, 5.0)}))


# ----------------------------------------------------------------------------------------------- engine_heavy
HZT, HRT, HZE = -1.25, 0.21, -F.HEAVY_LEN


def engine_heavy_geo(lod):
    m = Mesh("heavy")
    rc, inj, re_ = 0.33, -0.66, F.HEAVY_EXIT_R
    nb = (14, 8, 5)[lod]
    bz = np.linspace(HZT, HZE, nb + 1)
    wall = 0.02
    inner = [(0.0, inj), (rc - 0.03, inj), (rc - 0.03, -1.02), (HRT, HZT)] + \
            [(float(bell_r(z, HZT, HZE, HRT, re_, 1.6)) - 0.006, float(z)) for z in bz[1:]]
    lip = [(re_ + 0.01, HZE), (re_ + 0.02, HZE + 0.03)]
    outer = [(float(bell_r(z, HZT, HZE, HRT, re_, 1.6)) + wall, float(z)) for z in bz[::-1][1:-1]] + \
            [(HRT + 0.05, HZT), (rc + 0.01, -1.04), (rc + 0.01, inj + 0.03), (0.40, inj + 0.10), (0.42, inj + 0.20),
             (0.30, inj + 0.36), (0.0, inj + 0.38)]
    prof = inner + lip + outer
    rad = [0.0] * len(prof)
    rad[1], rad[2], rad[3] = 0.008, 0.08, 0.12
    rad[-7:] = [0.12, 0.08, 0.02, 0.03, 0.04, 0.08, 0]
    lathe(m, fillet(prof, rad, (3, 2, 1)[lod]), (96, 48, 24)[lod], "body", "steel_nozzle", "body", slot=1, max_w=2.0)
    for k, zb in enumerate((-1.75, -2.35, -2.95)):
        rb = float(bell_r(zb, HZT, HZE, HRT, re_, 1.6)) + wall
        hb = 0.035
        lathe(m, [(rb - 0.005, zb - hb), (rb + 0.016, zb - hb + 0.008), (rb + 0.016, zb + hb - 0.008), (rb - 0.005, zb + hb)],
              (96, 48, 24)[lod], f"band{k}", "inconel", "band", closed=True, max_w=2.0)
    zm = -1.45
    rm = float(bell_r(zm, HZT, HZE, HRT, re_, 1.6)) + wall + 0.05
    tor = [(rm + 0.05 * math.cos(t), zm + 0.05 * math.sin(t)) for t in np.linspace(-math.pi / 2, 1.5 * math.pi, (16, 10, 6)[lod], endpoint=False)]
    lathe(m, tor, (64, 32, 16)[lod], "manifold", "inconel", "manifold", closed=True, max_w=2.0, label=lambda *a: "t")
    # gimbal: interface plate, block, thrust cone to the big injector manifold dome
    sl = (48, 24, 12)[lod]
    lathe(m, fillet([(0.0, -0.06), (0.30, -0.06), (0.30, 0.0), (0.0, 0.0)], [0, 0.01, 0.01, 0], (2, 1, 0)[lod]), sl,
          "mplate", "titanium", "mount")
    box(m, (0.24, 0.24, 0.16), "gblk", "titanium", "mount", M=geom.mat_t(0, 0, -0.14), chamfer=0.015)
    lathe(m, fillet([(0.0, inj + 0.30), (0.34, inj + 0.30), (0.34, inj + 0.36), (0.15, -0.22), (0.0, -0.22)],
                    [0, 0, 0.012, 0.012, 0], (2, 1, 0)[lod]), (64, 32, 16)[lod], "tcone", "titanium", "mount")
    # full-flow: two turbopumps (oxidiser-rich on +X, fuel-rich on -X) each topped by its preburner, hot-gas ducts
    # into the injector manifold
    for side, sx in (("ox", 1.0), ("fu", -1.0)):
        tx = sx * 0.66
        prof_tp = [(0.0, -1.36), (0.12, -1.36), (0.20, -1.30), (0.21, -1.18), (0.12, -1.12), (0.10, -0.92),
                   (0.19, -0.86), (0.20, -0.74), (0.13, -0.68), (0.11, -0.52), (0.16, -0.46), (0.16, -0.30),
                   (0.10, -0.22), (0.0, -0.22)]
        rtp = [0, 0.015, 0.03, 0.02, 0.01, 0.01, 0.02, 0.02, 0.01, 0.01, 0.02, 0.02, 0.02, 0]
        lathe(m, fillet(prof_tp, rtp, (3, 2, 0)[lod]), (48, 24, 12)[lod], f"tp_{side}", "inconel", "tp",
              M=geom.mat_t(tx, 0, 0), max_w=2.0)
        # hot-gas duct from the turbine (top) arching into the injector dome
        pipe(m, [(tx, 0.0, -0.30), (tx * 0.9, 0.0, -0.16), (tx * 0.45, 0.0, -0.18), (sx * 0.30, 0.0, inj + 0.30)], 0.12,
             f"hgd_{side}", "inconel", "duct", lod, bend=0.16)
        # pump discharge lines to the regen manifold / injector
        pipe(m, [(tx, sx * 0.0 + 0.16, -1.05), (tx * 0.75, 0.30, -1.20), (sx * 0.12, rm * 0.95, zm)], 0.065,
             f"dis_{side}", "stainless", "line", lod, bend=0.12)
        # inlet duct from the stage, with bellows
        pipe(m, [(tx, 0.0, 0.0), (tx, 0.0, -0.20)], 0.11, f"in_{side}", "stainless", "line", lod)
        if lod < 2:
            for b in range(3):
                zb = -0.05 - 0.04 * b
                lathe(m, [(0.0, zb - 0.012), (0.125, zb - 0.012), (0.125, zb + 0.012), (0.0, zb + 0.012)], (24, 16)[lod],
                      f"bel_{side}{b}", "stainless", "band", M=geom.mat_t(tx, 0, 0))
    collar_z = inj - 0.30
    lathe(m, fillet([(rc - 0.01, collar_z - 0.05), (rc + 0.045, collar_z - 0.05), (rc + 0.045, collar_z + 0.05),
                     (rc - 0.01, collar_z + 0.05)], [0, 0.012, 0.012, 0], (2, 1, 0)[lod]), (64, 32, 16)[lod], "collar",
          "titanium", "collar", closed=True)
    for k, a in enumerate((math.radians(135), math.radians(225))):
        c, sn = math.cos(a), math.sin(a)
        actuator(m, (0.72 * c, 0.72 * sn, -0.05), ((rc + 0.08) * c, (rc + 0.08) * sn, collar_z), f"act{k}", lod)
    if lod == 0:
        for k, a in enumerate((0.9, 2.2, -2.0, -0.7)):
            c, sn = math.cos(a), math.sin(a)
            pipe(m, [(0.30 * c, 0.30 * sn, -0.06), (0.40 * c, 0.40 * sn, inj + 0.2), ((rc + 0.03) * c, (rc + 0.03) * sn, inj - 0.2)],
                 0.012, f"harn{k}", "paint_black", "harness", lod, bend=0.06)
    g = Geo(root=m)
    g.nodes = [{"name": "node_stack_top", "pos": (0, 0, 0), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 1.25,
                "note": "gimbal interface; attaches to mount_9m_34 node_engine_<n>"}]
    g.markers = [{"name": "fx_thrust_0", "pos": (0, 0, HZE), "axis_z": (0, 0, 1), "exhaust": [0, 0, -1],
                  "note": "nozzle exit centre; exhaust along -Z"}]
    return g


def engine_heavy_surface(s):
    body = s.t("body")
    nr = (s.N[:, 0] * s.x + s.N[:, 1] * s.y) / np.maximum(s.r, 1e-6)
    inner = body & ((nr < -0.15) | ((s.N[:, 2] < -0.9) & (s.z > -0.8)))
    outer = body & ~inner
    bell_out = outer & (s.z < HZT + 0.02)
    restyle(s, outer & (s.z >= HZT + 0.02), "inconel")
    n_tubes = 288
    pitch = 2 * math.pi * np.maximum(s.r, 0.1) / n_tubes
    d = np.abs((s.th * n_tubes / (2 * math.pi) + 0.5) % 1.0 - 0.5) * pitch
    s.height += np.where(bell_out, 0.0014 * np.cos(math.pi * d / pitch) ** 2, 0).astype(np.float32)
    s.cavity *= np.where(bell_out, 1 - 0.16 * (d / (pitch / 2)) ** 4, 1).astype(np.float32)
    nozzle_heat(s, HZT, HZE, HRT, F.HEAVY_EXIT_R, inner, bell_out)
    for zb in (-1.75, -2.35, -2.95):
        s.groove(np.abs(np.abs(s.z - zb) - 0.04), 0.004, 0.0009, bell_out & (np.abs(s.z - zb) < 0.06))
    t = np.clip((HZT - s.z) / (HZT - HZE), 0, 1)
    soot(s, inner, 0.35 + 0.35 * (1 - t))
    inj_face = body & (s.N[:, 2] < -0.9) & (s.z > -0.8) & (s.r < 0.29)
    restyle(s, inj_face, "copper_chamber")
    s.groove(np.hypot(periodic(s.x, 0.022), periodic(s.y, 0.022)), 0.007, 0.002, inj_face, darken=0.6)
    soot(s, bell_out, np.clip((s.z - (HZE + 0.12)) / -0.12, 0, 1) * 0.5)
    # turbomachinery: ox-rich side satin bright, fuel-rich side heat-tinted; bolted flanges
    tp = s.t("tp")
    for sx in (1.0, -1.0):
        lx = s.x - sx * 0.66
        rl = np.hypot(lx, s.y)
        ang = np.arctan2(s.y, lx)
        side = tp & (lx * 0 + np.sign(s.x) == sx) & (np.abs(s.N[:, 2]) < 0.35)
        for zf in (-0.80, -1.24, -0.38):
            dd = np.hypot(s.z - zf, periodic(ang * rl, 0.04))
            s.dots(dd, 0.008, 0.002, side & (np.abs(s.z - zf) < 0.02))
    s.tint(np.where(s.x < 0, 0.35, 0.0) * np.clip((-0.3 - s.z) / 0.8, 0, 1), tp, s2l((0.55, 0.42, 0.32)))
    s.text(np.arctan2(s.y, s.x - 0.66) * 0.16, s.z + 0.60, "OX-TP", 0.03, tp & (s.x > 0.75), BLACK)
    s.text(np.arctan2(s.y, s.x + 0.66) * 0.16, s.z + 0.60, "FU-TP", 0.03, tp & (s.x < -0.75), BLACK)
    duct = s.t("duct")
    s.tint(0.35, duct, s2l((0.60, 0.48, 0.38)))
    s.groove(periodic(s.z, 0.3), 0.005, 0.001, duct)
    mt = s.t("mount")
    restyle(s, mt & (s.z < -0.05), "paint_dark")
    s.dots(np.hypot(np.abs(s.r - 0.26), periodic(s.th * 0.26, 0.05)), 0.01, 0.003, mt & (s.N[:, 2] > 0.9))
    line = s.t("line")
    s.groove(periodic(s.z, 0.4), 0.004, 0.0008, line)
    for tg in ("band", "manifold", "collar"):
        sel = s.t(tg)
        s.rough = np.where(sel, s.rough + 0.06 * (s.noise(4.0, 2, 3) - 0.5), s.rough)
    hot = inner & (s.z < -0.8)
    e = np.where(hot, 0.3 + 0.7 * np.exp(-((s.z - HZT) / 0.8) ** 2), 0)
    e = np.where(bell_out, 0.25 * np.exp(-((s.z - HZT) / 0.45) ** 2), e)
    s.emis = (e[:, None] * np.array([1.0, 0.45, 0.14], np.float32)[None, :]).astype(np.float32)


register(PartSpec(
    id="engine_heavy", category="engine", budget_class="engine", out_dir="Parts", tex=2048,
    build=engine_heavy_geo, surface=engine_heavy_surface, tags=TAGS, slots=["main", "hot"], emissive=True,
    description="2.6 MN-class full-flow staged-combustion methalox engine (sea-level / vacuum compromise): exit "
                "1.3 m, 3.1 m long; oxidiser-rich (+X) and fuel-rich (-X) turbopumps with preburners and hot-gas "
                "ducts into a large injector manifold, regenerative tube-wall bell, gimbal actuators at 135/225 deg.",
    stack_role="engine", seed=82,
    mass_override={"value_kg": 1700.0, "method": "catalogue value (spec 3.1 #13)"},
    shell={"steel_nozzle": (0.005, 8200.0), "inconel": (0.008, 8200.0), "titanium": (0.01, 4500.0)},
    preview={"az": 40.0, "el": 10.0, "detail": ((0.3, 0.0, -0.6), 65.0, 12.0, 2.2)}))


# ----------------------------------------------------------------------------------------------- mount_9m_34
def engine_positions9():
    pos = []
    for n, r, ph in F.RING9:
        for k in range(n):
            a = ph + k * 2 * math.pi / n
            pos.append((r * math.cos(a), r * math.sin(a)))
    return pos


def mount9_geo(lod):
    H = F.MOUNT9_H
    m = Mesh("mount9")
    prof = [(R9 - 0.10, 0.0), (R9, 0.0), (R9, H), (R9 - W9, H), (R9 - W9, 0.06), (R9 - 0.10, 0.06)]
    if lod == 0:
        prof = prof[:2] + [(R9, 0.60), (R9 + 0.01, 0.62), (R9 + 0.01, 0.72), (R9, 0.74)] + prof[2:]
    lathe(m, fillet(prof, [0, 0.008] + [0] * (len(prof) - 2), F.FIL[lod], closed=True), SEG9[lod], "skirt", "stainless",
          "shell", closed=True, max_w=4.0, density=lambda rmin, rmax, kind: 0.4 if rmax < R9 - W9 + 1e-3 else 1.0)
    lathe(m, [(0.0, H - 0.12), (R9 - W9 - 0.003, H - 0.12), (R9 - W9 - 0.003, H - 0.04), (0.0, H - 0.04)],
          (64, 32, 16)[lod], "topplate", "stainless", "plate", density=0.15, max_w=6.0)
    hz = F.HEATSHIELD9_Z
    # quilted blanket as one disk: with 34 openings only 8 cm apart a holed plate does not triangulate robustly;
    # the bells pass through it inside their boots (which hang just below the blanket)
    lathe(m, [(0.0, hz - 0.08), (R9 - W9 - 0.003, hz - 0.08), (R9 - W9 - 0.003, hz), (0.0, hz)], SEG9[lod], "shield",
          "blanket_aft", "shield", max_w=4.0, label=lambda r, z, dr, dz: ("d", "R") if dz == 0 else ("e", "A"))
    for k, (x, y) in enumerate(engine_positions9() if lod < 2 else []):
        prof_b = [(0.56, hz - 0.36), (0.62, hz - 0.08), (0.605, hz - 0.08), (0.545, hz - 0.36)]
        lathe(m, prof_b, (20, 10)[lod], f"boot{k}", "ablative_tan", "boot", M=geom.mat_t(x, y, 0.0), closed=True,
              density=0.5)
    # eight hold-down lugs outside the skirt (start 2 cm above the bottom plane so the 9.0 m interface stays exact)
    for k in range(8):
        a = math.pi / 8 + k * math.pi / 4
        M = geom.chain(geom.mat_rz(a), geom.mat_t(R9 + 0.20, 0, 0.42))
        box(m, (0.52, 0.80, 0.80), f"lug{k}", "stainless", "lug", M=M, chamfer=0.03, density=0.6)
        if lod < 2:
            for j, dy in enumerate((-0.28, 0.28)):
                M2 = geom.chain(geom.mat_rz(a), geom.mat_t(R9 + 0.05, dy, 1.05))
                box(m, (0.30, 0.10, 0.50), f"lugrib{k}{j}", "stainless", "lug", M=M2, chamfer=0.01, density=0.5)
    raceway9(m, 1.3, H - 0.05, lod)
    if lod < 2:
        for k, a in enumerate((math.radians(-50), math.radians(-130), math.radians(20), math.radians(160))):
            M = geom.chain(geom.mat_rz(a), geom.mat_t(R9 - 0.01, 0, 2.6))
            box(m, (0.07, 0.7, 0.45), f"vent{k}", "paint_grey", "vent", M=M, chamfer=0.012)
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 9.0,
         "note": "vehicle bottom plane; seats on pad9_mount node_vehicle via the eight hold-down lugs"},
        {"name": "node_stack_top", "pos": (0, 0, H), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 9.0},
    ]
    for k, (x, y) in enumerate(engine_positions9()):
        ring = 0 if k < 4 else (1 if k < 16 else 2)
        nodes.append({"name": f"node_engine_{k}", "pos": (x, y, F.ENGINE9_PLANE), "axis_z": (0, 0, -1), "kind": "engine",
                      "diameter": 1.25, "note": f"ring {ring} of 4/12/18" + (
                          "; part of the S2 pattern of 7" if k in F.S2_ENGINE_NODES else "")})
    return Geo(root=m, nodes=nodes)


def mount9_surface(s):
    H = F.MOUNT9_H
    sh = s.t("shell")
    skin = sh & (s.r > R9 - 0.005) & (np.abs(s.N[:, 2]) < 0.75)
    inner = sh & ~skin
    restyle(s, skin & (s.z > 0.75), "paint_white")
    rivet_columns(s, skin & (s.z > 0.8) & (s.z < H - 0.15), R9, 0.30, 0.85, H - 0.2, 0.065)
    rivet_ring(s, skin, R9, H - 0.06, 0.08, radius=0.009, height=0.0015)
    for th in seeded_angles(9, 77):
        d = np.abs(s.arc(R9, th))
        s.groove(d, 0.005, 0.001, skin & (d < 0.02) & (s.z > 0.75))
    s.groove(np.abs(s.z - 2.2), 0.005, 0.001, skin & (np.abs(s.z - 2.2) < 0.02))
    for th, zc, lab in ((math.radians(-70), 1.7, "ENG BAY 1"), (math.radians(-110), 1.7, "ENG BAY 2"),
                        (math.radians(200), 1.9, "HYD 3"), (math.radians(-20), 1.9, "HYD 4")):
        hatch(s, skin, s.arc(R9, th), s.z - zc, 0.8, 0.7, label=lab, label_h=0.05)
    s.text(s.arc(R9, -math.pi / 2), s.z - 3.6, "STAGE 1 AFT", 0.16, skin, BLACK)
    band = skin & (s.z < 0.75)
    restyle(s, band, "paint_black")
    soot(s, skin, np.clip((1.4 - s.z) / 1.4, 0, 1) ** 2 * 0.35 * (0.6 + 0.8 * s.noise((1.0, 1.0, 0.5), 3, 9)))
    streaks(s, skin & (s.z > 0.75), 0.10, seed=4)
    restyle(s, inner, "stainless")
    shield = s.t("shield")
    q = 0.2
    du, dv = periodic(s.x, q), periodic(s.y, q)
    pillow = (1 - (du / (q / 2)) ** 2) * (1 - (dv / (q / 2)) ** 2)
    bottom = shield & (s.N[:, 2] < -0.5)
    s.height += np.where(bottom, 0.007 * np.sqrt(np.clip(pillow, 0, 1)), 0).astype(np.float32)
    s.groove(np.minimum(du, dv), 0.005, 0.002, bottom, darken=0.3)
    soot(s, shield, 0.3 + 0.45 * s.noise(0.7, 4, 5))
    boot = s.t("boot")
    s.height += np.where(boot, 0.008 * np.cos(2 * math.pi * s.z / 0.04), 0).astype(np.float32)
    soot(s, boot, 0.35 + 0.4 * s.noise(2.0, 3, 6))
    lug = s.t("lug")
    s.dots(np.hypot(periodic(s.z, 0.12), periodic(s.x + s.y, 0.12)), 0.016, 0.004, lug & (np.abs(s.N[:, 2]) < 0.4))
    soot(s, lug, 0.2 * s.noise(1.5, 2, 7))
    vent = s.t("vent")
    s.groove(periodic(s.z, 0.04), 0.014, 0.005, vent & (np.abs(s.N[:, 2]) < 0.3) & (s.r > R9 + 0.02), darken=0.7)
    rw = s.t("raceway")
    s.groove(periodic(s.z, 1.6, 0.05), 0.006, 0.0012, rw)


register(PartSpec(
    id="mount_9m_34", category="structure", budget_class="facility", out_dir="Parts", tex=4096,
    build=mount9_geo, surface=mount9_surface, tags=TAGS,
    description="9.0 m first-stage aft section / thrust structure, 4.5 m: 34 engine positions in rings of 4 + 12 + 18 "
                "(r 0.95 / 2.55 / 3.84 m) at the engine plane z = 2.4, quilted aft heat shield with engine boots, "
                "eight external hold-down lugs, raceway on +Y. node_engine_0..3 + 4, 8, 12 form the 7-engine S2 "
                "pattern, so the same part serves the second stage. Uses the facility budget class (34 boots).",
    shell={"stainless": (0.008, 7900.0), "paint_white": (0.008, 7900.0), "blanket_aft": (0.03, 400.0),
           "ablative_tan": (0.01, 1200.0)},
    extra_mass=[(9000.0, (0.0, 0.0, 2.6), "thrust puck and engine bay structure (internal, not modelled)")],
    seed=83, preview={"az": 35.0, "el": -18.0, "lift": 6.0, "lens": 35.0,
                      "detail": ((0.0, -1.0, 0.4), 15.0, -40.0, 6.5)}))


# ----------------------------------------------------------------------------------------------- interstage_9m
def interstage9_geo(lod):
    H = F.INTERSTAGE9_H
    m = Mesh("is9")
    seg = SEG9[lod]
    lo = [(R9 - W9, 0.0), (R9, 0.0), (R9, 2.6), (R9 - W9, 2.6)]
    lathe(m, fillet(lo, [0, 0.01, 0.006, 0], F.FIL[lod], closed=True), seg, "lower", "paint_white", "shell", closed=True,
          max_w=4.0, density=lambda rmin, rmax, kind: 0.3 if rmax < R9 - W9 + 1e-3 else 1.0)
    hi = [(R9 - W9, 5.3), (R9, 5.3), (R9, H - 0.12), (R9 - 0.006, H - 0.11), (R9 - 0.006, H - 0.035),
          (R9, H - 0.025), (R9, H), (R9 - 0.12, H), (R9 - 0.12, H - 0.2), (R9 - W9, H - 0.22)]
    lathe(m, fillet(hi, [0, 0.006, 0, 0, 0, 0, 0, 0, 0, 0], F.FIL[lod], closed=True), seg, "upper", "paint_white",
          "shell", closed=True, max_w=4.0, density=lambda rmin, rmax, kind: 0.3 if rmax < R9 - W9 + 1e-3 else 1.0)
    # hot-staging vent ring: posts with open slots between them
    npost = (36, 24, 12)[lod]
    for k in range(npost):
        a = (k + 0.5) * 2 * math.pi / npost
        M = geom.chain(geom.mat_rz(a), geom.mat_t(R9 - 0.06, 0, (2.6 + 5.3) / 2))
        box(m, (0.12, 0.40, 2.7 + 0.04), f"post{k}", "stainless", "post", M=M, chamfer=0.012, density=0.6)
    # protective dome over the stage below
    rim = R9 - W9 - 0.01
    dome = [(0.0, 0.9)] + geom.dome_profile(rim, 0.9, 0.9, (6, 4, 2)[lod], up=True)
    dome = [(r, z) for r, z in dome]
    lathe(m, dome, (64, 32, 16)[lod], "dome", "stainless", "dome", density=0.25, max_w=6.0)
    raceway9(m, 0.05, 2.55, lod, key="raceway_lo")
    raceway9(m, 5.35, H - 0.25, lod, key="raceway_hi")
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 9.0},
        {"name": "node_stack_top", "pos": (0, 0, H), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 9.0,
         "note": "separation plane (hot staging: S2 lights first, exhaust vents through the post ring)"},
    ]
    return Geo(root=m, nodes=nodes)


def interstage9_surface(s):
    H = F.INTERSTAGE9_H
    sh = s.t("shell")
    skin = sh & (s.r > R9 - 0.008) & (np.abs(s.N[:, 2]) < 0.75)
    inner = sh & ~skin
    a = s.arc(R9, -math.pi / 2)
    rivet_columns(s, skin & (s.z < 2.5) & (s.z > 0.15), R9, 0.3, 0.2, 2.45, 0.07)
    rivet_columns(s, skin & (s.z > 5.4) & (s.z < H - 0.25), R9, 0.3, 5.45, H - 0.3, 0.07)
    sep = skin & (s.z > H - 0.12)
    restyle(s, sep, "stainless")
    rivet_ring(s, sep, R9, H - 0.06, 0.06, radius=0.008, height=0.0013)
    # black roll-pattern quadrants on the upper band, scorch from hot staging around the vent ring
    q = ((np.floor((s.th + math.pi) / (math.pi / 2)) % 2) == 0) & (s.z > 5.9) & (s.z < 6.5)
    restyle(s, skin & q, "paint_black")
    near = np.clip(1 - np.minimum(np.abs(s.z - 2.6), np.abs(s.z - 5.3)) / 0.8, 0, 1)
    soot(s, skin, near * 0.45 * (0.6 + 0.8 * s.noise((1.0, 1.0, 0.3), 3, 61)))
    post = s.t("post")
    soot(s, post, 0.35 + 0.35 * s.noise(1.5, 3, 62))
    s.tint(0.3, post, s2l((0.70, 0.58, 0.48)))
    s.text(a, s.z - 1.4, "INTERSTAGE 9", 0.16, skin, BLACK)
    s.text(a, s.z - 1.15, "HOT STAGING - KEEP CLEAR", 0.06, skin, BLACK)
    restyle(s, inner, "stainless")
    s.rough = np.where(inner, s.rough + 0.1, s.rough)
    dm = s.t("dome")
    soot(s, dm & (s.N[:, 2] > 0), 0.35 + 0.4 * s.noise(0.8, 3, 63))
    rw = s.t("raceway")
    s.groove(periodic(s.z, 1.6, 0.05), 0.006, 0.0012, rw)
    streaks(s, skin, 0.06, seed=6)


register(PartSpec(
    id="interstage_9m", category="structure", budget_class="facility", out_dir="Parts", tex=4096,
    build=interstage9_geo, surface=interstage9_surface, tags=TAGS,
    description="9.0 m hot-staging interstage, 7 m: solid lower skirt, open vent ring of 36 stainless posts "
                "(z 2.6-5.3 m) for S2 exhaust during hot staging, upper band with roll-pattern quadrants, "
                "separation ring at the top (node_stack_top), protective dome over the stage below. Uses the facility "
                "budget class (vent posts).",
    shell={"paint_white": (0.008, 2800.0), "stainless": (0.01, 7900.0)},
    seed=84, preview={"az": 30.0, "el": 14.0, "detail": ((0.0, -R9, 4.0), 25.0, 6.0, 6.0)}))


# ----------------------------------------------------------------------------------------------- adapter_9m_3m7
def adapter9_geo(lod):
    H = F.ADAPTER9_H
    m = Mesh("ad9")
    r2 = F.R
    prof = [(R9 - 0.12, 0.0), (R9, 0.0), (R9, 0.25), (R9 - 0.05, 0.32), (r2 + 0.05, H - 0.22), (r2, H - 0.16), (r2, H),
            (r2 - 0.10, H), (r2 - 0.10, H - 0.16), (R9 - 0.12, 0.30)]
    prof = fillet(prof, [0, 0.008, 0, 0.05, 0.05, 0, 0.005, 0, 0, 0], F.FIL[lod], closed=True)
    lathe(m, prof, SEG9[lod], "shell", "paint_white", "shell", closed=True, max_w=4.0)
    for k, (zf) in enumerate((2.0, 4.2) if lod < 2 else ()):
        rf = R9 - (R9 - r2) * (zf - 0.3) / (H - 0.5)
        lathe(m, [(rf - 0.22, zf - 0.04), (rf - 0.03, zf - 0.04), (rf - 0.03, zf + 0.04), (rf - 0.22, zf + 0.04)],
              (64, 32)[lod], f"frame{k}", "al_li", "frame", closed=True, density=0.3)
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 9.0},
        {"name": "node_stack_top", "pos": (0, 0, H), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 3.7,
         "note": "S3 (tank_3m7_l6_upper) bottom plane; the separation stays with S2"},
    ]
    return Geo(root=m, nodes=nodes)


def adapter9_surface(s):
    H = F.ADAPTER9_H
    sh = s.t("shell")
    nr = (s.N[:, 0] * s.x + s.N[:, 1] * s.y) / np.maximum(s.r, 1e-6)
    outer = sh & (nr > 0.3) & (s.z > 0.3) & (s.z < H - 0.18)
    inner = sh & (nr < -0.3)
    rivet_ring(s, sh & (np.abs(s.N[:, 2]) < 0.3), R9, 0.12, 0.08, radius=0.009, height=0.0014)
    rivet_ring(s, sh & (np.abs(s.N[:, 2]) < 0.3), F.R, H - 0.08, 0.06, radius=0.008, height=0.0012)
    # stringer lines converging up the cone, frame rivet rows, two access doors, vent louvres
    for k in range(40):
        th = k * 2 * math.pi / 40
        d = np.abs(s.arc(1.0, th)) * s.r
        s.bead(d, 0.03, 0.0008, outer & (d < 0.03))
    for zf in (2.0, 4.2):
        rf = R9 - (R9 - F.R) * (zf - 0.3) / (H - 0.5)
        a = s.arc(1.0, 0.0) * s.r
        dd = np.hypot(periodic(a, 0.07), s.z - zf)
        s.dots(dd, 0.007, 0.001, outer & (np.abs(s.z - zf) < 0.02))
    for th, zc in ((math.radians(-60), 1.2), (math.radians(150), 1.5)):
        a = s.arc(1.0, th) * s.r
        hatch(s, outer, a, s.z - zc, 0.9, 0.7, label=None)
    for th in (math.radians(-120), math.radians(30), math.radians(95)):
        a = s.arc(1.0, th) * s.r
        sel = outer & (np.abs(a) < 0.45) & (np.abs(s.z - 3.0) < 0.3)
        s.groove(periodic(s.z, 0.05), 0.016, 0.006, sel, darken=0.7)
    s.text(s.arc(1.0, -math.pi / 2) * s.r, s.z - 3.8, "S2 / S3 ADAPTER", 0.14, outer, BLACK)
    restyle(s, inner, "al_li")
    s.rough = np.where(inner, s.rough + 0.1, s.rough)
    streaks(s, outer, 0.06, seed=9)


register(PartSpec(
    id="adapter_9m_3m7", category="adapter", budget_class="structure", out_dir="Parts", tex=4096,
    build=adapter9_geo, surface=adapter9_surface, tags=TAGS,
    description="Conical adapter 9.0 m to 3.7 m, 7 m: stringer-stiffened cone with two internal ring frames, access "
                "doors and vents; encloses engine_vacuum of S3; separation at the 3.7 m top stays with S2.",
    shell={"paint_white": (0.008, 2800.0), "al_li": (0.004, 2700.0)},
    seed=85, preview={"az": 30.0, "el": 16.0, "detail": ((0.0, -3.4, 2.5), 25.0, 10.0, 5.0)}))


# ----------------------------------------------------------------------------------------------- fairing_lander_5m2
def fairing_l_profile(lod):
    H, RB, B = F.FAIRING_L_H, F.FAIRING_L_R, 0.25
    nb = (6, 4, 2)[lod]
    out = [(F.R, B + 0.004), (F.R, B + 0.20)]
    for k in range(1, nb + 1):  # flare 3.7 -> 5.2 m (S-curve)
        t = k / nb
        out.append((F.R + (RB - F.R) * (3 * t * t - 2 * t ** 3), B + 0.20 + 1.0 * t))
    out.append((RB, 6.3))
    nt = (8, 5, 2)[lod]
    for k in range(1, nt + 1):  # boat-tail to the open 3.7 m top ring
        t = k / nt
        out.append((RB - (RB - F.R - 0.06) * (1 - math.cos(t * math.pi / 2)) ** 1.0 * 1.0, 6.3 + (H - 0.05 - 6.3) * t))
    out.append((F.R + 0.06, H))
    t = 0.035
    inner = [(r - t, z) for r, z in out[::-1]]
    inner[0] = (F.R + 0.06 - 0.09, H)
    inner[-1] = (F.R - t, B + 0.004)
    return out + inner


def fairing_lander_geo(lod):
    H, B = F.FAIRING_L_H, 0.25
    m = Mesh("fl")
    lathe(m, fillet([(F.R - 0.10, 0.0), (F.R, 0.0), (F.R, B), (F.R - 0.10, B)], [0, 0.006, 0, 0], F.FIL[lod], closed=True),
          (64, 32, 16)[lod], "base", "al_li", "base", closed=True)
    prof = fairing_l_profile(lod)
    lab = lambda r, z, dr, dz: ("out" if dz > 0 or (dz == 0 and dr > 0) else "in",
                                "flare" if z < 1.5 else ("barrel" if z < 6.3 else "tail"))
    halves = []
    for name, a0 in (("fairing_half_a", -math.pi / 2), ("fairing_half_b", math.pi / 2)):
        hm = Mesh(name)
        lathe(hm, prof, (48, 24, 8)[lod], "shell", "paint_white", "half", closed=True, arc=(a0, a0 + math.pi), max_w=3.4,
              label=lab)
        sx = 1.0 if a0 < 0 else -1.0
        halves.append((name, hm, (sx * F.R, 0.0, B)))
    nodes = [{"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 3.7,
              "note": "shares adapter_payload_3m7's top node with decoupler_3m7"}]
    mech = {"type": "jettison_halves", "hinge_axis": [0, 1, 0],
            "objects": {"fairing_half_a": {"pivot": [F.R, 0, B], "open_angle_deg": -35.0},
                        "fairing_half_b": {"pivot": [-F.R, 0, B], "open_angle_deg": 35.0}},
            "note": "rotate about the hinge axis through each pivot to open, then release"}
    return Geo(root=m, children=halves, nodes=nodes, mechanism=mech)


def fairing_lander_surface(s):
    H = F.FAIRING_L_H
    half = s.t("half")
    nr = (s.N[:, 0] * s.x + s.N[:, 1] * s.y) / np.maximum(s.r, 1e-6)
    seamface = half & (np.abs(s.x) < 0.05) & (np.abs(s.N[:, 0]) > 0.9)
    outside = half & (nr > 0.15) & ~seamface
    inner = half & ~outside & ~seamface
    restyle(s, inner, "blanket_aft")
    q = 0.3
    pil = (1 - (periodic(s.z, q) / (q / 2)) ** 2) * (1 - (periodic(s.arc(2.5, 0), q) / (q / 2)) ** 2)
    s.height += np.where(inner, 0.008 * np.sqrt(np.clip(pil, 0, 1)), 0).astype(np.float32)
    restyle(s, seamface, "composite_black")
    d = np.abs(s.x)
    s.groove(d, 0.007, 0.002, outside & (d < 0.02), darken=0.6)
    s.dots(np.hypot(d - 0.035, periodic(s.z, 0.06)), 0.005, 0.0008, outside & (d < 0.06))
    for zz in (1.45, 6.3, 3.9):
        s.groove(np.abs(s.z - zz), 0.005, 0.001, outside & (np.abs(s.z - zz) < 0.02))
    rivet_ring(s, outside, F.FAIRING_L_R, 1.47, 0.06)
    rivet_ring(s, outside, F.R + 0.06, H - 0.05, 0.05)
    a = s.arc(F.FAIRING_L_R, -math.pi / 2)
    s.text(a, s.z - 4.6, "PAYLOAD SHROUD", 0.16, outside, BLACK)
    s.text(a, s.z - 4.3, "DANGER - PYROTECHNIC SEPARATION", 0.05, outside, BLACK)
    for k, zv in enumerate((2.0, 2.3)):
        dd = np.hypot(periodic(a, 0.7, 0.35), s.z - zv)
        s.groove(np.abs(dd - 0.035), 0.007, 0.002, outside & (dd < 0.06) & (np.abs(a) < 2.0), darken=0.4)
    streaks(s, outside, 0.05, seed=7)


register(PartSpec(
    id="fairing_lander_5m2", category="structure", budget_class="structure", out_dir="Parts", tex=4096,
    build=fairing_lander_geo, surface=fairing_lander_surface, tags=TAGS,
    description="Hammerhead lander shroud, 9.5 m: 3.7 m base ring (root, stays), S-curve flare to a 5.2 m barrel, "
                "boat-tail to an open 3.7 m top ring that closes around service_3m7. Two halves fairing_half_a (+X) / "
                "fairing_half_b (-X) split on the YZ plane, pivots on their base hinge lines (axis Y). Encloses "
                "decoupler_3m7, lander_descent_3m7 and the folded legs.",
    shell={"paint_white": (0.03, 1600.0), "al_li": (0.012, 2700.0)},
    extra_mass=[(900.0, (0.0, 0.0, 4.0), "acoustic blankets, separation system, rails")],
    seed=86, preview={"portrait": True, "az": 35.0, "el": 14.0, "detail": ((0.0, -2.6, 1.6), 25.0, 6.0, 4.0)}))


# ----------------------------------------------------------------------------------------------- decoupler_3m7
def decoupler_geo(lod):
    H = F.DECOUPLER_H
    m = Mesh("dec")
    R = F.R
    prof = [(R - 0.10, 0.0), (R, 0.0), (R, 0.47), (R - 0.008, 0.48), (R - 0.008, 0.52), (R, 0.53), (R, H), (R - 0.10, H),
            (R - 0.10, 0.62), (R - 0.16, 0.60), (R - 0.16, 0.40), (R - 0.10, 0.38)]
    lathe(m, fillet(prof, [0, 0.006, 0, 0, 0, 0, 0.006, 0, 0.01, 0, 0, 0.01], F.FIL[lod], closed=True), F.SEG[lod], "ring",
          "paint_white", "shell", closed=True)
    if lod < 2:
        for k in range(8):  # separation springs (pushers) and pyro bolt housings on the inner flange
            a = (k + 0.5) * math.pi / 4
            c, s_ = math.cos(a), math.sin(a)
            lathe(m, fillet([(0.0, 0.62), (0.05, 0.62), (0.05, 0.92), (0.03, 0.96), (0.0, 0.96)], [0, 0.01, 0.01, 0, 0], 1),
                  (16, 10)[lod], f"push{k}", "stainless", "pusher", M=geom.mat_t((R - 0.13) * c, (R - 0.13) * s_, 0.0),
                  density=0.6)
            M = geom.chain(geom.mat_rz(a + math.pi / 8), geom.mat_t(R - 0.20, 0, 0.5))
            box(m, (0.10, 0.12, 0.16), f"bolt{k}", "paint_grey", "bolt", M=M, chamfer=0.01, density=0.6)
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 3.7},
        {"name": "node_stack_top", "pos": (0, 0, H), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 3.7,
         "note": "lander_descent_3m7 bottom; the ring stays with S3 and encloses the landing-engine bell"},
    ]
    return Geo(root=m, nodes=nodes)


def decoupler_surface(s):
    sh = s.t("shell")
    skin = sh & (s.r > F.R - 0.01) & (np.abs(s.N[:, 2]) < 0.75)
    inner = sh & ~skin
    band = skin & (np.abs(s.z - 0.5) < 0.09)
    restyle(s, band, "stainless")
    s.groove(np.abs(s.z - 0.5), 0.006, 0.002, skin & (np.abs(s.z - 0.5) < 0.02), darken=0.6)
    rivet_ring(s, skin, F.R, 0.06, 0.05, radius=0.008, height=0.0012)
    rivet_ring(s, skin, F.R, 0.94, 0.05, radius=0.008, height=0.0012)
    rivet_ring(s, band, F.R, 0.44, 0.09, radius=0.012, height=0.002)
    rivet_ring(s, band, F.R, 0.56, 0.09, radius=0.012, height=0.002, theta0=0.045)
    a = s.arc(F.R, -math.pi / 2)
    s.text(a, s.z - 0.25, "SEPARATION PLANE", 0.06, skin, BLACK)
    for q in range(4):
        th = -math.pi / 2 + q * math.pi / 2
        triangle_mark(s, skin, s.arc(F.R, th), s.z - 0.75, 0.07, BLACK, down=False)
    restyle(s, inner, "al_li")


register(PartSpec(
    id="decoupler_3m7", category="structure", budget_class="structure", out_dir="Parts", tex=2048,
    build=decoupler_geo, surface=decoupler_surface, tags=TAGS,
    description="3.7 m separation ring, 1.0 m: frangible stainless band at mid-height, eight separation springs and "
                "pyro bolt housings inside; stays with S3 and encloses the landing-engine bell.",
    shell={"paint_white": (0.012, 2700.0), "stainless": (0.01, 7900.0), "al_li": (0.01, 2700.0)},
    seed=87, preview={"az": 30.0, "el": 28.0, "detail": ((0.0, -1.85, 0.5), 25.0, 10.0, 2.2)}))
