"""Lunar spacecraft (hero parts): capsule_2m5, heatshield_2m5, service_3m7, lander_descent_3m7, engine_lander,
leg_lander, solar_wing, antenna_hga, rcs_quad.

Stack (bottom up): lander_descent_3m7 (engine_lander below, 4 x leg_lander on the diagonal corners) ->
service_3m7 (engine_lander recessed into the lander's well; solar_wing x2, antenna_hga, rcs_quad x4 radial) ->
heatshield_2m5 -> capsule_2m5. Radial parts: origin = host contact point, the part extends along +X, +Z = host up;
their node_attach points back into the host (-X).
"""
import math
import numpy as np

from spatium_art import geom
from spatium_art.geom import Mesh, lathe, prism, box, beam, tube, fillet, fillet3d, circle2d
from spatium_art.surface import s2l, PALETTE, vnoise
from . import PartSpec, Geo, register, family as F
from .common import (BLACK, periodic, restyle, rivet_ring, rivet_columns, hatch, triangle_mark, streaks, soot, mli)
from .engines import pipe, actuator, bell_r, nozzle_heat, core_surface, engine_core

TAGS = ["shell", "cover", "pod", "nozzle", "hatch", "umb", "dish", "rim", "carrier", "radiator", "pad", "bay", "body",
        "corner", "tank", "deck", "ring", "fitting", "radar", "strut", "piston", "foot", "brace", "panel", "boom",
        "yoke", "feed", "housing", "band", "tp", "gg", "duct", "line", "act_body", "act_rod", "mount", "collar",
        "harness", "valve", "ext", "manifold", "hinge", "probe"]
WHITE = PALETTE["paint_white"][0]
GLASS = tuple(s2l((0.035, 0.04, 0.05)))


def rz_node(name, r, ang, z, diameter, kind="radial", note=None):
    d = {"name": name, "pos": (r * math.cos(ang), r * math.sin(ang), z), "axis_z": (math.cos(ang), math.sin(ang), 0.0),
         "kind": kind, "diameter": diameter}
    if note:
        d["note"] = note
    return d


def small_bell(m, key, base, direction, length, r_exit, r_throat, lod, mat="niobium", slot=0):
    """Small RCS / thruster bell pointing along `direction` from `base` (closed thin shell)."""
    prof = [(0.0, 0.0), (r_throat * 1.6, 0.0), (r_throat, -length * 0.25), (r_exit, -length), (r_exit - 0.004, -length),
            (r_throat - 0.004, -length * 0.25 - 0.004), (0.0, -length * 0.25 - 0.004)]
    prof = list(reversed(prof))
    M = geom.chain(geom.mat_t(*base), geom.mat_align_z(-np.asarray(direction, float)))
    lathe(m, prof, (16, 10, 4)[lod], key, mat, "nozzle", M=M, slot=slot, density=0.6)


# ----------------------------------------------------------------------------------------------- capsule_2m5
CAP_R = 1.25
CAP_TOP_R = 0.625
# Windows (two forward, one in the hatch): (centre angle from +X, centre z, frame width along the wall, frame height).
# The interior (cockpit.py) cuts its openings on these: one home for where the windows are.
# The two forward (rendezvous) windows sit either side of the hatch, ahead of each couch, clear of the RCS pods at 45 / 135 deg;
# the commander's (110 deg) fills the upper third of the cockpit's default view.
CAPSULE_WINDOWS = ((math.radians(70), 1.44, 0.44, 0.40), (math.radians(110), 1.44, 0.44, 0.40),
                   (math.radians(90), 1.05, 0.18, 0.18))


def capsule_profile(lod):
    H = F.CAPSULE_H
    pts = [(0.0, 0.0), (CAP_R, 0.0), (CAP_R, 0.05), (CAP_R - 0.01, 0.14), (0.70, 1.72), (0.66, 1.78),
           (CAP_TOP_R, 1.80), (CAP_TOP_R, 2.20), (CAP_TOP_R + 0.012, 2.22), (CAP_TOP_R + 0.012, 2.26),
           (CAP_TOP_R, 2.28), (CAP_TOP_R, H), (0.0, H)]
    rad = [0, 0.006, 0.03, 0.05, 0.08, 0.03, 0, 0, 0, 0, 0, 0.008, 0]
    return fillet(pts, rad, (3, 2, 1)[lod])


def capsule_geo(lod):
    m = Mesh("capsule")
    lathe(m, capsule_profile(lod), (128, 64, 32)[lod], "shell", "paint_white", "shell", max_w=2.4)
    # RCS pods: four pods at 45 + k*90 deg on the conical wall, three thrusters each (pitch/yaw up, roll +/-)
    markers = []
    n = 0
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        zc = 1.25
        rc = 1.25 - (1.25 - 0.70) * (zc - 0.14) / (1.72 - 0.14)
        c, s_ = math.cos(a), math.sin(a)
        out = np.array([c, s_, 0.0])
        tang = np.array([-s_, c, 0.0])
        M = geom.chain(geom.mat_t(rc * c, rc * s_, zc), geom.mat_rz(a), geom.mat_ry(math.radians(-20)))
        box(m, (0.10, 0.30, 0.26), f"pod{k}", "paint_grey", "pod", M=M, chamfer=0.02, density=0.8)
        base = np.array([rc * c, rc * s_, zc]) + out * 0.03
        for j, (dvec, nm) in enumerate(((np.array([0, 0, 1.0]), "up"), (tang, "cw"), (-tang, "ccw"))):
            reach = 0.10 if nm == "up" else 0.13   # throat sits inside the pod, bell exits through its face
            p0 = base + dvec * reach
            small_bell(m, f"rcs{k}{nm}", p0, dvec, 0.07, 0.028, 0.012, lod)
            ex = p0 + dvec * 0.07
            markers.append({"name": f"fx_rcs_{n}", "pos": tuple(ex), "axis_z": tuple(-dvec), "exhaust": list(map(float, dvec)),
                            "thrust_n": 220.0})
            n += 1
    # hatch on +Y: hinges and handle; umbilical connector at the base on -Y
    ah = math.pi / 2
    zc = 0.85
    rc = 1.25 - (1.25 - 0.70) * (zc - 0.14) / (1.72 - 0.14)
    for j, dz in enumerate((-0.32, 0.32)):
        M = geom.chain(geom.mat_rz(ah), geom.mat_t(rc - 0.015, 0.36, zc + dz), geom.mat_ry(math.radians(-20)))
        box(m, (0.06, 0.08, 0.14), f"hinge{j}", "titanium", "hinge", M=M, chamfer=0.01, density=0.8)
    if lod < 2:
        p0 = np.array([-0.18, rc + 0.04, zc - 0.05])
        tube(m, [p0, p0 + (0, 0.05, 0), p0 + (0.36, 0.05, 0), p0 + (0.36, 0.0, 0)], 0.012, (8, 6)[lod], "handle",
             "stainless", "hinge", density=0.8)
    M = geom.chain(geom.mat_rz(-math.pi / 2), geom.mat_t(1.24 - 0.04, 0, 0.22), geom.mat_ry(math.radians(-20)))
    box(m, (0.08, 0.34, 0.20), "umb", "paint_grey", "umb", M=M, chamfer=0.015)
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 2.5,
         "note": "heat shield interface (heatshield_2m5 node_stack_top)"},
        {"name": "node_stack_top", "pos": (0, 0, F.CAPSULE_H), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 1.25,
         "note": "reserved for an escape tower; the apex ring is 1.25 m (a 2.5 m plane does not exist at the nose)"},
    ]
    return Geo(root=m, nodes=nodes, markers=markers)


def capsule_surface(s):
    sh = s.t("shell")
    z, H = s.z, F.CAPSULE_H
    cone = sh & (z > 0.10) & (z < 1.76) & (np.abs(s.N[:, 2]) < 0.9)
    bottom = sh & (s.N[:, 2] < -0.9)
    chute = sh & (z >= 1.79)
    restyle(s, bottom, "titanium")
    # backshell thermal panels (light grey-white tiles): meridional / ring layout, dark gap filler, bolt heads
    a = s.arc(1.0, math.pi / 2) * np.maximum(s.r, 0.3)
    nring = np.floor((z - 0.14) / 0.205)
    off = (nring % 2) * 0.5
    ang = s.th / (2 * math.pi) * 28 + off
    seam_m = np.abs((ang + 0.5) % 1.0 - 0.5) * 2 * math.pi * s.r / 28
    seam_r = periodic(z - 0.14, 0.205)
    tile = cone & (np.minimum(seam_m, seam_r) < 0.006)
    s.groove(np.minimum(seam_m, seam_r), 0.006, 0.0012, cone, darken=0.5)
    s.tint(np.where(tile, 0.22, 0), cone, s2l((0.5, 0.5, 0.5)))
    rng = np.random.default_rng(5)
    tid = (np.floor(ang) % 28).astype(int) + 28 * nring.astype(int).clip(0, 20)
    jit = rng.uniform(-0.02, 0.02, 28 * 21)
    s.base[cone] *= (1 + jit[tid[cone].clip(0, 28 * 21 - 1)])[:, None]
    s.rough = np.where(cone, s.rough + 0.12, s.rough)
    # windows (two forward, one in the hatch): dark glass, raised frames, fastener rings
    for wa, wz, ww, wh in CAPSULE_WINDOWS:
        u = s.arc(1.0, wa) * np.maximum(s.r, 0.3)
        v = (z - wz)
        q = np.maximum(np.abs(u) / (ww / 2), np.abs(v) / (wh / 2))
        glass = cone & (q < 0.82)
        s.paint(glass.astype(np.float32), cone, GLASS, 0.04, 0.0)
        frame = cone & (q >= 0.82) & (q < 1.0)
        s.paint(frame.astype(np.float32), cone, PALETTE["titanium"][0], 0.35, 1.0)
        s.height += np.where(frame, 0.004, 0).astype(np.float32)
        s.groove(np.abs(q - 1.0) * ww / 2, 0.004, 0.0015, cone & (np.abs(q - 1.0) < 0.1), darken=0.6)
        s.dots(np.hypot(np.abs(q - 0.91) * ww / 2, periodic(u + v, 0.03)), 0.003, 0.0008, frame)
    # hatch outline on +Y
    u = s.arc(1.0, math.pi / 2) * np.maximum(s.r, 0.3)
    hatch(s, cone, u, z - 0.85, 0.74, 0.80, corner=0.08, fastener_pitch=0.07)
    s.text(u, z - 0.36, "HATCH - RESCUE RELEASE INSIDE", 0.03, cone, BLACK)
    triangle_mark(s, cone, u - 0.45, z - 0.70, 0.05, BLACK, down=False)
    # markings: crew-side stencil, quadrant numbers near the base, umbilical label
    for q_, lab in enumerate(("I", "II", "III", "IV")):
        th = -math.pi / 2 + q_ * math.pi / 2
        s.text(s.arc(1.0, th) * np.maximum(s.r, 0.3), z - 0.24, lab, 0.06, cone, BLACK)
    s.text(s.arc(1.0, -math.pi / 2) * np.maximum(s.r, 0.3), z - 1.0, "CREW MODULE 2", 0.07, cone, BLACK)
    rivet_ring(s, cone, 1.18, 0.16, 0.05, radius=0.006, height=0.0012)
    # parachute compartment: darker grey cover, two drogue mortar lids, three main bolts, warning stencil
    restyle(s, chute, "paint_grey")
    top = chute & (s.N[:, 2] > 0.9)
    for k, ang0 in enumerate((math.radians(30), math.radians(210))):
        cx, cy = 0.36 * math.cos(ang0), 0.36 * math.sin(ang0)
        d = np.hypot(s.x - cx, s.y - cy)
        s.groove(np.abs(d - 0.11), 0.006, 0.002, top & (d < 0.14), darken=0.5)
        s.paint((d < 0.105).astype(np.float32), top, PALETTE["paint_dark"][0], 0.5)
    for k in range(3):
        a0 = math.radians(90 + k * 120)
        d = np.hypot(s.x - 0.5 * math.cos(a0), s.y - 0.5 * math.sin(a0))
        s.dots(d, 0.022, 0.006, top)
    s.text(s.x, s.y + 0.0, "PARACHUTES", 0.05, top & (np.abs(s.y) < 0.2) & (s.x < 0.25), BLACK)
    s.groove(np.abs(z - 2.24), 0.006, 0.002, chute & (np.abs(z - 2.24) < 0.03), darken=0.5)
    rivet_ring(s, chute & (np.abs(s.N[:, 2]) < 0.5), CAP_TOP_R, 1.86, 0.045, radius=0.005)
    pod = s.t("pod")
    s.groove(periodic(s.z, 0.08), 0.004, 0.001, pod & (np.abs(s.N[:, 2]) < 0.5))
    nz = s.t("nozzle")
    soot(s, nz, 0.25)
    for k in range(4):  # faint RCS plume staining downstream of each pod (vacuum firings)
        a0 = math.pi / 4 + k * math.pi / 2
        u = s.arc(1.0, a0) * np.maximum(s.r, 0.3)
        st = np.clip(1 - np.abs(u) / 0.25, 0, 1) * np.clip((z - 1.35) / 0.3, 0, 1) * np.clip((1.75 - z) / 0.2, 0, 1)
        s.tint(0.25 * st, cone, s2l((0.72, 0.66, 0.55)))
    umb = s.t("umb")
    s.groove(np.hypot(s.x - 1.15, s.z - 0.22) * 0 + np.abs(periodic(s.x, 0.08)), 0.01, 0.003, umb & (s.N[:, 1] < -0.5))


register(PartSpec(
    id="capsule_2m5", category="command", budget_class="capsule", out_dir="Parts", tex=4096,
    build=capsule_geo, surface=capsule_surface, tags=TAGS,
    description="Two-crew capsule, 2.5 m base, 2.4 m tall: 20-degree conical backshell of light thermal tiles, two "
                "forward windows and a hatch window on +Y, hatch hinges and handle, four RCS pods with three thrusters "
                "each (fx_rcs_0..11, 220 N), parachute compartment with drogue mortar lids, umbilical on -Y. Interior "
                "not modelled (later batch).",
    shell={"paint_white": (0.03, 1800.0), "titanium": (0.006, 4500.0), "paint_grey": (0.01, 2700.0)},
    mass_override={"value_kg": 3250.0, "method": "catalogue value (spec 3.1 #22, incl. crew allowance)"},
    seed=101, preview={"az": 35.0, "el": 12.0, "detail": ((0.0, 0.9, 1.1), 15.0, 8.0, 2.4)}))


# ----------------------------------------------------------------------------------------------- heatshield_2m5
def heatshield_geo(lod):
    m = Mesh("shield")
    Rn = 3.0
    rr = CAP_R - 0.02
    n = (10, 6, 3)[lod]
    sag = Rn - math.sqrt(Rn * Rn - rr * rr)
    zap = -0.015 - sag
    pts = [(0.0, zap)]
    for k in range(1, n + 1):
        r = rr * k / n
        pts.append((r, zap + Rn - math.sqrt(Rn * Rn - r * r)))
    pts += [(CAP_R, -0.004), (CAP_R, F.SHIELD_TOP), (0.0, F.SHIELD_TOP)]
    rad = [0] * (n + 1) + [0.0, 0.006, 0]
    rad[n] = 0.02
    lathe(m, fillet(pts, rad, (2, 1, 0)[lod]), (128, 64, 32)[lod], "dish", "ablative_tan", "dish", max_w=2.6)
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 2.5,
         "note": "separation plane at the rim (service_3m7 top); the ablative dish protrudes 0.25 m below it, "
                 "nesting into the service stage's top recess"},
        {"name": "node_stack_top", "pos": (0, 0, F.SHIELD_TOP), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 2.5},
    ]
    return Geo(root=m, nodes=nodes)


def heatshield_surface(s):
    dish = s.t("dish")
    face = dish & (s.N[:, 2] < -0.3)
    side = dish & ~face & (np.abs(s.N[:, 2]) < 0.5)
    top = dish & (s.N[:, 2] > 0.9)
    restyle(s, side | top, "titanium")
    # ablator blocks (~0.3 m, alternating tan and charcoal-tan) with darker gap filler, faint honeycomb
    bx, by = s.x / 0.31, s.y / 0.31
    ix, iy = np.floor(bx), np.floor(by + 0.5 * (np.floor(bx) % 2))
    gap = np.minimum(np.abs((bx + 0.5) % 1 - 0.5), np.abs((by + 0.5 * (np.floor(bx) % 2) + 0.5) % 1 - 0.5)) * 0.31
    cid = (ix * 7 + iy * 13) % 5
    dark = np.isin(cid, (1, 3))
    s.paint(np.where(dark, 0.55, 0.0), face, s2l((0.30, 0.24, 0.17)), 0.85)
    s.base[face] *= (0.92 + 0.16 * s.noise(3.0, 3, 11)[face])[:, None]
    s.groove(gap, 0.01, 0.003, face, darken=0.6)
    s.tint(np.where(gap < 0.006, 0.5, 0), face, s2l((0.20, 0.17, 0.13)))
    hx = s.x / 0.012
    hy = s.y / 0.012
    hexd = np.minimum(np.minimum(np.abs((hx + 0.5) % 1 - 0.5), np.abs(((hx * 0.5 + hy * 0.866) + 0.5) % 1 - 0.5)),
                      np.abs(((hx * 0.5 - hy * 0.866) + 0.5) % 1 - 0.5))
    s.height += np.where(face, -0.0004 * (hexd < 0.08), 0).astype(np.float32)
    s.rough = np.where(face, 0.88, s.rough)
    # carrier structure: bolt ring at the rim, compression pads on the top face
    rivet_ring(s, side, CAP_R, 0.03, 0.045, radius=0.007, height=0.0012)
    for k in range(6):
        a0 = k * math.pi / 3 + 0.2
        d = np.hypot(s.x - 1.05 * math.cos(a0), s.y - 1.05 * math.sin(a0))
        s.dots(d, 0.05, 0.004, top)
    # entry emission mask (S6 T2): the face's glow follows its heating at trim. The stagnation point sits off-centre toward the
    # windward side (-Y); the heat flux is ~0.85 of the stagnation value across most of the face, peaks at the windward shoulder
    # (the toroidal corner's small radius: q ~ 1/sqrt(R)), and falls on the leeward side. In radiative equilibrium T ~ q^(1/4), and the
    # visible radiance of a ~2,800 K surface goes as ~T^10: the shoulder blazes, the centre is a duller orange, the lee darker still.
    # Streamwise streaks (char and ablated filler run out from the stagnation point) and the hotter gap filler break the disc up.
    # RGB carries the colour shift (the game multiplies it by the peak temperature's incandescent colour); 1 = the hottest texel.
    cx, cy = 0.0, -0.35
    d = np.hypot(s.x - cx, s.y - cy)
    rr = np.clip(s.r / CAP_R, 0.0, 1.0)
    windward = np.clip(-s.y / CAP_R, -1.0, 1.0)
    shoulder = np.clip((rr - 0.80) / 0.19, 0.0, 1.0) ** 2
    q = 0.84 + 0.16 * np.exp(-(d / 0.45) ** 2) + 0.50 * shoulder * (0.55 + 0.45 * windward) - 0.30 * np.clip((rr - 0.45) / 0.55, 0, 1) * (0.5 - 0.5 * windward)
    angle = np.arctan2(s.y - cy, s.x - cx)
    streak = 0.82 + 0.36 * vnoise(np.stack([np.cos(angle) * 6.0, np.sin(angle) * 6.0, d * 1.2], -1), 1.0, 7) * np.clip(d / 0.5, 0, 1)
    filler = np.where(gap < 0.006, 1.12, 1.0)
    q = np.clip(q * (0.97 + 0.06 * streak) * filler, 0.2, 2.0)
    t = q ** 0.25
    lum = t ** 10
    hot = np.clip((t - 0.86) / 0.22, 0.0, 1.0)[:, None]
    colour = np.array([1.0, 0.36, 0.10], np.float32)[None, :] * (1 - hot) + np.array([1.0, 0.62, 0.30], np.float32)[None, :] * hot
    e = lum * streak
    e = e / np.max(np.where(face, e, 0.0))
    s.emis = np.where(face[:, None], np.clip(e[:, None] * colour, 0.0, 1.0), 0.0).astype(np.float32)
    # The same streaks in the char a finished entry leaves: darker runs out from the stagnation point.
    s.tint(np.where(face, np.clip((1.05 - streak) * 1.5, 0, 0.35), 0), face, s2l((0.16, 0.13, 0.10)))


register(PartSpec(
    id="heatshield_2m5", category="heatshield", budget_class="capsule", out_dir="Parts", tex=4096,
    build=heatshield_geo, surface=heatshield_surface, tags=TAGS, emissive=True,
    description="Ablative heat shield, 2.5 m, nose radius 3.0 m, 0.31 m deep overall: ~0.3 m ablator blocks (tan / "
                "charcoal) with gap filler over a faint honeycomb, titanium carrier with bolt ring and compression "
                "pads. Emissive mask for entry glow, stagnation region offset by the trim angle.",
    shell={"ablative_tan": (0.06, 520.0), "titanium": (0.008, 4500.0)},
    mass_override={"value_kg": 570.0, "method": "catalogue value (spec 2.3: 400 kg structure + 170 kg ablator)"},
    seed=102, preview={"az": 35.0, "el": -20.0, "lift": 3.0, "detail": ((0.0, -0.6, -0.15), 20.0, -35.0, 1.6),
                       "emissive": 0.0}))


# ----------------------------------------------------------------------------------------------- service_3m7
SVC_CYL = 2.30
SVC_RAD_Z = (0.55, 2.05)


def service_nodes():
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 3.7,
         "note": "lander_descent_3m7 top (separation plane, the lander stays)"},
        {"name": "node_stack_top", "pos": (0, 0, F.SERVICE_H), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 2.5,
         "note": "heatshield_2m5 bottom (rim plane); the dish nests into the recess below it"},
        {"name": "node_engine_0", "pos": (0, 0, F.SERVICE_ENGINE_Z), "axis_z": (0, 0, -1), "kind": "engine",
         "diameter": 1.25, "note": "engine_lander, recessed: its bell reaches 1.0 m into the lander's top well"},
        rz_node("node_radial_0", F.R, 0.0, F.WING_NODE_Z, 0.5, note="solar_wing (+X)"),
        rz_node("node_radial_1", F.R, math.pi, F.WING_NODE_Z, 0.5, note="solar_wing (-X)"),
        rz_node("node_radial_2", F.R, -math.pi / 2, 1.95, 0.5, note="antenna_hga (-Y)"),
    ]
    for k in range(4):
        nodes.append(rz_node(f"node_radial_{3 + k}", F.R, math.pi / 8 + k * math.pi / 2, 2.10, 0.5,
                             note="rcs_quad (22.5 + k*90 deg: clear of the stowed leg footpads at 45 + k*90)"))
    nodes.append(rz_node("node_radial_7", F.R, math.pi / 2, 0.75, 0.5, note="spare (+Y)"))
    return nodes


def service_geo(lod):
    m = Mesh("service")
    H = F.SERVICE_H
    Rn = 3.0
    bay = 0.90
    rr = CAP_R - 0.02
    # recess for the heat-shield dish (sphere Rn + 2 cm clearance)
    nrec = (6, 4, 2)[lod]
    rec = []
    for k in range(nrec, -1, -1):
        r = rr * k / nrec
        rec.append((r, H - 0.30 + (Rn + 0.02) - math.sqrt((Rn + 0.02) ** 2 - r * r) - 0.0))
    rec[-1] = (0.0, rec[-1][1])
    pts = [(0.0, F.SERVICE_ENGINE_Z), (bay, F.SERVICE_ENGINE_Z), (bay, 0.06), (bay + 0.06, 0.0), (F.R, 0.0),
           (F.R, SVC_CYL), (F.R - 0.05, SVC_CYL + 0.08), (CAP_R + 0.04, H - 0.14), (CAP_R, H - 0.10), (CAP_R, H),
           (CAP_R - 0.02, H)] + rec[1:]
    rad = [0, 0.03, 0.02, 0, 0.012, 0.15, 0.06, 0.06, 0.006, 0.006, 0] + [0] * (len(rec) - 1)
    lathe(m, fillet(pts, rad, (3, 2, 1)[lod]), (128, 64, 32)[lod], "shell", "paint_white", "shell", max_w=2.6)
    # radiator panels: thin raised arcs on the cylinder between the hard-points
    for k, (a0, a1) in enumerate(((math.radians(15), math.radians(75)), (math.radians(105), math.radians(165)),
                                  (math.radians(195), math.radians(255)), (math.radians(285), math.radians(345)))):
        prof = [(F.R - 0.004, SVC_RAD_Z[0]), (F.R + 0.022, SVC_RAD_Z[0] + 0.02), (F.R + 0.022, SVC_RAD_Z[1] - 0.02),
                (F.R - 0.004, SVC_RAD_Z[1])]
        lathe(m, prof, (24, 12, 6)[lod], f"rad{k}", "paint_white", "radiator", closed=True, arc=(a0, a1), max_w=2.2,
              label=lambda *a: "r")
    # hard-point pads (wings, HGA, quads, spare) and fluid / electrical umbilical boxes
    for nd in service_nodes():
        if not nd["name"].startswith("node_radial_"):
            continue
        ang = math.atan2(nd["pos"][1], nd["pos"][0])
        big = nd["name"] in ("node_radial_0", "node_radial_1")
        M = geom.chain(geom.mat_rz(ang), geom.mat_t(F.R - 0.01, 0, nd["pos"][2]))
        box(m, (0.06, 0.42 if big else 0.30, 0.42 if big else 0.30), f"hp_{nd['name']}", "titanium", "pad", M=M,
            chamfer=0.01, density=0.8)
    if lod < 2:
        for k, ang in enumerate((math.radians(-135), math.radians(135))):
            M = geom.chain(geom.mat_rz(ang), geom.mat_t(F.R + 0.02, 0, 0.35))
            box(m, (0.10, 0.36, 0.22), f"umb{k}", "paint_grey", "umb", M=M, chamfer=0.015)
        # engine bay: gold MLI-wrapped tank skirts visible in the bay (ring inside the bay wall)
        lathe(m, [(bay - 0.12, 0.55), (bay - 0.005, 0.55), (bay - 0.005, 0.85), (bay - 0.12, 0.85)], (48, 24)[lod],
              "baytank", "mli_gold", "bay", closed=True, density=0.5, label=lambda *a: "b")
    nodes = service_nodes()
    return Geo(root=m, nodes=nodes)


def service_surface(s):
    sh = s.t("shell")
    z, H = s.z, F.SERVICE_H
    side = sh & (s.r > F.R - 0.02) & (z > 0.02) & (z < SVC_CYL + 0.05)
    shoulder = sh & (z >= SVC_CYL + 0.05) & (z < H - 0.11) & (s.N[:, 2] > 0.1)
    bay = sh & (s.r < 0.97) & (z < F.SERVICE_ENGINE_Z + 0.02)
    bottom = sh & (s.N[:, 2] < -0.9) & ~bay
    recess = sh & (z > H - 0.32) & (s.r < CAP_R - 0.005)
    mli(s, bay | s.t("bay"), "gold", blanket=0.4, seed=3)
    restyle(s, bottom, "al_li")
    s.groove(periodic(s.r, 0.3), 0.006, 0.0015, bottom)
    restyle(s, recess, "titanium")
    # body panels over the internal tanks: removable panels with fastener rows, panel numbers
    a = s.arc(F.R, math.pi / 2)
    for th in np.arange(0, 2 * math.pi, math.pi / 4) + math.pi / 8:
        d = np.abs(s.arc(F.R, th))
        s.groove(d, 0.005, 0.001, side & (d < 0.02))
    for zz in (0.42, 1.25, 2.18):
        s.groove(np.abs(z - zz), 0.005, 0.001, side & (np.abs(z - zz) < 0.02))
    rivet_columns(s, side, F.R, F.R * math.pi / 4, 0.48, 2.12, 0.07, theta0=math.pi / 8 + 0.025)
    rivet_columns(s, side, F.R, F.R * math.pi / 4, 0.48, 2.12, 0.07, theta0=math.pi / 8 - 0.025)
    for k, (th, zc, lab) in enumerate(((math.radians(112), 0.85, "FILL MMH"), (math.radians(68), 0.85, "FILL NTO"),
                                        (math.radians(-68), 0.85, "FILL LOX"), (math.radians(-112), 0.85, "FILL CH4"))):
        hatch(s, side, s.arc(F.R, th), z - zc, 0.30, 0.26, corner=0.03, label=lab, label_h=0.03)
    s.text(s.arc(F.R, -math.pi / 2), z - 1.10, "RETURN STAGE", 0.07, side, BLACK)
    rivet_ring(s, side, F.R, 0.05, 0.05, radius=0.007, height=0.0012)
    rivet_ring(s, shoulder, CAP_R + 0.1, H - 0.16, 0.045, radius=0.006)
    # radiators: white, flow tubes and header manifolds, slightly glossier
    rad = s.t("radiator")
    face = rad & (np.abs(s.N[:, 2]) < 0.4)
    s.groove(periodic(s.arc(F.R + 0.022, 0.0), 0.20), 0.004, 0.0006, face)
    for zz in (SVC_RAD_Z[0] + 0.09, SVC_RAD_Z[1] - 0.09):
        s.groove(np.abs(z - zz), 0.006, 0.001, face & (np.abs(z - zz) < 0.02))
    s.rough = np.where(rad, 0.25, s.rough)
    pad = s.t("pad")
    s.dots(np.hypot(periodic(z, 0.09), periodic(s.arc(1.0, 0.0) * s.r, 0.09)), 0.008, 0.002, pad & (s.r > F.R + 0.015))
    streaks(s, side, 0.05, seed=12)


register(PartSpec(
    id="service_3m7", category="service", budget_class="capsule", out_dir="Parts", tex=4096,
    build=service_geo, surface=service_surface, tags=TAGS,
    description="Service / return stage, 3.7 m bottom to 2.5 m top, 3.4 m: cylindrical body panels over the internal "
                "tanks, four radiator panels, eight radial hard-points (node_radial_0/1 solar wings on +/-X, 2 HGA on "
                "-Y, 3-6 RCS quads at 45 + k*90 deg, 7 spare on +Y), recessed engine bay (gold MLI) with "
                "node_engine_0 at z = 0.9, spherical recess on top for the heat-shield dish.",
    shell={"paint_white": (0.006, 2700.0), "al_li": (0.006, 2700.0), "titanium": (0.006, 4500.0),
           "mli_gold": (0.003, 1400.0)},
    mass_override={"value_kg": 2368.0, "method": "catalogue value (spec 3.1 #21, body incl. tankage)"},
    seed=103, preview={"az": 35.0, "el": 14.0, "detail": ((0.0, -1.85, 1.6), 30.0, 8.0, 2.4)}))


# ----------------------------------------------------------------------------------------------- lander_descent_3m7
def octagon(rc, a0=0.0):
    return [(rc * math.cos(a0 + k * math.pi / 4), rc * math.sin(a0 + k * math.pi / 4)) for k in range(8)]


def lander_outline(rc, c=None):
    """Octagon (corners at k*45 deg) with the four leg corners (45 + k*90) chamfered by c along each edge."""
    c = F.LEG_CHAMFER if c is None else c
    o = octagon(rc)
    out = []
    for k, p in enumerate(o):
        if k % 2 == 1:
            p = np.array(p)
            for q in (o[k - 1], o[(k + 1) % 8]):
                u = (np.array(q) - p) / np.linalg.norm(np.array(q) - p)
                out.append(tuple(p + u * c))
        else:
            out.append(p)
    return out


def lander_nodes():
    H = F.LANDER_H
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 3.7,
         "note": "decoupler_3m7 top"},
        {"name": "node_stack_top", "pos": (0, 0, H), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 3.7,
         "note": "separation plane: service_3m7 leaves, the descent stage stays"},
        {"name": "node_engine_0", "pos": (0, 0, F.LANDER_ENGINE_Z), "axis_z": (0, 0, -1), "kind": "engine",
         "diameter": 1.25, "note": "engine_lander; its bell reaches into decoupler_3m7"},
    ]
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        nodes.append(rz_node(f"node_radial_{k}", F.LEG_HINGE_R, a, F.LEG_HINGE_Z, 0.5,
                             note="leg_lander upper hinge (diagonal corner)"))
    return nodes


def lander_geo(lod):
    m = Mesh("lander")
    H = F.LANDER_H
    rc = F.LANDER_RC
    oct_ = lander_outline(rc)
    nv = len(oct_)
    # interface rings top and bottom (3.7 m)
    lathe(m, fillet([(F.R - 0.22, 0.0), (F.R, 0.0), (F.R, 0.25), (F.R - 0.22, 0.25)], [0, 0.006, 0, 0], F.FIL[lod],
                    closed=True), F.SEG[lod], "ring_bot", "al_li", "ring", closed=True)
    lathe(m, fillet([(F.R - 0.22, H - 0.25), (F.R, H - 0.25), (F.R, H), (F.R - 0.22, H)], [0, 0, 0.006, 0], F.FIL[lod],
                    closed=True), F.SEG[lod], "ring_top", "al_li", "ring", closed=True)
    # octagonal body: engine bay (bottom), solid tank section, top deck with the 1.0 m well for the service engine
    zb, zc, zw = 0.25, F.LANDER_ENGINE_Z, H - 0.25 - F.LANDER_WELL
    prism(m, oct_, zb, zc, "bay", "mli_gold", "body", holes=[list(reversed(circle2d(0.80, (32, 16, 8)[lod])))], max_w=3.2)
    prism(m, oct_, zc, zw, "core", "mli_gold", "body", max_w=3.2)
    prism(m, oct_, zw, H - 0.25, "deck", "mli_gold", "deck", holes=[list(reversed(circle2d(0.75, (32, 16, 8)[lod])))],
          max_w=3.2)
    # corner posts (bare aluminium) and deck edge beams
    for k, (x, y) in enumerate(oct_):
        beam(m, (x * 1.005, y * 1.005, zb), (x * 1.005, y * 1.005, H - 0.25), 0.14, 0.14, f"post{k}", "al_li", "corner",
             chamfer=0.012, density=0.7)
    if lod < 2:
        for k in range(nv):
            a, b = oct_[k], oct_[(k + 1) % nv]
            for zz in (zb + 0.06, H - 0.31):
                beam(m, (a[0], a[1], zz), (b[0], b[1], zz), 0.10, 0.12, f"edge{k}_{zz:.2f}", "al_li", "corner",
                     chamfer=0.008, density=0.6)
    # four propellant tanks bulging through the flats between the legs (MLI-wrapped)
    # pressurant bottles and feed lines on the non-leg corners (the four propellant tanks are inside the octagon)
    if lod < 2:
        for k in range(4):
            a = k * math.pi / 2
            cx, cy = (rc + 0.05) * math.cos(a), (rc + 0.05) * math.sin(a)
            prof = [(0.0, -0.32), (0.16, -0.30), (0.20, -0.22), (0.20, 0.22), (0.16, 0.30), (0.0, 0.32)]
            lathe(m, fillet(prof, [0, 0.04, 0.04, 0.04, 0.04, 0], (2, 1)[lod]), (20, 12)[lod], f"bottle{k}",
                  "composite_black", "tank", M=geom.mat_t(cx, cy, 3.0), density=0.7)
            t = np.array([-math.sin(a), math.cos(a), 0.0])
            base = np.array([cx, cy, 2.68])
            tube(m, [base, base - np.array([0, 0, 0.5]), base - np.array([0, 0, 0.5]) + t * 0.6,
                     base - np.array([0, 0, 1.4]) + t * 0.6], 0.025, (10, 6)[lod], f"pline{k}", "stainless", "fitting",
                 density=0.6)
    # leg hard-point fittings on the diagonal corners: upper hinge clevis + two lower brace fittings
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        rch = rc - F.LEG_CHAMFER * math.cos(math.radians(67.5))  # chamfer face radius
        M = geom.chain(geom.mat_rz(a), geom.mat_t((rch + F.LEG_HINGE_R) / 2 - 0.01, 0, F.LEG_HINGE_Z))
        box(m, (F.LEG_HINGE_R - rch + 0.04, 0.30, 0.30), f"fit{k}", "titanium", "fitting", M=M, chamfer=0.02, density=0.8)
        if lod < 2:
            for j, dy in enumerate((-0.9, 0.9)):
                M2 = geom.chain(geom.mat_rz(a), geom.mat_t(rch + 0.04, dy * 0.5, zb + 0.15))
                box(m, (0.16, 0.18, 0.18), f"fitl{k}{j}", "titanium", "fitting", M=M2, chamfer=0.015, density=0.8)
    # landing radar (flag) on the -Y flat near the bottom
    ar = -math.pi / 2 - math.pi / 8
    M = geom.chain(geom.mat_rz(ar), geom.mat_t(F.LANDER_FLATS / 2 * 0 + rc * math.cos(math.pi / 8) + 0.12, 0, 0.62))
    box(m, (0.22, 0.55, 0.40), "radar", "paint_white", "radar", M=M, chamfer=0.02)
    if lod < 2:
        for k in range(4):  # thermal vents / pressurant fill on the deck
            a = k * math.pi / 2 + math.pi / 8
            lathe(m, fillet([(0.0, H - 0.25), (0.09, H - 0.25), (0.09, H - 0.13), (0.0, H - 0.13)], [0, 0, 0.01, 0], 1),
                  (16, 10)[lod], f"valve{k}", "stainless", "fitting", M=geom.mat_t(1.35 * math.cos(a), 1.35 * math.sin(a), 0),
                  density=0.6)
    return Geo(root=m, nodes=lander_nodes())


def lander_surface(s):
    z, H = s.z, F.LANDER_H
    body = s.t("body", "deck")
    walls = body & (np.abs(s.N[:, 2]) < 0.5)
    deck_top = s.t("deck") & (s.N[:, 2] > 0.9)
    well = s.t("deck") & (s.r < 0.8) & (np.abs(s.N[:, 2]) < 0.5)
    bay = s.t("body") & (s.r < 0.85) & (z < F.LANDER_ENGINE_Z + 0.01)
    mli(s, walls & ~well, "gold", blanket=0.62, seed=1)
    tk = s.t("tank")
    s.groove(np.abs(s.z - 3.0), 0.006, 0.002, tk & (np.abs(s.z - 3.0) < 0.02))
    # silver/black MLI patches on two flats (radiator-facing), black kapton strip around the bay
    for th in (math.radians(-90 + 22.5), math.radians(90 + 22.5)):
        sel = walls & (np.abs(s.arc(F.LANDER_RC, th)) < 0.55) & (z > 1.5) & (z < 3.3)
        mli(s, sel, "silver", blanket=0.5, seed=4)
    restyle(s, deck_top, "al_li")
    s.groove(np.minimum(periodic(s.x, 0.6), periodic(s.y, 0.6)), 0.006, 0.0015, deck_top)
    restyle(s, well, "titanium")
    soot(s, well, 0.15 + 0.4 * np.clip((H - 0.25 - z) / 1.0, 0, 1))
    mli(s, bay, "silver", blanket=0.35, seed=5)
    soot(s, bay, 0.3)
    bot = s.t("body") & (s.N[:, 2] < -0.9)
    restyle(s, bot, "al_li")
    soot(s, bot, np.clip(1 - (s.r - 0.8) / 1.2, 0, 1) * 0.5)
    cor = s.t("corner")
    s.dots(np.hypot(periodic(z, 0.12), periodic(s.x + s.y, 0.12)), 0.006, 0.0012, cor)
    rg = s.t("ring")
    rivet_ring(s, rg & (np.abs(s.N[:, 2]) < 0.5), F.R, 0.125, 0.05, radius=0.007, height=0.0012)
    rivet_ring(s, rg & (np.abs(s.N[:, 2]) < 0.5), F.R, H - 0.125, 0.05, radius=0.007, height=0.0012)
    fit = s.t("fitting")
    s.dots(np.hypot(periodic(z, 0.07), periodic(s.x - s.y, 0.07)), 0.009, 0.0025, fit)
    rd = s.t("radar")
    face = rd & (np.abs(s.N[:, 2]) < 0.3) & (s.r > 2.0)
    s.groove(np.minimum(periodic(z, 0.06), periodic(s.x + s.y, 0.06)), 0.004, 0.001, face)
    s.text(s.arc(F.LANDER_RC, -math.pi / 2 - math.pi / 8), z - 0.88, "LANDING RADAR", 0.035, walls, BLACK)
    for k in range(8):  # flat numbers (black on gold, on tape squares)
        th = math.pi / 8 + k * math.pi / 4
        u = s.arc(2.1, th)
        sq = walls & (np.abs(u) < 0.13) & (np.abs(z - 4.2) < 0.10)
        s.paint(sq.astype(np.float32), walls, s2l((0.75, 0.74, 0.70)), 0.6, 0.0)
        s.text(u, z - 4.2, f"F{k + 1}", 0.1, walls, BLACK)


register(PartSpec(
    id="lander_descent_3m7", category="lander", budget_class="capsule", out_dir="Parts", tex=4096,
    build=lander_geo, surface=lander_surface, tags=TAGS,
    description="Lunar descent stage: octagon 4.2 m across flats (4.55 m corners) x 4.9 m, 3.7 m interface rings top "
                "and bottom, gold MLI blanket panels with silver patches, four MLI-wrapped propellant tanks bulging "
                "through the flats, bare aluminium corner posts, leg fittings on the diagonal corners "
                "(node_radial_0..3 at z = 1.93), engine bay with node_engine_0 at z = 0.95, 1.0 m deep well in the "
                "top deck for the return engine, landing radar on -Y.",
    shell={"mli_gold": (0.006, 2700.0), "al_li": (0.006, 2700.0), "titanium": (0.006, 4500.0)},
    mass_override={"value_kg": 4722.0, "method": "catalogue value (spec 3.1 #18, incl. 3,422 kg tankage)"},
    seed=104, preview={"az": 30.0, "el": 10.0, "lift": 0.0, "detail": ((1.5, -1.5, 2.2), 30.0, 6.0, 3.0)}))


# ----------------------------------------------------------------------------------------------- engine_lander
LZT, LZJ = -0.62, -1.15


def engine_lander_geo(lod):
    m = Mesh("lander_eng")
    ze, re_ = -F.LANDER_ENGINE_LEN, F.LANDER_ENGINE_EXIT_R
    rt, rj, rc, inj = 0.085, 0.27, 0.13, -0.30
    nb = (8, 5, 3)[lod]
    bz = np.linspace(LZT, LZJ, nb + 1)
    rr = lambda z: float(bell_r(z, LZT, LZJ, rt, rj, k=1.5))
    wall = 0.01
    inner = [(0.0, inj), (rc - 0.015, inj), (rc - 0.015, -0.48), (rt, LZT)] + [(rr(z) - 0.003, float(z)) for z in bz[1:]]
    outer = [(rr(z) + wall, float(z)) for z in bz[::-1][:-1]] + [(rt + 0.025, LZT), (rc, -0.50), (rc, inj + 0.02),
                                                                (0.14, inj + 0.05), (0.0, inj + 0.05)]
    flange = [(rj + 0.004, LZJ), (rj + 0.035, LZJ), (rj + 0.035, LZJ + 0.025), (rr(LZJ + 0.03) + wall, LZJ + 0.03)]
    prof = inner[:-1] + [(rj - 0.003, LZJ)] + flange + outer[1:]
    rad = [0.0] * len(prof)
    rad[1], rad[2], rad[3] = 0.005, 0.04, 0.05
    rad[-5:] = [0.05, 0.04, 0.015, 0.008, 0]
    lathe(m, fillet(prof, rad, (3, 2, 1)[lod]), (96, 48, 24)[lod], "body", "steel_nozzle", "body", slot=1, max_w=1.4)
    ne = (12, 7, 4)[lod]
    ez = np.linspace(LZJ - 0.025, ze, ne + 1)
    er = lambda z: float(rj + (re_ - rj) * (1 - (1 - (LZJ - z) / (LZJ - ze)) ** 1.35))
    t_ext = 0.006
    e_in = [(er(z), float(z)) for z in ez]
    e_out = [(er(z) + t_ext, float(z)) for z in ez[::-1]]
    eprof = [(rj + 0.035, LZJ - 0.001), (rj - 0.002, LZJ - 0.001)] + e_in[1:] + [(re_ + t_ext + 0.01, ze),
                                                                              (re_ + t_ext + 0.01, ze + 0.025)] + \
            e_out[1:-1] + [(rj + 0.035, LZJ - 0.025)]
    lathe(m, eprof, (96, 48, 24)[lod], "ext", "niobium", "ext", slot=1, closed=True, max_w=1.4)
    for k, zr in enumerate((-1.45, -1.72) if lod < 2 else ()):
        rb = er(zr) + t_ext
        lathe(m, [(rb - 0.003, zr - 0.015), (rb + 0.01, zr - 0.01), (rb + 0.01, zr + 0.01), (rb - 0.003, zr + 0.015)],
              (96, 48)[lod], f"ring{k}", "niobium", "band", closed=True, max_w=1.4)
    engine_core(m, lod, s=0.55, chamber_r=rc, inj_z=inj, throat_z=LZT, throat_r=rt)
    g = Geo(root=m)
    g.nodes = [{"name": "node_stack_top", "pos": (0, 0, 0), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 1.25,
                "note": "gimbal interface; attaches to node_engine_0 of lander_descent_3m7 or service_3m7"}]
    g.markers = [{"name": "fx_thrust_0", "pos": (0, 0, ze), "axis_z": (0, 0, 1), "exhaust": [0, 0, -1]}]
    return g


def engine_lander_surface(s):
    body, ext = s.t("body"), s.t("ext")
    nr = (s.N[:, 0] * s.x + s.N[:, 1] * s.y) / np.maximum(s.r, 1e-6)
    inner = (body | ext) & ((nr < -0.15) | ((s.N[:, 2] < -0.9) & (s.z > -0.35)))
    outer_b = body & ~inner
    restyle(s, outer_b & (s.z > LZT), "inconel")
    regen = outer_b & (s.z < LZT + 0.02) & (s.z > LZJ + 0.03)
    n_tubes = 144
    pitch = 2 * math.pi * np.maximum(s.r, 0.05) / n_tubes
    d = np.abs((s.th * n_tubes / (2 * math.pi) + 0.5) % 1.0 - 0.5) * pitch
    s.height += np.where(regen, 0.0008 * np.cos(math.pi * d / pitch) ** 2, 0).astype(np.float32)
    nozzle_heat(s, LZT, LZJ, 0.085, 0.27, inner, regen)
    t = np.clip((LZJ - s.z) / (LZJ + F.LANDER_ENGINE_LEN), 0, 1)
    s.tint(0.35 * (1 - t) ** 2, ext & ~inner, s2l((0.62, 0.55, 0.70)))
    soot(s, inner & (s.z > LZJ), 0.6)
    core_surface(s, 0.55 * 0.36 + (0.13 - 0.19), -0.18 * 0.55, 0.55)
    e = np.where(ext, 0.25 + 0.75 * (1 - t) ** 1.6, 0.0)
    e = np.where(inner & body & (s.z < -0.35), 0.6 + 0.4 * np.exp(-((s.z - LZT) / 0.3) ** 2), e)
    s.emis = (e[:, None] * np.array([1.0, 0.40, 0.11], np.float32)[None, :]).astype(np.float32)


register(PartSpec(
    id="engine_lander", category="engine", budget_class="engine", out_dir="Parts", tex=2048,
    build=engine_lander_geo, surface=engine_lander_surface, tags=TAGS, slots=["main", "hot"], emissive=True,
    description="150 kN throttleable methalox engine (20-100 %), exit 1.1 m, 1.9 m long: compact pump-fed core, "
                "regenerative throat section, bolted niobium radiative extension; used on the descent and the return "
                "stage.",
    stack_role="engine", seed=105,
    mass_override={"value_kg": 280.0, "method": "catalogue value (spec 3.1 #19)"},
    shell={"steel_nozzle": (0.003, 8200.0), "niobium": (0.001, 8600.0), "inconel": (0.004, 8200.0)},
    preview={"az": 35.0, "el": 10.0, "detail": ((0.15, 0.0, -0.4), 60.0, 12.0, 1.3)}))


# ----------------------------------------------------------------------------------------------- leg_lander
def leg_frame():
    """Deployed geometry in the leg frame (origin = upper hinge on the host corner, +X outward, +Z up)."""
    reach = F.LEG_PAD_R - F.LEG_HINGE_R
    drop = math.sqrt(F.LEG_LEN ** 2 - reach ** 2)
    d = np.array([reach, 0.0, -drop]) / F.LEG_LEN
    ball = d * F.LEG_LEN
    collar = d * (0.62 * F.LEG_LEN)
    base_z = (0.25 + 0.15) - F.LEG_HINGE_Z
    rch = F.LANDER_RC - F.LEG_CHAMFER * math.cos(math.radians(67.5))
    braces = [np.array([rch + 0.10 - F.LEG_HINGE_R, s_ * 0.45, base_z]) for s_ in (-1.0, 1.0)]
    return d, ball, collar, braces


def rot_y(v, deg):
    a = math.radians(deg)
    c, s_ = math.cos(a), math.sin(a)
    return np.array([v[0] * c + v[2] * s_, v[1], -v[0] * s_ + v[2] * c])


def leg_geo(lod):
    d, ball, collar, braces = leg_frame()
    root = Mesh("leg_lander")
    box(root, (0.20, 0.32, 0.28), "bracket", "titanium", "fitting", M=geom.mat_t(-0.06, 0, 0), chamfer=0.02)
    for j, b in enumerate(braces):
        box(root, (0.14, 0.16, 0.16), f"lfit{j}", "titanium", "fitting", M=geom.mat_t(*(b - np.array([0.04, 0, 0]))),
            chamfer=0.012, density=0.8)
    sides = (20, 12, 6)[lod]
    strut = Mesh("main_strut")
    up = d * 0.10
    tube(strut, [up, d * (0.60 * F.LEG_LEN)], 0.105, sides, "cyl", "paint_white", "strut", max_len=2.0)
    tube(strut, [d * (0.56 * F.LEG_LEN), ball - d * 0.10], 0.072, sides, "piston", "stainless", "piston", max_len=2.0)
    beam(strut, (-0.02, 0, 0), up + d * 0.05, 0.16, 0.22, "knuckle", "titanium", "fitting", chamfer=0.015, density=0.8)
    lathe(strut, [(0.0, -0.06), (0.15, -0.06), (0.15, 0.06), (0.0, 0.06)], (24, 12, 8)[lod], "collar", "titanium",
          "fitting", M=geom.chain(geom.mat_t(*collar), geom.mat_align_z(d)))
    if lod < 2:
        lathe(strut, [(0.0, -0.05), (0.09, -0.05), (0.09, 0.05), (0.0, 0.05)], (16, 10)[lod], "gland", "titanium",
              "fitting", M=geom.chain(geom.mat_t(*(d * 0.60 * F.LEG_LEN)), geom.mat_align_z(d)))
    foot = Mesh("footpad")
    fprof = [(0.0, -0.25), (0.40, -0.25), (0.45, -0.20), (0.45, -0.14), (0.16, -0.03), (0.10, 0.04), (0.0, 0.06)]
    lathe(foot, fillet(fprof, [0, 0.03, 0.02, 0.02, 0.03, 0.02, 0], (2, 1, 0)[lod]), (32, 16, 10)[lod], "pad",
          "al_li", "foot", M=geom.mat_t(*ball), max_w=1.6)
    bm = []
    for j, b in enumerate(braces):
        mb = Mesh(f"brace_{'ab'[j]}")
        tube(mb, [b, collar + (collar - b) / np.linalg.norm(collar - b) * -0.12], 0.05, (14, 8, 6)[lod], "tube", "paint_white",
             "brace", max_len=2.0)
        bm.append((f"brace_{'ab'[j]}", mb, tuple(b)))
    # stowed: strut vertical (nested in the corner chamfer); footpad turned on edge, sole towards the stage
    alpha = math.degrees(math.atan2(d[2], d[0]))
    stow = round(alpha - 90.0, 3)
    pad_stow = round(90.0 - stow, 3)
    collar_s = rot_y(collar, stow)
    mech = {
        "type": "landing_leg", "frame": "leg part frame (Blender): origin = upper hinge, +X outward, +Z up",
        "author_state": "deployed", "deploy_time_s": 10.0,
        "objects": {
            "main_strut": {"pivot": [0, 0, 0], "axis": [0, 1, 0], "deployed_angle_deg": 0.0,
                           "stowed_angle_deg": stow, "logical_parent": None,
                           "note": "stowed: strut vertical, nested in the chamfered lander corner"},
            "footpad": {"parent": "main_strut", "logical_parent": "main_strut",
                        "pivot": [round(float(v), 4) for v in ball], "axis": [0, 1, 0],
                        "deployed_angle_deg": 0.0, "stowed_angle_deg": pad_stow,
                        "note": "stowed on edge: sole faces the stage (relative to the strut)"},
            "brace_a": {"pivot": [round(float(v), 4) for v in braces[0]], "type": "aim_and_telescope",
                        "target_deployed": [round(float(v), 4) for v in collar],
                        "target_stowed": [round(float(v), 4) for v in collar_s]},
            "brace_b": {"pivot": [round(float(v), 4) for v in braces[1]], "type": "aim_and_telescope",
                        "target_deployed": [round(float(v), 4) for v in collar],
                        "target_stowed": [round(float(v), 4) for v in collar_s]},
        },
        "shock_absorber": {"stroke_m": 0.70, "axis": [round(float(v), 4) for v in d], "k_n_per_m": 100000.0,
                           "c_ns_per_m": 37500.0, "note": "piston slides along the strut axis; values from spec 3.1 #20"},
        "deployed_pad_radius_from_vehicle_axis_m": F.LEG_PAD_R,
        "angle_convention": "degrees, right-handed about 'axis' through 'pivot', Blender part frame; a piece's turn "
                            "applies after its logical parent's",
        "pad_bottom_below_hinge_m": round(float(-ball[2] + 0.25), 4),
    }
    children = [("main_strut", strut, (0.0, 0.0, 0.0)), ("footpad", foot, tuple(ball), "main_strut")] + bm
    nodes = [{"name": "node_attach", "pos": (0, 0, 0), "axis_z": (-1, 0, 0), "kind": "radial", "diameter": 0.5,
              "note": "attaches to lander_descent_3m7 node_radial_<n> (corner hinge)"}]
    return Geo(root=root, children=children, nodes=nodes, mechanism=mech)


def leg_surface(s):
    st = s.t("strut")
    mli(s, st & (s.noise(0.5, 1, 1) > -1), "gold", blanket=0.35, seed=8)
    pis = s.t("piston")
    s.rough = np.where(pis, 0.12, s.rough)
    s.groove(periodic(s.z, 0.5), 0.003, 0.0006, pis)
    fit = s.t("fitting")
    s.dots(np.hypot(periodic(s.z, 0.06), periodic(s.x + s.y, 0.06)), 0.007, 0.002, fit)
    ft = s.t("foot")
    top = ft & (s.N[:, 2] > 0.3)
    mli(s, top, "gold", blanket=0.3, seed=9)
    bot = ft & (s.N[:, 2] < -0.5)
    s.groove(np.minimum(periodic(s.x, 0.05), periodic(s.y, 0.05)), 0.004, 0.001, bot)
    br = s.t("brace")
    s.groove(periodic(s.x + s.y + s.z, 0.6), 0.004, 0.001, br)


register(PartSpec(
    id="leg_lander", category="gear", budget_class="gear", out_dir="Parts", tex=2048,
    build=leg_geo, surface=leg_surface, tags=TAGS, stack_role="radial",
    description="Landing leg (authored deployed): main shock strut 4.5 m (gold-MLI cylinder, chrome piston, 0.7 m "
                "stroke) on the corner hinge, two bracing struts, 0.9 m footpad. Stows vertical in the lander's chamfered corner. Moving objects: "
                "main_strut (hinge), footpad (child of the strut), brace_a/b; stowed and deployed angles in "
                "'mechanism'. Deployed pad radius 5.5 m from the vehicle axis.",
    shell={"paint_white": (0.004, 2700.0), "stainless": (0.004, 7900.0), "al_li": (0.006, 2700.0),
           "titanium": (0.006, 4500.0), "mli_gold": (0.002, 1400.0)},
    mass_override={"value_kg": 110.0, "method": "catalogue value (spec 3.1 #20)"},
    seed=106, preview={"az": 0.0, "el": 6.0, "lift": 0.0, "detail": (tuple(leg_frame()[1] + np.array([0, 0, 0.1])), 25.0,
                                                                     10.0, 1.6)}))


# ----------------------------------------------------------------------------------------------- solar_wing
WING_PANELS = 5
WING_PW = 1.2


def wing_geo(lod):
    root = Mesh("solar_wing")
    box(root, (0.22, 0.30, 0.30), "mount", "titanium", "boom", M=geom.mat_t(0.11, 0, 0), chamfer=0.015)
    if lod < 2:
        box(root, (0.08, 0.22, 0.14), "clevis", "titanium", "boom", M=geom.mat_t(0.25, 0, 0), chamfer=0.01)
    yoke = Mesh("yoke")
    tube(yoke, [(0.25, 0, 0), (0.62, 0, 0)], 0.045, (16, 10, 6)[lod], "boom", "al_li", "boom")
    if lod < 2:
        lathe(yoke, [(0.0, -0.05), (0.08, -0.05), (0.08, 0.05), (0.0, 0.05)], (16, 10)[lod], "drum", "titanium", "boom",
              M=geom.chain(geom.mat_t(0.45, 0, 0), geom.mat_ry(math.pi / 2)))
    hinge_x = 0.25
    children = [("yoke", yoke, (hinge_x, 0.0, 0.0))]
    x0 = 0.64
    piv = {}
    for k in range(WING_PANELS):
        pm = Mesh(f"panel_{k}")
        xa = x0 + k * (WING_PW + 0.02)
        box(pm, (WING_PW, 0.030, 1.0), "cells", "paint_black", "panel", M=geom.mat_t(xa + WING_PW / 2, 0, 0), chamfer=0.004,
            density=1.0)
        # accordion hinges sit on alternate faces so the folded panels stack 32 mm apart instead of coinciding
        py = 0.0 if k == 0 else (0.016 if k % 2 else -0.016)
        piv[k] = (round(xa, 4), py, 0.0)
        children.append((f"panel_{k}", pm, piv[k], "yoke" if k == 0 else f"panel_{k - 1}"))
    mech = {"type": "accordion_array", "author_state": "deployed", "hinge_axis": [0, 0, 1], "deploy_time_s": 30.0,
            "tracking_axis": [1, 0, 0],
            "angle_convention": "degrees, right-handed about 'axis' through 'pivot', Blender part frame; a piece's turn "
                                "applies after its logical parent's",
            "objects": {"yoke": {"pivot": [hinge_x, 0, 0], "axis": [0, 1, 0], "deployed_angle_deg": 0.0,
                                 "stowed_angle_deg": 90.0, "parent": None, "logical_parent": None,
                                 "note": "root hinge: stowed, the boom and the folded stack point down (-Z) along the "
                                         "host's flank"}}}
    for k in range(WING_PANELS):
        if k == 0:
            e = {"axis": [1, 0, 0], "stowed_angle_deg": 90.0,
                 "note": "tracking turn about the boom: stowed, the panel planes lie parallel to the host's flank"}
        else:
            e = {"axis": [0, 0, 1], "stowed_angle_deg": 180.0 if k % 2 else -180.0,
                 "note": "accordion fold onto the previous panel"}
        parent = "yoke" if k == 0 else f"panel_{k - 1}"
        e.update({"pivot": list(piv[k]), "deployed_angle_deg": 0.0, "parent": parent, "logical_parent": parent})
        mech["objects"][f"panel_{k}"] = e
    mech["note"] = ("stowed: panels 1-4 fold onto panel_0 (five layers, 0.16 m), panel_0 turns 90 deg about the boom so "
                    "the stack is parallel to the host flank, and the root yoke folds 90 deg down: the stack lies "
                    "0.24-0.39 m off the flank, 0.39-1.61 m below the hinge, +/-0.5 m wide")
    nodes = [{"name": "node_attach", "pos": (0, 0, 0), "axis_z": (-1, 0, 0), "kind": "radial", "diameter": 0.5}]
    return Geo(root=root, children=children, nodes=nodes, mechanism=mech)


def wing_surface(s):
    pn = s.t("panel")
    front = pn & (s.N[:, 1] < -0.9)
    back = pn & (s.N[:, 1] > 0.9)
    edge = pn & ~front & ~back
    # cells: dark blue-black 4 x 4 cm with silver interconnect gaps and busbars, glossy cover glass
    cx, cz = periodic(s.x, 0.042), periodic(s.z, 0.042)
    s.paint(front.astype(np.float32), pn, s2l((0.05, 0.065, 0.11)), 0.10, 0.0)
    gapm = front & (np.minimum(cx, cz) < 0.0025)
    s.paint(gapm.astype(np.float32), pn, s2l((0.62, 0.62, 0.64)), 0.35, 1.0)
    bus = front & (periodic(s.z, 0.168) < 0.004)
    s.paint(bus.astype(np.float32), pn, s2l((0.75, 0.73, 0.70)), 0.3, 1.0)
    s.base[front] *= (0.85 + 0.3 * s.noise(4.0, 2, 3)[front])[:, None]
    frame = front & ((np.abs(s.z) > 0.47) | (periodic(s.x - 0.64, WING_PW + 0.02, WING_PW / 2) > WING_PW / 2 - 0.03))
    s.paint(frame.astype(np.float32), pn, PALETTE["al_li"][0], 0.4, 1.0)
    restyle(s, back, "paint_white")
    s.groove(np.minimum(periodic(s.x, 0.3), periodic(s.z, 0.25)), 0.004, 0.001, back)
    restyle(s, edge, "al_li")


register(PartSpec(
    id="solar_wing", category="power", budget_class="small", out_dir="Parts", tex=2048,
    build=wing_geo, surface=wing_surface, tags=TAGS, stack_role="radial",
    description="Deployable solar wing, 1.0 x 6.0 m deployed: five 1.2 x 1.0 m panels (panel_0..4, logical chain "
                "yoke > panel_0 > ... > panel_4) on a boom with a tracking drum; the boom is the 'yoke' piece on a root "
                "hinge, so the stowed stack folds flat against the host's flank. Front (-Y): 4 cm cells with "
                "interconnects and busbars; back white. Folded / deployed angles in 'mechanism'.",
    shell={"paint_black": (0.02, 1800.0), "al_li": (0.004, 2700.0), "titanium": (0.006, 4500.0)},
    mass_override={"value_kg": 40.0, "method": "catalogue value (spec 3.1 #24)"},
    seed=107, preview={"az": -20.0, "el": 30.0, "lift": 1.0, "detail": ((0.9, 0.0, 0.0), -15.0, 15.0, 1.4)}))


# ----------------------------------------------------------------------------------------------- antenna_hga
def hga_geo(lod):
    root = Mesh("antenna_hga")
    box(root, (0.16, 0.22, 0.22), "mount", "titanium", "boom", M=geom.mat_t(0.08, 0, 0), chamfer=0.012)
    tube(root, [(0.16, 0, 0), (F.HGA_FOLD_X - 0.03, 0, 0)], 0.035, (16, 10, 6)[lod], "boom", "al_li", "boom")
    if lod < 2:
        box(root, (0.08, 0.14, 0.10), "clevis", "titanium", "boom", M=geom.mat_t(F.HGA_FOLD_X, 0, 0), chamfer=0.008)
    bm_ = Mesh("boom")
    tube(bm_, [(F.HGA_FOLD_X, 0, 0), (0.80, 0, 0)], 0.035, (16, 10, 6)[lod], "boom2", "al_li", "boom")
    az = Mesh("gimbal_az")
    if lod < 2:
        lathe(az, [(0.0, -0.06), (0.07, -0.06), (0.07, 0.06), (0.0, 0.06)], (16, 10)[lod], "azdrum", "titanium", "yoke",
              M=geom.chain(geom.mat_t(0.86, 0, 0), geom.mat_ry(math.pi / 2)))
    box(az, (0.05, 0.36, 0.05), "yoke_base", "titanium", "yoke", M=geom.mat_t(0.94, 0, 0), chamfer=0.006)
    for j, y in enumerate((-0.16, 0.16) if lod < 2 else ()):
        box(az, (0.16, 0.035, 0.05), f"yoke{j}", "titanium", "yoke", M=geom.mat_t(1.02, y, 0), chamfer=0.006)
    el = Mesh("gimbal_el")
    f = 0.36
    rr = 0.45
    n = (10, 6, 3)[lod]
    front = [(rr * k / n, (rr * k / n) ** 2 / (4 * f)) for k in range(n + 1)]
    back = [(r, z - 0.014) for r, z in front[::-1]]
    prof = [(0.0, front[0][1])] + front[1:] + [(rr + 0.01, front[-1][1] - 0.006)] + back[:-1] + [(0.0, back[-1][1])]
    prof = list(reversed(prof))
    Md = geom.chain(geom.mat_t(1.12, 0, 0), geom.mat_ry(math.pi / 2))
    lathe(el, prof, (48, 24, 8)[lod], "dish", "paint_white", "dish", M=Md, max_w=1.6,
          label=lambda r, z, dr, dz: "front" if dr < 0 or (dr == 0 and dz > 0) else "back")
    box(el, (0.08, 0.30, 0.06), "trunnion", "titanium", "yoke", M=geom.mat_t(1.06, 0, 0), chamfer=0.006)
    tip = np.array([1.12 + f, 0, 0])
    for k in range(3 if lod < 2 else 0):
        a = k * 2 * math.pi / 3 + 0.3
        rim = np.array([1.12 + rr ** 2 / (4 * f) - 0.01, 0.40 * math.cos(a), 0.40 * math.sin(a)])
        tube(el, [rim, tip - np.array([0.04, 0, 0])], 0.008, (6, 6, 4)[lod], f"strut{k}", "composite_black", "feed")
    if lod < 2:
        lathe(el, [(0.0, -0.05), (0.03, -0.05), (0.045, 0.03), (0.0, 0.03)], (16, 10)[lod], "horn", "paint_grey", "feed",
              M=geom.chain(geom.mat_t(*(tip - np.array([0.03, 0, 0]))), geom.mat_ry(-math.pi / 2)))
    children = [("boom", bm_, (F.HGA_FOLD_X, 0.0, 0.0)), ("gimbal_az", az, (0.86, 0.0, 0.0), "boom"),
                ("gimbal_el", el, (1.02, 0.0, 0.0), "gimbal_az")]
    mech = {"type": "two_axis_pointing", "author_state": "deployed, boresight +X (away from the host)",
            "angle_convention": "degrees, right-handed about 'axis' through 'pivot', Blender part frame; a piece's turn "
                                "applies after its logical parent's",
            "objects": {"boom": {"pivot": [F.HGA_FOLD_X, 0, 0], "axis": [0, 1, 0], "deployed_angle_deg": 0.0,
                                 "stowed_angle_deg": 90.0, "parent": None, "logical_parent": None,
                                 "note": "boom fold hinge: stowed, the outer boom points down (-Z) along the flank"},
                        "gimbal_az": {"parent": "boom", "logical_parent": "boom", "pivot": [0.86, 0, 0],
                                      "axis": [1, 0, 0], "range_deg": [-180, 180], "deployed_angle_deg": 0.0,
                                      "stowed_angle_deg": 0.0},
                        "gimbal_el": {"parent": "gimbal_az", "logical_parent": "gimbal_az", "pivot": [1.02, 0, 0],
                                      "axis": [0, 1, 0], "range_deg": [-100, 100], "deployed_angle_deg": 0.0,
                                      "stowed_angle_deg": 90.0,
                                      "note": "stowed: with the boom folded, the dish lies face-in against the flank"}},
            "boresight": [1, 0, 0]}
    nodes = [{"name": "node_attach", "pos": (0, 0, 0), "axis_z": (-1, 0, 0), "kind": "radial", "diameter": 0.5}]
    return Geo(root=root, children=children, nodes=nodes, mechanism=mech)


def hga_surface(s):
    dish = s.t("dish")
    front = dish & (s.N[:, 0] > 0.2)
    back = dish & ~front
    s.rough = np.where(front, 0.55, s.rough)
    restyle(s, back, "mli_silver")
    rr = np.hypot(s.y, s.z)
    s.groove(periodic(np.arctan2(s.z, s.y) * 0.25, 0.25 * 2 * math.pi / 12), 0.004, 0.001, back)
    s.groove(np.abs(rr - 0.30), 0.004, 0.001, back & (np.abs(rr - 0.30) < 0.01))
    s.text(s.y, s.z + 0.33, "RF HAZARD", 0.03, back, BLACK)
    yk = s.t("yoke", "boom")
    s.dots(np.hypot(periodic(s.x, 0.04), periodic(s.y + s.z, 0.04)), 0.005, 0.0012, s.t("yoke"))


register(PartSpec(
    id="antenna_hga", category="comms", budget_class="small", out_dir="Parts", tex=2048,
    build=hga_geo, surface=hga_surface, tags=TAGS, stack_role="radial",
    description="High-gain antenna, 0.9 m parabolic dish (f = 0.36 m) with a tripod feed on a 0.8 m boom with a "
                "fold hinge at 0.55 m ('boom' piece) and a two-axis gimbal: gimbal_az (axis along the boom) and "
                "gimbal_el (axis Y). Stowed, the dish lies face-in against the host's flank. Pointing ranges and the "
                "stowed pose in 'mechanism'.",
    shell={"paint_white": (0.004, 1800.0), "al_li": (0.003, 2700.0), "titanium": (0.004, 4500.0)},
    mass_override={"value_kg": 25.0, "method": "catalogue value (spec 3.1 #25)"},
    seed=108, preview={"az": 60.0, "el": 15.0, "lift": 0.8, "detail": ((1.25, 0.0, 0.0), 40.0, 10.0, 1.2)}))


# ----------------------------------------------------------------------------------------------- rcs_quad
def rcs_geo(lod):
    m = Mesh("rcs_quad")
    box(m, (0.06, 0.46, 0.46), "base", "titanium", "fitting", M=geom.mat_t(0.03, 0, 0), chamfer=0.01)
    box(m, (0.22, 0.30, 0.30), "housing", "paint_white", "housing", M=geom.mat_t(0.17, 0, 0), chamfer=0.025)
    markers = []
    for k, (dvec, nm) in enumerate(((np.array([0, 0, 1.0]), "up"), (np.array([0, 0, -1.0]), "dn"),
                                    (np.array([0, 1.0, 0]), "py"), (np.array([0, -1.0, 0]), "ny"))):
        base = np.array([0.20, 0, 0]) + dvec * 0.15
        small_bell(m, f"n_{nm}", base, dvec, 0.11, 0.036, 0.014, lod)
        ex = base + dvec * 0.11
        markers.append({"name": f"fx_rcs_{k}", "pos": tuple(ex), "axis_z": tuple(-dvec), "exhaust": list(map(float, dvec)),
                        "thrust_n": 220.0})
    nodes = [{"name": "node_attach", "pos": (0, 0, 0), "axis_z": (-1, 0, 0), "kind": "radial", "diameter": 0.5}]
    return Geo(root=m, nodes=nodes, markers=markers)


def rcs_surface(s):
    hs = s.t("housing")
    s.groove(np.abs(s.x - 0.17), 0.004, 0.001, hs & (np.abs(s.N[:, 0]) < 0.5) & (np.abs(s.x - 0.17) < 0.01))
    s.dots(np.hypot(np.abs(np.abs(s.y) - 0.12), np.abs(np.abs(s.z) - 0.12)), 0.006, 0.0015, hs & (s.N[:, 0] > 0.9))
    s.text(s.y, s.z, "RCS", 0.05, hs & (s.N[:, 0] > 0.9), BLACK)
    nz = s.t("nozzle")
    soot(s, nz, 0.3)
    for dvec in ((0, 0, 1), (0, 0, -1), (0, 1, 0), (0, -1, 0)):
        d = np.array(dvec, float)
        along = s.P @ d
        st = np.clip(1 - np.hypot(*(s.P - np.outer(along, d)).T[1:]) / 0.12, 0, 1) * (along > 0.14)
        s.tint(0.3 * st, hs, s2l((0.75, 0.68, 0.55)))


register(PartSpec(
    id="rcs_quad", category="rcs", budget_class="small", out_dir="Parts", tex=2048,
    build=rcs_geo, surface=rcs_surface, tags=TAGS, stack_role="radial",
    description="RCS quad, 0.4 m block: base plate and white housing with four 220 N thrusters firing +/-Z (up/down) "
                "and +/-Y (tangential); fx_rcs_0..3 at the nozzle exits with exhaust directions.",
    shell={"paint_white": (0.004, 2700.0), "titanium": (0.006, 4500.0), "niobium": (0.001, 8600.0)},
    mass_override={"value_kg": 20.0, "method": "catalogue value (spec 3.1 #26)"},
    seed=109, preview={"az": 60.0, "el": 15.0, "lift": 0.4, "detail": ((0.2, 0.0, 0.0), 50.0, 15.0, 0.8)}))
