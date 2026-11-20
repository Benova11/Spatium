"""Engines: engine_booster (sea-level, ~850 kN class, gas-generator cycle look) and engine_vacuum
(upper stage, regeneratively cooled throat section + radiatively cooled niobium nozzle extension).

Engine frame: pivot = centre of the top gimbal interface plane (node_stack_top, +Z); the engine hangs along -Z.
Turbopump on +X, actuators on -X / -Y, fuel lines on -Y side, gas-generator exhaust on +X.
"""
import math
import numpy as np

from spatium_art import geom
from spatium_art.geom import Mesh, lathe, box, tube, fillet, fillet3d
from spatium_art.surface import s2l
from . import PartSpec, Geo, register, family as F
from .common import periodic, restyle, soot, BLACK

TAGS = ["mount", "body", "band", "tp", "gg", "duct", "line", "act_body", "act_rod", "harness", "collar", "ext",
        "manifold", "valve"]


def _seg(lod, base):
    return max(6, base >> lod)


def bell_r(z, z_throat, z_exit, r_throat, r_exit, k=1.7):
    t = np.clip((z_throat - z) / (z_throat - z_exit), 0, 1)
    return r_throat + (r_exit - r_throat) * (1 - (1 - t) ** k)


def pipe(m, pts, r, key, mat, tag, lod, bend=0.08, slot=0, caps=(True, True)):
    sides = (16, 10, 6)[lod]
    path = fillet3d(pts, bend, (4, 2, 1)[lod])
    tube(m, path, r, sides, key, mat, tag, slot, caps=caps, density=0.8)


def actuator(m, top, bottom, key, lod):
    top, bottom = np.array(top, float), np.array(bottom, float)
    d = bottom - top
    L = np.linalg.norm(d)
    u = d / L
    mid = top + u * (0.58 * L)
    pipe(m, [top + u * 0.05, mid], 0.038, f"{key}_cyl", "paint_grey", "act_body", lod)
    pipe(m, [mid - u * 0.02, bottom - u * 0.05], 0.018, f"{key}_rod", "stainless", "act_rod", lod)
    for p, k in ((top, "a"), (bottom, "b")):
        geom.beam(m, p - u * 0.06, p + u * 0.03, 0.07, 0.05, f"{key}_clv{k}", "titanium", "act_body", chamfer=0.006)
    if lod == 0:
        # servo-valve block and hydraulic hoses
        geom.beam(m, top + u * 0.12, top + u * 0.24, 0.09, 0.08, f"{key}_sv", "paint_grey", "act_body", chamfer=0.008)


def engine_core(m, lod, s=1.0, chamber_r=0.19, inj_z=-0.44, throat_z=-1.0, throat_r=0.122):
    """Gimbal mount, injector head, turbopump, gas generator, feed/discharge lines, actuators.
    s scales the turbomachinery; chamber/throat set by the caller's profile."""
    sl = _seg(lod, 48)
    # gimbal: interface plate, gimbal block, thrust cone to the injector
    lathe(m, fillet([(0.0, -0.045), (0.22, -0.045), (0.22, 0.0), (0.0, 0.0)], [0, 0.008, 0.008, 0], (2, 1, 0)[lod]),
          sl, "mplate", "titanium", "mount", closed=False)
    box(m, (0.17, 0.17, 0.13), "gblk", "titanium", "mount", M=geom.mat_t(0, 0, -0.11), chamfer=0.012)
    if lod < 2:
        for k in range(4):  # gimbal trunnion caps
            a = k * math.pi / 2
            M = geom.chain(geom.mat_t(0.095 * math.cos(a), 0.095 * math.sin(a), -0.11), geom.mat_rz(a), geom.mat_ry(math.pi / 2))
            lathe(m, [(0.0, -0.02), (0.045, -0.02), (0.045, 0.02), (0.0, 0.02)], _seg(lod, 24), f"trun{k}",
                  "stainless", "mount", M=M)
    # thrust cone (struts read via normal map) from gimbal block to injector head
    lathe(m, fillet([(0.0, inj_z + 0.06), (0.25 * s + 0.02, inj_z + 0.06), (0.25 * s + 0.02, inj_z + 0.10), (0.11, -0.17),
                     (0.0, -0.17)], [0, 0, 0.01, 0.01, 0], (2, 1, 0)[lod]), _seg(lod, 64), "tcone", "titanium", "mount")
    # turbopump stack on +X (vertical axis)
    tx = 0.36 * s + (chamber_r - 0.19)
    tpz = -0.18 * s
    prof = [(0.0, tpz), (0.10 * s, tpz), (0.16 * s, tpz - 0.04 * s), (0.17 * s, tpz - 0.10 * s), (0.12 * s, tpz - 0.15 * s),
            (0.075 * s, tpz - 0.17 * s), (0.075 * s, tpz - 0.36 * s), (0.13 * s, tpz - 0.39 * s), (0.14 * s, tpz - 0.47 * s),
            (0.09 * s, tpz - 0.52 * s), (0.08 * s, tpz - 0.58 * s), (0.15 * s, tpz - 0.62 * s), (0.155 * s, tpz - 0.72 * s),
            (0.10 * s, tpz - 0.78 * s), (0.0, tpz - 0.78 * s)]
    prof = list(reversed(prof))  # bottom -> top, outside up
    rad = list(reversed([0, 0.01, 0.02, 0.02, 0, 0.008, 0.008, 0.01, 0.01, 0.02, 0.02, 0.01, 0.02, 0.01, 0]))
    lathe(m, fillet(prof, rad, (3, 2, 0)[lod]), _seg(lod, 48), "tp", "inconel", "tp", M=geom.mat_t(tx, 0, 0))
    # pump inlets/outlets (volute tongues) and turbine exhaust elbow
    lox_in = (tx, 0.0, tpz + 0.02)
    pipe(m, [(tx - 0.02, 0.0, 0.0), (tx, 0.0, tpz + 0.01)], 0.075 * s, "loxin", "stainless", "line", lod, caps=(True, True))
    # gas generator beside the turbine
    gg = (tx - 0.02, -0.21 * s, tpz - 0.62 * s)
    lathe(m, fillet([(0.0, -0.13 * s), (0.05 * s, -0.13 * s), (0.055 * s, 0.10 * s), (0.035 * s, 0.14 * s), (0.0, 0.14 * s)],
                    [0, 0.01, 0.01, 0.01, 0], (2, 1, 0)[lod]), _seg(lod, 24), "gg", "inconel", "gg", M=geom.mat_t(*gg))
    pipe(m, [(gg[0], gg[1], gg[2] + 0.13 * s), (gg[0], gg[1] + 0.06 * s, gg[2] + 0.22 * s), (tx, -0.10 * s, tpz - 0.47 * s)],
         0.025 * s, "gg_ox", "stainless", "line", lod, bend=0.04)
    pipe(m, [(gg[0], gg[1], gg[2] - 0.12 * s), (gg[0] + 0.02, -0.11 * s, tpz - 0.70 * s), (tx, -0.05, tpz - 0.70 * s)],
         0.03 * s, "gg_hot", "inconel", "duct", lod, bend=0.04)
    # LOX discharge -> main oxidiser valve -> injector dome
    mov = (0.12, 0.20 * s, inj_z + 0.16)
    pipe(m, [(tx, 0.14 * s, tpz - 0.08 * s), (tx - 0.08, 0.24 * s, inj_z + 0.20), (mov[0] + 0.06, mov[1], mov[2])], 0.052 * s,
         "loxd", "stainless", "line", lod, bend=0.07)
    box(m, (0.12, 0.13 * s, 0.13 * s), "mov", "paint_grey", "valve", M=geom.mat_t(*mov), chamfer=0.012)
    pipe(m, [(mov[0] - 0.05, mov[1], mov[2]), (0.05, 0.10, inj_z + 0.10)], 0.045 * s, "loxd2", "stainless", "line", lod,
         bend=0.05)
    # fuel inlet from the stage (-Y side) to the fuel pump, fuel discharge to the regen manifold
    pipe(m, [(0.16, -0.30 * s, 0.0), (0.18, -0.30 * s, -0.12), (tx - 0.02, -0.17 * s, tpz - 0.40 * s)], 0.058 * s,
         "fuelin", "stainless", "line", lod, bend=0.09, caps=(True, True))
    if lod < 2:
        for k in range(3):  # bellows flex joints on the inlet lines
            lathe(m, [(0.0, -0.015), (0.067 * s, -0.015), (0.067 * s, 0.015), (0.0, 0.015)], _seg(lod, 24),
                  f"bel{k}", "stainless", "band",
                  M=geom.chain(geom.mat_t(*((0.17, -0.30 * s, -0.05 - 0.03 * k) if k < 2 else (tx - 0.015, 0.0, -0.06))),
                               geom.mat_align_z((0, 0, 1))))
    # actuators: stage-side lugs at the interface plane, engine-side on the chamber collar
    collar_z = inj_z - 0.22
    lathe(m, fillet([(chamber_r - 0.01, collar_z - 0.04), (chamber_r + 0.035, collar_z - 0.04),
                     (chamber_r + 0.035, collar_z + 0.04), (chamber_r - 0.01, collar_z + 0.04)], [0, 0.01, 0.01, 0],
                    (2, 1, 0)[lod]), _seg(lod, 64), "collar", "titanium", "collar", closed=True)
    for k, a in enumerate((math.pi, -math.pi / 2)):
        c, sn = math.cos(a), math.sin(a)
        top = (0.50 * c * s + 0.0, 0.50 * sn * s, -0.04)
        bot = ((chamber_r + 0.06) * c, (chamber_r + 0.06) * sn, collar_z)
        actuator(m, top, bot, f"act{k}", lod)
    if lod == 0:  # instrumentation harness
        for k, a in enumerate((0.6, 2.4, -2.2)):
            c, sn = math.cos(a), math.sin(a)
            pipe(m, [(0.20 * c, 0.20 * sn, -0.05), (0.26 * c, 0.26 * sn, inj_z + 0.05), ((chamber_r + 0.02) * c,
                 (chamber_r + 0.02) * sn, inj_z - 0.12)], 0.009, f"harn{k}", "paint_black", "harness", lod, bend=0.05)
    return tx, tpz


# ----------------------------------------------------------------------------------------------- booster
def booster_geo(lod):
    m = Mesh("eng")
    zt, ze, rt, re_ = F.BOOSTER_THROAT_Z, -F.BOOSTER_LEN, 0.122, F.BOOSTER_EXIT_R
    rc, inj = 0.19, -0.44
    nb = (14, 8, 5)[lod]
    bz = np.linspace(zt, ze, nb + 1)
    wall = 0.014
    # body profile (closed by poles): injector face -> chamber inside -> bell inside -> lip -> bell outside -> up
    inner = [(0.0, inj), (rc - 0.02, inj), (rc - 0.02, -0.78), (rt, zt)] + \
            [(float(bell_r(z, zt, ze, rt, re_)) - wall * 0.3, float(z)) for z in bz[1:]]
    lip = [(re_ + 0.006, ze), (re_ + 0.012, ze + 0.02)]
    outer = [(float(bell_r(z, zt, ze, rt, re_)) + wall, float(z)) for z in bz[::-1][1:-1]] + \
            [(rt + 0.03, zt), (rc, -0.80), (rc, inj + 0.02), (0.20, inj + 0.06), (0.0, inj + 0.06)]
    prof = inner + lip + outer
    rad = [0, 0.006, 0.05, 0.08] + [0] * nb + [0.004, 0.004] + [0] * (nb - 1) + [0.08, 0.05, 0.02, 0.01, 0]
    lathe(m, fillet(prof, rad, (3, 2, 1)[lod]), (96, 48, 24)[lod], "body", "steel_nozzle", "body", slot=1,
          max_w=1.6)
    # bell stiffener bands + exit manifold ring
    for k, zb in enumerate((-1.55, -2.15, -2.62)):
        rb = float(bell_r(zb, zt, ze, rt, re_)) + wall
        hb = 0.03 if k < 2 else 0.045
        lathe(m, [(rb - 0.004, zb - hb), (rb + 0.014, zb - hb + 0.006), (rb + 0.014, zb + hb - 0.006), (rb - 0.004, zb + hb)],
              (96, 48, 24)[lod], f"band{k}", "inconel", "band", closed=True, max_w=1.6)
    # regen fuel inlet manifold (torus) at the bell
    zm = -1.15
    rm = float(bell_r(zm, zt, ze, rt, re_)) + wall + 0.035
    tor = [(rm + 0.035 * math.cos(t), zm + 0.035 * math.sin(t)) for t in np.linspace(-math.pi / 2, 1.5 * math.pi, (16, 10, 6)[lod], endpoint=False)]
    lathe(m, tor, (64, 32, 16)[lod], "manifold", "inconel", "manifold", closed=True, max_w=1.6)
    tx, tpz = engine_core(m, lod)
    # fuel pump discharge -> regen manifold
    pipe(m, [(tx - 0.03, -0.13, tpz - 0.47), (0.30, -0.30, -0.72), (0.12, -0.30, -1.08), (0.05, -rm, zm)], 0.05,
         "fueld", "stainless", "line", lod, bend=0.1)
    # turbine exhaust duct down the +X side, clear of the bell, exiting at the nozzle exit plane
    path = [(tx, 0.0, tpz - 0.78), (tx + 0.03, 0.0, -1.10)]
    for z in (-1.5, -2.0, -2.4, -2.74):
        path.append((float(bell_r(z, zt, ze, rt, re_)) + wall + 0.105, 0.0, z))
    pipe(m, path, 0.075, "ggx", "inconel", "duct", lod, bend=0.15, caps=(True, True))
    if lod < 2:
        for k, z in enumerate((-1.62, -2.3)):  # duct standoff brackets to the bell bands
            rb = float(bell_r(z, zt, ze, rt, re_)) + wall
            geom.beam(m, (rb + 0.005, 0, z), (rb + 0.06, 0, z), 0.04, 0.03, f"dbr{k}", "inconel", "duct", chamfer=0.004)
    g = Geo(root=m)
    g.nodes = [{"name": "node_stack_top", "pos": (0, 0, 0), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 1.25,
                "note": "gimbal interface; attaches to node_engine_<n>"}]
    g.markers = [{"name": "fx_thrust_0", "pos": (0, 0, ze), "axis_z": (0, 0, 1), "exhaust": [0, 0, -1],
                  "note": "nozzle exit centre; exhaust along -Z"}]
    return g


def nozzle_heat(s, zt, ze, rt, re_, inner, outer, k=1.7):
    """Heat tint on regeneratively cooled metal: straw/blue near the throat, darker downstream."""
    t = np.clip((zt - s.z) / (zt - ze), 0, 1)
    tint1 = np.array(s2l((0.75, 0.62, 0.42)), np.float32)
    tint2 = np.array(s2l((0.32, 0.30, 0.38)), np.float32)
    w1 = np.where(outer, np.exp(-((t - 0.05) / 0.12) ** 2) * 0.5, 0)
    w2 = np.where(outer, np.exp(-((t - 0.22) / 0.15) ** 2) * 0.35, 0)
    s.base = s.base * (1 - w1[:, None]) + (s.base * tint1) * w1[:, None]
    s.base = s.base * (1 - w2[:, None]) + (s.base * tint2) * w2[:, None]


def core_surface(s, tx, tpz, sc):
    """Shared engine-core surfacing: turbopump housings, flange bolts, lines, labels, mount."""
    tp = s.t("tp")
    lx, ly = s.x - tx, s.y
    rl = np.hypot(lx, ly)
    ang = np.arctan2(ly, lx)
    side = np.abs(s.N[:, 2]) < 0.35
    # housings: LOX pump volute satin aluminium, shaft/bearing housing inconel, turbine heat-tinted
    restyle(s, tp & (s.z > tpz - 0.17 * sc), "al_li")
    s.rough = np.where(tp & (s.z > tpz - 0.17 * sc), s.rough + 0.12, s.rough)
    turbine = tp & (s.z < tpz - 0.58 * sc)
    s.tint(0.55 * np.clip((tpz - 0.58 * sc - s.z) / (0.2 * sc), 0, 1), turbine, s2l((0.50, 0.38, 0.27)))
    for k in (0.07, 0.43, 0.67):
        zf = tpz - k * sc
        d = np.hypot(s.z - zf, periodic(ang * rl, 0.034 * sc))
        s.dots(d, 0.0065 * sc, 0.002, tp & side & (np.abs(s.z - zf) < 0.02))
        s.groove(np.abs(s.z - zf - 0.016 * sc), 0.003, 0.0008, tp & side & (np.abs(s.z - zf - 0.016 * sc) < 0.01))
    s.text(ang * rl, s.z - (tpz - 0.27 * sc), "TP-2", 0.026 * sc, tp & (lx > 0.04), BLACK)
    # mount structure: dark anodised titanium with machined bolt circle
    mt = s.t("mount")
    restyle(s, mt & ~(s.z > -0.05), "paint_dark")
    s.metal = np.where(mt, np.maximum(s.metal, 0.6), s.metal)
    bc = np.hypot(np.abs(s.r - 0.19), periodic(s.th * 0.19, 0.045))
    s.dots(bc, 0.009, 0.003, mt & (s.N[:, 2] > 0.9))
    # LOX lines in crinkled silver insulation foil, fuel lines bare stainless with orbital welds
    line = s.t("line")
    lox = line & (s.y > 0.05)
    restyle(s, lox, "mli_silver")
    s.height += np.where(lox, 0.0025 * (s.noise(18.0, 2, 77) - 0.5), 0).astype(np.float32)
    s.groove(periodic(s.z, 0.35), 0.004, 0.0008, line & ~lox)
    vv = s.t("valve")
    s.text(-s.x + 0.12, s.z - (-0.44 + 0.16), "MOV", 0.028, vv & (s.N[:, 1] > 0.7), BLACK)
    ab = s.t("act_body")
    s.groove(np.abs(np.abs(s.z + 0.2) - 0.1), 0.003, 0.0006, ab)
    for tg in ("band", "manifold", "collar"):
        sel = s.t(tg)
        s.rough = np.where(sel, s.rough + 0.06 * (s.noise(4.0, 2, 3) - 0.5), s.rough)


def booster_surface(s):
    zt, ze, rt, re_ = F.BOOSTER_THROAT_Z, -F.BOOSTER_LEN, 0.122, F.BOOSTER_EXIT_R
    body = s.t("body")
    nr = (s.N[:, 0] * s.x + s.N[:, 1] * s.y) / np.maximum(s.r, 1e-6)
    inner = body & ((nr < -0.15) | ((s.N[:, 2] < -0.9) & (s.z > -0.5)))
    outer = body & ~inner
    bell_out = outer & (s.z < zt + 0.02)
    chamber_out = outer & (s.z >= zt + 0.02)
    restyle(s, chamber_out, "inconel")
    # regen tube wall: ~ 200 axial tubes, visible as fine ridges on the bell outside
    n_tubes = 216
    ang = s.th * n_tubes / (2 * math.pi)
    d = np.abs((ang + 0.5) % 1.0 - 0.5) * (2 * math.pi * np.maximum(s.r, 0.1) / n_tubes)
    pitch = 2 * math.pi * np.maximum(s.r, 0.1) / n_tubes
    s.height += np.where(bell_out, 0.0012 * np.cos(math.pi * d / pitch) ** 2, 0).astype(np.float32)
    s.cavity *= np.where(bell_out, 1 - 0.18 * (d / (pitch / 2)) ** 4, 1).astype(np.float32)
    nozzle_heat(s, zt, ze, rt, re_, inner, bell_out)
    # brazed hat-band joints and the exit lip
    for zb in (-1.55, -2.15, -2.62):
        s.groove(np.abs(np.abs(s.z - zb) - 0.034), 0.004, 0.0008, bell_out & (np.abs(s.z - zb) < 0.05))
    # inside: soot from the combustion products (CH4: thin, grey-brown), copper injector face
    t = np.clip((zt - s.z) / (zt - ze), 0, 1)
    soot(s, inner, 0.55 + 0.35 * (1 - t))
    inj_face = body & (s.N[:, 2] < -0.9) & (s.z > -0.5) & (s.r < 0.17)
    restyle(s, inj_face, "copper_chamber")
    holes = np.hypot(periodic(s.x, 0.018), periodic(s.y, 0.018))
    s.groove(holes, 0.006, 0.002, inj_face, darken=0.6)
    soot(s, inj_face, 0.35)
    # exterior soot only right at the exit lip (recirculation)
    soot(s, bell_out, np.clip((s.z - (ze + 0.10)) / -0.10, 0, 1) * 0.6)
    core_surface(s, 0.36, -0.18, 1.0)
    duct = s.t("duct")
    s.tint(np.clip((-1.2 - s.z) / 1.4, 0, 1) * 0.6, duct, s2l((0.42, 0.33, 0.28)))
    soot(s, duct, np.clip((s.z - (ze + 0.25)) / -0.25, 0, 1) * 0.9)
    # emission mask (driven from code): throat and inner bell glow, falling off downstream
    hot = inner & (s.z < -0.5)
    e = np.where(hot, 0.25 + 0.75 * np.exp(-((s.z - zt) / 0.6) ** 2), 0)
    e = np.where(bell_out, 0.30 * np.exp(-((s.z - zt) / 0.35) ** 2), e)
    col = np.array([1.0, 0.42, 0.12], np.float32)
    s.emis = (e[:, None] * col[None, :]).astype(np.float32)


register(PartSpec(
    id="engine_booster", category="engine", budget_class="engine", out_dir="Parts", tex=2048,
    build=booster_geo, surface=booster_surface, tags=TAGS, slots=["main", "hot"], emissive=True,
    description="Sea-level booster engine, ~850 kN class, gas-generator cycle look: copper-lined chamber, "
                "regeneratively cooled tube-wall bell (exit 0.92 m), turbopump and gas generator on +X, "
                "turbine exhaust duct to the exit plane, two hydraulic gimbal actuators (-X, -Y).",
    stack_role="engine", seed=21,
    mass_override={"value_kg": 470.0, "method": "thrust-to-weight estimate: 850 kN / (9.81 x 185) for a "
                   "gas-generator CH4/LOX engine of this class"},
    shell={"steel_nozzle": (0.004, 8200.0), "inconel": (0.006, 8200.0), "titanium": (0.008, 4500.0),
           "stainless": (0.002, 8000.0), "paint_grey": (0.004, 7800.0)},
    preview={"az": 40.0, "el": 10.0, "detail": ((0.25, 0.0, -0.55), 70.0, 12.0, 1.6), "emissive": 0.0}))


# ----------------------------------------------------------------------------------------------- vacuum
VAC_THROAT_Z, VAC_JOINT_Z = -0.92, -1.55
VAC_RT, VAC_RJ = 0.105, 0.50


def vacuum_geo(lod):
    m = Mesh("vac")
    zt, zj, ze = VAC_THROAT_Z, VAC_JOINT_Z, -F.VAC_LEN
    rt, rj, re_ = VAC_RT, VAC_RJ, F.VAC_EXIT_R
    rc, inj = 0.17, -0.42
    nb = (8, 5, 3)[lod]
    wall = 0.012
    bz = np.linspace(zt, zj, nb + 1)
    rr = lambda z: float(bell_r(z, zt, zj, rt, rj, k=1.5))
    inner = [(0.0, inj), (rc - 0.02, inj), (rc - 0.02, -0.72), (rt, zt)] + [(rr(z) - 0.004, float(z)) for z in bz[1:]]
    outer = [(rr(z) + wall, float(z)) for z in bz[::-1][:-1]] + \
            [(rt + 0.03, zt), (rc, -0.74), (rc, inj + 0.02), (0.18, inj + 0.06), (0.0, inj + 0.06)]
    # regen section ends in a flange at the joint
    flange = [(rj + 0.004, zj), (rj + 0.05, zj), (rj + 0.05, zj + 0.035), (rr(zj + 0.04) + wall, zj + 0.04)]
    prof = inner[:-1] + [(rj - 0.004, zj)] + flange + outer[1:]
    rad = [0.0] * len(prof)
    rad[1], rad[2], rad[3] = 0.006, 0.05, 0.07
    rad[-5:] = [0.07, 0.05, 0.02, 0.01, 0]
    lathe(m, fillet(prof, rad, (3, 2, 1)[lod]), (96, 48, 24)[lod], "body", "steel_nozzle", "body", slot=1, max_w=1.6)
    # radiatively cooled extension: thin shell from the joint flange to the exit, stiffener rings
    ne = (16, 9, 5)[lod]
    ez = np.linspace(zj - 0.035, ze, ne + 1)
    er = lambda z: float(rj + (re_ - rj) * (1 - (1 - (zj - z) / (zj - ze)) ** 1.35))
    t_ext = 0.008
    e_in = [(er(z), float(z)) for z in ez]
    e_out = [(er(z) + t_ext, float(z)) for z in ez[::-1]]
    eprof = [(rj + 0.05, zj - 0.001), (rj - 0.002, zj - 0.001)] + e_in[1:] + [(re_ + t_ext + 0.012, ze), (re_ + t_ext + 0.012, ze + 0.03)] + e_out[1:-1] + [(rj + 0.05, zj - 0.035)]
    lathe(m, eprof, (128, 64, 24)[lod], "ext", "niobium", "ext", slot=1, closed=True, max_w=1.2)
    for k, zr in enumerate((-2.3, -3.1, -3.8) if lod < 2 else ()):
        rb = er(zr) + t_ext
        lathe(m, [(rb - 0.003, zr - 0.02), (rb + 0.012, zr - 0.014), (rb + 0.012, zr + 0.014), (rb - 0.003, zr + 0.02)],
              (128, 64, 32)[lod], f"ring{k}", "niobium", "band", closed=True, max_w=1.2)
    # turbine exhaust manifold torus feeding the extension (film cooling)
    zm = zj - 0.10
    rm = er(zm) + t_ext + 0.06
    tor = [(rm + 0.05 * math.cos(t), zm + 0.05 * math.sin(t)) for t in np.linspace(-math.pi / 2, 1.5 * math.pi, (16, 10, 6)[lod], endpoint=False)]
    lathe(m, tor, (64, 32, 16)[lod], "manifold", "inconel", "manifold", closed=True, max_w=1.6)
    tx, tpz = engine_core(m, lod, s=0.85, chamber_r=rc, inj_z=inj, throat_z=zt, throat_r=rt)
    pipe(m, [(tx - 0.03, -0.11, tpz - 0.40), (0.26, -0.28, -0.68), (0.12, -0.26, -1.05), (0.03, -(rr(-1.25) + wall + 0.04), -1.25)],
         0.045, "fueld", "stainless", "line", lod, bend=0.1)
    pipe(m, [(tx, 0.0, tpz - 0.66), (tx + 0.04, 0.0, -1.0), (rm, 0.0, zm + 0.04)], 0.06, "ggx", "inconel", "duct", lod,
         bend=0.12, caps=(True, True))
    g = Geo(root=m)
    g.nodes = [{"name": "node_stack_top", "pos": (0, 0, 0), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 1.25,
                "note": "gimbal interface; attaches to node_engine_0 of tank_3m7_l6_upper"}]
    g.markers = [{"name": "fx_thrust_0", "pos": (0, 0, ze), "axis_z": (0, 0, 1), "exhaust": [0, 0, -1],
                  "note": "nozzle extension exit centre; exhaust along -Z"}]
    return g


def vacuum_surface(s):
    zt, zj, ze = VAC_THROAT_Z, VAC_JOINT_Z, -F.VAC_LEN
    body, ext = s.t("body"), s.t("ext")
    nr = (s.N[:, 0] * s.x + s.N[:, 1] * s.y) / np.maximum(s.r, 1e-6)
    inner = (body | ext) & ((nr < -0.15) | ((s.N[:, 2] < -0.9) & (s.z > -0.5)))
    outer_b = body & ~inner
    restyle(s, outer_b & (s.z > zt), "inconel")
    n_tubes = 180
    ang = s.th * n_tubes / (2 * math.pi)
    pitch = 2 * math.pi * np.maximum(s.r, 0.1) / n_tubes
    d = np.abs((ang + 0.5) % 1.0 - 0.5) * pitch
    regen = outer_b & (s.z < zt + 0.02) & (s.z > zj + 0.05)
    s.height += np.where(regen, 0.001 * np.cos(math.pi * d / pitch) ** 2, 0).astype(np.float32)
    nozzle_heat(s, zt, zj, VAC_RT, VAC_RJ, inner, regen)
    # niobium extension: silicide coating, matte charcoal with a faint violet temper and seam lines
    ext_out = ext & ~inner
    t = np.clip((zj - s.z) / (zj - ze), 0, 1)
    s.tint(0.35 * (1 - t) * (1 - t), ext_out, s2l((0.62, 0.55, 0.70)))
    s.rough = np.where(ext, s.rough + 0.08 * (s.noise((3.0, 3.0, 0.8), 3, 5) - 0.5), s.rough)
    for k in range(6):  # gore seam welds of the rolled extension
        dd = np.abs(s.arc(1.0, k * math.pi / 3 + 0.2)) * s.r
        s.bead(dd, 0.008, 0.0008, ext_out & (dd < 0.02))
    flange = (body | ext) & (np.abs(s.z - zj) < 0.05) & (s.r > VAC_RJ)
    s.dots(np.hypot(np.abs(s.z - zj + 0.017) * (s.N[:, 2] ** 2 < 0.5), periodic(s.arc(VAC_RJ + 0.03), 0.045)), 0.006,
           0.002, flange & (np.abs(s.N[:, 2]) < 0.5))
    soot(s, inner & (s.z > zj), 0.7)
    s.tint(np.where(ext & inner, 0.5, 0), ext & inner, s2l((0.25, 0.24, 0.25)))
    inj_face = body & (s.N[:, 2] < -0.9) & (s.z > -0.5) & (s.r < 0.15)
    restyle(s, inj_face, "copper_chamber")
    s.groove(np.hypot(periodic(s.x, 0.016), periodic(s.y, 0.016)), 0.005, 0.002, inj_face, darken=0.6)
    core_surface(s, 0.85 * 0.36 + (0.17 - 0.19), -0.18 * 0.85, 0.85)
    duct = s.t("duct", "manifold")
    s.tint(0.4, duct, s2l((0.55, 0.45, 0.36)))
    # emission: radiatively cooled extension glows hottest near the joint (to code-driven intensity)
    e = np.where(ext, 0.25 + 0.75 * (1 - t) ** 1.6, 0.0)
    e = np.where(inner & body & (s.z < -0.5), 0.6 + 0.4 * np.exp(-((s.z - zt) / 0.4) ** 2), e)
    col = np.array([1.0, 0.38, 0.10], np.float32)
    s.emis = (e[:, None] * col[None, :]).astype(np.float32)


register(PartSpec(
    id="engine_vacuum", category="engine", budget_class="engine", out_dir="Parts", tex=4096,
    build=vacuum_geo, surface=vacuum_surface, tags=TAGS, slots=["main", "hot"], emissive=True,
    description="Upper-stage vacuum engine: regeneratively cooled chamber and throat section to a bolted joint, "
                "radiatively cooled niobium nozzle extension (exit 2.6 m, 4.2 m overall), turbine exhaust "
                "manifold feeding the extension. Fits inside interstage_3m7 below tank_3m7_l6_upper.",
    stack_role="engine", seed=22,
    mass_override={"value_kg": 520.0, "method": "thrust-to-weight estimate for a ~950 kN vacuum engine with a "
                   "large niobium extension (T/W ~ 185 core + 0.6 t-class extension trimmed)"},
    shell={"steel_nozzle": (0.004, 8200.0), "niobium": (0.0012, 8600.0), "inconel": (0.006, 8200.0),
           "titanium": (0.008, 4500.0), "stainless": (0.002, 8000.0), "paint_grey": (0.004, 7800.0)},
    preview={"az": 35.0, "el": 10.0, "detail": ((0.3, 0.0, -0.9), 60.0, 12.0, 2.2)}))
