"""3.7 m structures: mount_3m7_9 (aft skirt / thrust section, nine engines), interstage_3m7, fairing_3m7,
adapter_payload_3m7."""
import math
import numpy as np

from spatium_art import geom
from spatium_art.geom import Mesh, lathe, prism, box, fillet, circle2d, tube
from spatium_art.surface import s2l, PALETTE
from . import PartSpec, Geo, register, family as F
from .common import (BLACK, periodic, restyle, rivet_ring, rivet_columns, hatch, triangle_mark, streaks, soot)

R, W = F.R, F.WALL
TAGS = ["shell", "plate", "shield", "boot", "holddown", "umb", "raceway", "frame", "sep", "pusher", "half", "base",
        "cone", "clamp", "vent"]


def engine_positions():
    pos = [(0.0, 0.0)]
    for k in range(F.N_RING):
        a = k * 2 * math.pi / F.N_RING + math.pi / F.N_RING
        pos.append((F.ENGINE_RING_R * math.cos(a), F.ENGINE_RING_R * math.sin(a)))
    return pos


def raceway_segment(m, z0, z1, lod, key="raceway"):
    yb = R - 0.004
    sec = [(-0.13, yb), (0.13, yb), (0.13, yb + 0.03), (0.11, yb + 0.115), (-0.11, yb + 0.115), (-0.13, yb + 0.03)]
    sec = fillet(sec, [0, 0, 0.0, 0.025, 0.025, 0.0], max(1, F.FIL[lod]), closed=True)
    prism(m, sec, z0, z1, key, "paint_white", "raceway", max_w=1.0)


# ----------------------------------------------------------------------------------------------- mount
def mount_geo(lod):
    H = F.MOUNT_H
    m = Mesh("mount")
    seg = F.SEG[lod]
    prof = [(R - 0.07, 0.0), (R, 0.0), (R, H), (R - W, H), (R - W, 0.05), (R - 0.07, 0.05)]
    if lod == 0:
        prof = prof[:2] + [(R, 0.30), (R + 0.006, 0.31), (R + 0.006, 0.37), (R, 0.38)] + prof[2:]
    lathe(m, fillet(prof, [0, 0.008] + [0] * (len(prof) - 2), F.FIL[lod], closed=True), seg, "skirt", "paint_white",
          "shell", closed=True, density=lambda rmin, rmax, kind: 0.6 if rmax < R - W + 1e-3 else 1.0)
    # top closure: thrust-structure upper plate
    lathe(m, [(0.0, H - 0.09), (R - W - 0.002, H - 0.09), (R - W - 0.002, H - 0.03), (0.0, H - 0.03)], (64, 32, 16)[lod],
          "topplate", "al_li", "plate", density=0.35)
    # aft heat shield with nine engine openings
    hz = F.HEATSHIELD_Z
    holes = [circle2d(0.40, (24, 12)[lod], x, y) for x, y in engine_positions()] if lod < 2 else []
    prism(m, circle2d(R - W - 0.002, (96, 48, 24)[lod]), hz - 0.06, hz, "shield", "blanket_aft", "shield",
          holes=holes, max_w=3.0)
    # flexible engine boots hanging from the openings
    for k, (x, y) in enumerate(engine_positions() if lod < 2 else []):
        prof_b = [(0.275, hz - 0.22), (0.40, hz - 0.06), (0.388, hz - 0.06), (0.263, hz - 0.22)]
        lathe(m, prof_b, (24, 12)[lod], f"boot{k}", "ablative_tan", "boot", M=geom.mat_t(x, y, 0.0), closed=True,
              density=0.7)
    # hold-down fittings (inside the skirt, flush with the bottom plane) at 45 deg
    for k in range(4 if lod < 2 else 0):
        a = math.pi / 4 + k * math.pi / 2
        M = geom.chain(geom.mat_rz(a), geom.mat_t(R - W - 0.16, 0, 0.22))
        box(m, (0.32, 0.30, 0.44), f"hd{k}", "stainless", "holddown", M=M, chamfer=0.015, density=0.8)
    # T-0 umbilical plate + raceway on +Y
    box(m, (0.62, 0.10, 0.75), "umb", "paint_grey", "umb", M=geom.mat_t(0, R + 0.02, 0.95), chamfer=0.02)
    raceway_segment(m, 1.33, H - 0.04, lod)
    if lod < 2:
        for k, a in enumerate((math.radians(-35), math.radians(-145))):  # aft vents (louvred boxes)
            M = geom.chain(geom.mat_rz(a), geom.mat_t(R - 0.01, 0, 1.75))
            box(m, (0.06, 0.42, 0.28), f"vent{k}", "paint_grey", "vent", M=M, chamfer=0.01)
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 3.7,
         "note": "vehicle bottom plane; seats on pad_mount node_vehicle via the four hold-down fittings"},
        {"name": "node_stack_top", "pos": (0, 0, H), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 3.7},
    ]
    for k, (x, y) in enumerate(engine_positions()):
        nodes.append({"name": f"node_engine_{k}", "pos": (x, y, F.ENGINE_PLANE), "axis_z": (0, 0, -1), "kind": "engine", "diameter": 1.25,
                      "note": "engine gimbal interface; engine hangs along -Z" + (" (centre)" if k == 0 else "")})
    return Geo(root=m, nodes=nodes)


def mount_surface(s):
    H = F.MOUNT_H
    sh = s.t("shell")
    skin = sh & (s.r > R - 0.004) & (np.abs(s.N[:, 2]) < 0.75)
    inner = sh & ~skin
    restyle(s, inner, "al_li")
    a = s.arc(R, -math.pi / 2)
    # skirt: stringer rivets, panel seams, bolt rows top & bottom, access doors, markings
    rivet_columns(s, skin & (s.z > 0.45) & (s.z < H - 0.12), R, 0.235, 0.45, H - 0.15, 0.055)
    rivet_ring(s, skin, R, H - 0.045, 0.06, radius=0.0075, height=0.0012)
    rivet_ring(s, skin, R, 0.42, 0.05)
    for th in np.arange(0, 2 * math.pi, math.pi / 3) + 0.2:
        d = np.abs(s.arc(R, th))
        s.groove(d, 0.004, 0.0008, skin & (d < 0.02) & (s.z > 0.4))
    s.groove(np.abs(s.z - 1.40), 0.004, 0.0008, skin & (np.abs(s.z - 1.40) < 0.02))
    for th, zc, lab in ((math.radians(-70), 1.3, "ENG ACCESS 1"), (math.radians(-110), 1.3, "ENG ACCESS 2"),
                        (math.radians(160), 1.6, "HYD 3"), (math.radians(20), 1.6, "HYD 4")):
        hatch(s, skin, s.arc(R, th), s.z - zc, 0.55, 0.5, label=lab)
    s.text(a, s.z - 2.12, "STAGE 1 AFT", 0.09, skin, BLACK)
    for q, lab in enumerate(("I", "II", "III", "IV")):
        th = -math.pi / 2 + q * math.pi / 2
        s.text(s.arc(R, th + 0.05), s.z - (H - 0.30), lab, 0.09, skin, BLACK)
        triangle_mark(s, skin, s.arc(R, th), s.z - (H - 0.16), 0.07, BLACK, down=False)
    # black aft band (thermal protection paint) and plume soot rising from the bottom edge
    band = skin & (s.z < 0.40)
    restyle(s, band, "paint_black")
    s.groove(np.abs(s.z - 0.34), 0.004, 0.0008, skin & (np.abs(s.z - 0.34) < 0.02))
    soot(s, skin, np.clip((0.9 - s.z) / 0.9, 0, 1) ** 2 * 0.35 * (0.6 + 0.8 * s.noise((1.5, 1.5, 0.6), 3, 9)))
    streaks(s, skin & (s.z > 0.4), 0.10, seed=4)
    # heat shield blanket: quilted pillows with stitched seams, sooty
    shield = s.t("shield")
    q = 0.16
    du, dv = periodic(s.x, q), periodic(s.y, q)
    pillow = (1 - (du / (q / 2)) ** 2) * (1 - (dv / (q / 2)) ** 2)
    bottom = shield & (s.N[:, 2] < -0.5)
    s.height += np.where(bottom, 0.006 * np.sqrt(np.clip(pillow, 0, 1)), 0).astype(np.float32)
    s.groove(np.minimum(du, dv), 0.004, 0.002, bottom, darken=0.3)
    stitch = np.minimum(du, dv) < 0.004
    s.tint(np.where(stitch & bottom, 0.25, 0), bottom, (0.8, 0.78, 0.75))
    soot(s, shield, 0.25 + 0.45 * s.noise(0.9, 4, 5))
    boot = s.t("boot")
    s.height += np.where(boot, 0.008 * np.cos(2 * math.pi * s.z / 0.032), 0).astype(np.float32)
    soot(s, boot, 0.35 + 0.4 * s.noise(2.0, 3, 6))
    for x, y in engine_positions():  # soot rings around each opening
        d = np.hypot(s.x - x, s.y - y)
        soot(s, bottom, np.clip(1 - (d - 0.40) / 0.25, 0, 1) * 0.45)
    # hold-down fittings: stainless with bolts, umbilical plate with connector outlines
    hd = s.t("holddown")
    s.dots(np.hypot(periodic(s.z, 0.08), periodic(s.x + s.y, 0.08)), 0.012, 0.003, hd & (np.abs(s.N[:, 2]) < 0.4))
    umb = s.t("umb")
    face = umb & (s.N[:, 1] > 0.9)
    for cx, cz, rr in ((-0.15, 1.12, 0.09), (0.12, 1.12, 0.07), (-0.12, 0.80, 0.06), (0.15, 0.78, 0.10)):
        d = np.hypot(s.x - cx, s.z - cz)
        s.groove(np.abs(d - rr), 0.006, 0.003, face & (d < rr + 0.02), darken=0.5)
        s.paint((d < rr * 0.8).astype(np.float32), face, PALETTE["stainless"][0], 0.35, 1.0)
    s.text(s.x, s.z - 0.47 - 0.95 + 0.95, "T-0", 0.06, face & (s.z > 0.4) & (s.z < 0.6), BLACK)
    vent = s.t("vent")
    s.groove(periodic(s.z, 0.035), 0.012, 0.004, vent & (np.abs(s.N[:, 2]) < 0.3) & (s.r > R + 0.015), darken=0.7)
    rw = s.t("raceway")
    s.groove(periodic(s.z, 1.2, 0.04), 0.005, 0.001, rw)
    plate = s.t("plate")
    s.groove(periodic(np.hypot(s.x, s.y), 0.3), 0.01, 0.004, plate & (s.N[:, 2] > 0.5))


register(PartSpec(
    id="mount_3m7_9", category="structure", budget_class="structure", out_dir="Parts", tex=4096,
    build=mount_geo, surface=mount_surface, tags=TAGS,
    description="First-stage aft skirt / thrust section: nine engine positions (centre + ring of eight at "
                "r = 1.28 m) at the engine plane z = 1.60, quilted aft heat-shield blanket with flexible engine "
                "boots, four hold-down fittings at 45 deg, T-0 umbilical plate and raceway on +Y.",
    shell={"paint_white": (0.006, 2700.0), "al_li": (0.006, 2700.0), "blanket_aft": (0.03, 400.0),
           "ablative_tan": (0.01, 1200.0), "stainless": (0.02, 8000.0), "paint_grey": (0.004, 2700.0)},
    extra_mass=[(1450.0, (0.0, 0.0, 1.9), "octaweb thrust structure (internal, not modelled)")],
    seed=31, preview={"az": 35.0, "el": -16.0, "lift": 3.5, "detail": ((0.0, -0.5, 0.3), 15.0, -38.0, 3.6)}))


# ----------------------------------------------------------------------------------------------- interstage
def interstage_geo(lod):
    H = F.INTERSTAGE_H
    m = Mesh("is")
    seg = F.SEG[lod]
    prof = [(R - W, 0.0), (R, 0.0), (R, H - 0.10), (R - 0.004, H - 0.095), (R - 0.004, H - 0.005), (R, H),
            (R - 0.07, H), (R - 0.07, H - 0.12), (R - W, H - 0.14)]
    prof = fillet(prof, [0, 0.008, 0, 0, 0, 0.004, 0, 0, 0], F.FIL[lod], closed=True)
    lathe(m, prof, seg, "shell", "composite_black", "shell", closed=True,
          density=lambda rmin, rmax, kind: 0.6 if rmax < R - W + 1e-3 else 1.0)
    # internal ring frames
    for k, zf in enumerate((1.2, 2.5, 3.8) if lod < 2 else ()):
        lathe(m, [(R - W - 0.07, zf - 0.03), (R - W + 0.002, zf - 0.03), (R - W + 0.002, zf + 0.03), (R - W - 0.07, zf + 0.03)],
              (64, 32, 16)[lod], f"frame{k}", "al_li", "frame", closed=True, density=0.5)
    # separation pushers on the top inner ledge
    if lod < 2:
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            x, y = (R - 0.12) * math.cos(a), (R - 0.12) * math.sin(a)
            lathe(m, fillet([(0.0, H - 0.40), (0.06, H - 0.40), (0.06, H - 0.14), (0.035, H - 0.10), (0.0, H - 0.10)],
                            [0, 0.01, 0.01, 0, 0], 1), (24, 16)[lod], f"push{k}", "stainless", "pusher",
                  M=geom.mat_t(x, y, 0.0), density=0.6)
    raceway_segment(m, 0.04, H - 0.40, lod)
    if lod < 2:
        for k, a in enumerate((math.radians(-50), math.radians(130))):
            M = geom.chain(geom.mat_rz(a), geom.mat_t(R - 0.01, 0, 2.2))
            box(m, (0.05, 0.36, 0.22), f"vent{k}", "paint_grey", "vent", M=M, chamfer=0.01)
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 3.7},
        {"name": "node_stack_top", "pos": (0, 0, H), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 3.7,
         "note": "separation plane (decoupler)"},
    ]
    return Geo(root=m, nodes=nodes)


def interstage_surface(s):
    H = F.INTERSTAGE_H
    sh = s.t("shell")
    skin = sh & (s.r > R - 0.006) & (np.abs(s.N[:, 2]) < 0.75)
    inner = sh & ~skin
    a = s.arc(R, -math.pi / 2)
    # white band with roll pattern (black/white quadrant checker) under the separation ring
    band = skin & (s.z > H - 1.25) & (s.z < H - 0.40)
    restyle(s, band, "paint_white")
    quad = ((np.floor((s.th + math.pi) / (math.pi / 2)) % 2) == 0) & (s.z > H - 0.85)
    restyle(s, band & quad, "paint_black")
    sep = skin & (s.z > H - 0.10)
    restyle(s, sep, "al_li")
    rivet_ring(s, sep, R, H - 0.05, 0.05, radius=0.007, height=0.0012)
    s.groove(np.abs(s.z - (H - 0.10)), 0.005, 0.0015, skin & (np.abs(s.z - (H - 0.10)) < 0.02), darken=0.6)
    # composite: ply drop lines, fastener rows at frames, tape seams
    for zf in (1.2, 2.5, 3.8):
        rivet_ring(s, skin, R, zf, 0.07, radius=0.006, height=0.0008)
    s.groove(np.abs(s.z - 0.06), 0.004, 0.001, skin & (np.abs(s.z - 0.06) < 0.02))
    rivet_ring(s, skin, R, 0.035, 0.06, radius=0.007, height=0.0012)
    for th in np.arange(0, 2 * math.pi, math.pi / 2) + 0.3:
        d = np.abs(s.arc(R, th))
        s.bead(d, 0.03, 0.0004, skin & (d < 0.03) & ~band)
    comp = skin & ~band & ~sep
    s.rough = np.where(comp, s.rough + 0.10 * (s.noise((0.8, 0.8, 4.0), 3, 8) - 0.5), s.rough)
    s.text(a, s.z - 2.7, "INTERSTAGE", 0.11, comp, PALETTE["paint_white"][0])
    s.text(a, s.z - 2.52, "NO STEP", 0.05, comp, PALETTE["paint_white"][0])
    for th, zc, lab in ((math.radians(-25), 1.8, "ACCESS 3A"), (math.radians(200), 1.8, "ACCESS 3B")):
        hatch(s, skin, s.arc(R, th), s.z - zc, 0.6, 0.5, label=None)
        s.text(s.arc(R, th), s.z - zc - 0.32, lab, 0.035, skin, PALETTE["paint_white"][0])
    restyle(s, inner, "composite_black")
    s.rough = np.where(inner, s.rough + 0.15, s.rough)
    strg = periodic(s.arc(R - W, 0), 0.30)
    s.bead(strg, 0.035, 0.003, inner & (strg < 0.03) & (np.abs(s.N[:, 2]) < 0.5))
    vent = s.t("vent")
    s.groove(periodic(s.z, 0.03), 0.010, 0.004, vent & (s.r > R + 0.01) & (np.abs(s.N[:, 2]) < 0.3), darken=0.7)
    rw = s.t("raceway")
    s.groove(periodic(s.z, 1.2, 0.04), 0.005, 0.001, rw)
    streaks(s, comp, 0.06, seed=6, dark=(1.15, 1.15, 1.15))


register(PartSpec(
    id="interstage_3m7", category="structure", budget_class="structure", out_dir="Parts", tex=4096,
    build=interstage_geo, surface=interstage_surface, tags=TAGS,
    description="5 m carbon-composite interstage / decoupler: black composite with a white band and roll-pattern "
                "quadrants, aluminium separation ring at the top (node_stack_top = separation plane), four "
                "pneumatic pushers, internal ring frames, vents, raceway on +Y. Encloses engine_vacuum.",
    shell={"composite_black": (0.012, 1600.0), "paint_white": (0.012, 1600.0), "al_li": (0.008, 2700.0),
           "stainless": (0.004, 8000.0), "paint_grey": (0.004, 2700.0)},
    seed=41, preview={"portrait": True, "az": 30.0, "el": 16.0,
                      "detail": ((0.0, -R, F.INTERSTAGE_H - 0.6), 20.0, 8.0, 3.2)}))


# ----------------------------------------------------------------------------------------------- fairing
def ogive_profile(n, z0, H, R0, rn=0.30, ncap=4):
    """Cylinder + tangent ogive, blunted by a sphere of radius rn tangent to the ogive; the tip lands at H."""
    Ht = H
    for _ in range(6):  # the blunt nose is shorter than the sharp ogive: stretch until the tip sits at H
        L = Ht - z0
        zc = z0 + 0.42 * L
        rho = (R0 * R0 + (Ht - zc) ** 2) / (2 * R0)
        tip = zc + math.sqrt((rho - rn) ** 2 - (rho - R0) ** 2) + rn
        Ht += H - tip
    H = Ht
    L = H - z0
    zc = z0 + 0.42 * L                    # cylindrical section, then tangent ogive
    Lo = H - zc
    rho = (R0 * R0 + Lo * Lo) / (2 * R0)
    co = np.array([R0 - rho, zc])         # ogive circle centre (tangent to the cylinder at zc)
    zs = zc + math.sqrt((rho - rn) ** 2 - (rho - R0) ** 2)
    cs = np.array([0.0, zs])
    tp = co + (cs - co) * rho / (rho - rn)  # tangent point of the blunting sphere
    pts = [(R0, z0), (R0, zc)]
    for k in range(1, n + 1):
        z = zc + (tp[1] - zc) * k / n
        pts.append((math.sqrt(max(rho * rho - (z - zc) ** 2, 0)) + R0 - rho, z))
    a0 = math.atan2(tp[1] - zs, tp[0])
    for k in range(1, ncap):
        a = a0 + (math.pi / 2 - a0) * k / ncap
        pts.append((rn * math.cos(a), zs + rn * math.sin(a)))
    pts.append((0.0, zs + rn))
    return pts


def fairing_geo(lod):
    H, B = F.FAIRING_H, F.FAIRING_BASE_H
    m = Mesh("fairing")
    seg = F.SEG[lod]
    # base ring (stays with the stage): node_stack_bottom / payload node_stack_top
    lathe(m, fillet([(R - 0.10, 0.0), (R, 0.0), (R, B), (R - 0.10, B)], [0, 0.006, 0.0, 0], F.FIL[lod], closed=True),
          (64, 32, 16)[lod], "base", "al_li", "base", closed=True)
    halves = []
    outer = ogive_profile((16, 10, 4)[lod], B + 0.004, H, R, ncap=(4, 3, 2)[lod])
    t = 0.035
    top = outer[-1][1]
    inner = [(R - t, outer[0][1])]
    for i in range(1, len(outer) - 1):  # true normal offset: the inner surface stays monotonic in z
        (r0, z0_), (r1, z1_) = outer[i - 1], outer[i + 1]
        tr, tz = r1 - r0, z1_ - z0_
        ln = math.hypot(tr, tz)
        inner.append((outer[i][0] - t * tz / ln, outer[i][1] + t * tr / ln))
    inner = [p for p in inner if p[0] > 0.02]
    inner = inner[:2] + inner[2:][::2] + [(0.0, top - t)]
    prof = outer + list(reversed(inner))
    rad = [0.006] + [0] * (len(prof) - 2) + [0]
    for name, a0 in (("fairing_half_a", -math.pi / 2), ("fairing_half_b", math.pi / 2)):
        hm = Mesh(name)
        zc = B + 0.42 * (H - B)
        lab = lambda r, z, dr, dz, zc=zc: ("out" if dz > 0 or (dz == 0 and dr > 0) else "in",
                                           "cyl" if z < zc else "nose")
        lathe(hm, prof, seg // 2, "shell", "paint_white", "half", closed=True, arc=(a0, a0 + math.pi), max_w=3.2,
              label=lab)
        if lod < 2:  # separation rails along both seam edges (inside), stiffening the split line
            for e, ang in enumerate((a0 + 0.03, a0 + math.pi - 0.03)):
                c, sn = math.cos(ang), math.sin(ang)
                zt = B + 0.42 * (H - B)
                geom.beam(hm, ((R - 0.06) * c, (R - 0.06) * sn, B + 0.05), ((R - 0.06) * c, (R - 0.06) * sn, zt), 0.05, 0.05,
                          f"rail{e}", "al_li", "sep", chamfer=0.006, density=0.5)
        sx = 1.0 if a0 < 0 else -1.0
        halves.append((name, hm, (sx * R, 0.0, B)))
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 3.7},
        {"name": "node_stack_top", "pos": (0, 0, B), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 3.7,
         "note": "payload interface inside the fairing (on the base ring)"},
    ]
    return Geo(root=m, children=halves, nodes=nodes)


def fairing_surface(s):
    H, B = F.FAIRING_H, F.FAIRING_BASE_H
    half = s.t("half")
    nr = (s.N[:, 0] * s.x + s.N[:, 1] * s.y) / np.maximum(s.r, 1e-6) + s.N[:, 2] * 0.3
    seamface = half & (np.abs(s.x) < 0.05) & (np.abs(s.N[:, 0]) > 0.9)
    outside = half & (nr > 0.2) & ~seamface
    inner = half & ~outside & ~seamface
    # inside: acoustic blankets (quilted off-white), composite edges
    restyle(s, inner, "blanket_aft")
    q = 0.30
    pil = (1 - (periodic(s.z, q) / (q / 2)) ** 2) * (1 - (periodic(s.arc(R, 0), q) / (q / 2)) ** 2)
    s.height += np.where(inner, 0.008 * np.sqrt(np.clip(pil, 0, 1)), 0).astype(np.float32)
    restyle(s, seamface, "composite_black")
    zc = B + 0.42 * (H - B)
    # outside: split line paint, frangible joint rivets, vent holes, panel lines, markings
    d_seam = np.abs(s.x)
    s.groove(d_seam, 0.006, 0.002, outside & (d_seam < 0.02), darken=0.6)
    s.dots(np.hypot(d_seam - 0.03, periodic(s.z, 0.06)), 0.005, 0.0008, outside & (d_seam < 0.05))
    s.dots(np.hypot(d_seam + 0.0 - 0.03, periodic(s.z, 0.06)), 0.005, 0.0008, outside & (d_seam < 0.05))
    s.groove(np.abs(s.z - zc), 0.005, 0.001, outside & (np.abs(s.z - zc) < 0.02))
    s.groove(np.abs(s.z - (B + 0.08)), 0.005, 0.001, outside & (np.abs(s.z - (B + 0.08)) < 0.02))
    rivet_ring(s, outside, R, B + 0.04, 0.05)
    for th in (-0.9, 0.9, math.pi - 0.9, math.pi + 0.9):
        d = np.abs(s.arc(R, th))
        s.groove(d, 0.004, 0.0008, outside & (d < 0.02) & (s.z < zc))
    a = s.arc(R, -math.pi / 2)
    for k, zv in enumerate((B + 0.7, B + 1.0)):  # acoustic vents (small round ports)
        d = np.hypot(periodic(a, 0.6, 0.3), s.z - zv)
        s.groove(np.abs(d - 0.03), 0.006, 0.002, outside & (d < 0.05) & (np.abs(a) < 1.6), darken=0.4)
        s.paint((d < 0.026).astype(np.float32), outside & (np.abs(a) < 1.6), PALETTE["paint_dark"][0], 0.6)
    s.text(a, s.z - (zc - 1.1), "PAYLOAD FAIRING", 0.12, outside, BLACK)
    s.text(a, s.z - (zc - 1.32), "DANGER - PYROTECHNIC SEPARATION", 0.045, outside, BLACK)
    for side in (1, -1):
        s.text(s.y * side, s.z - (B + 0.30), "HINGE", 0.04, outside & (s.x * side > R - 0.2), BLACK)
    base = s.t("base")
    rivet_ring(s, base, R, B / 2, 0.045, radius=0.0075, height=0.0012)
    streaks(s, outside, 0.05, seed=7)
    s.rough = np.where(outside & (s.z > zc), s.rough - 0.04, s.rough)


register(PartSpec(
    id="fairing_3m7", category="structure", budget_class="structure", out_dir="Parts", tex=4096,
    build=fairing_geo, surface=fairing_surface, tags=TAGS,
    description="Ogive payload fairing, 9 m: aluminium base ring (root object, stays with the stage) and two "
                "composite halves fairing_half_a (+X) / fairing_half_b (-X) split on the YZ plane; each half's "
                "pivot is its hinge line at the base (x = +/-1.85 m, z = 0.30 m, hinge axis along Y).",
    shell={"paint_white": (0.025, 1600.0), "al_li": (0.012, 2700.0)},
    extra_mass=[(220.0, (0.0, 0.0, 3.2), "acoustic blankets, separation system")],
    seed=51, preview={"portrait": True, "az": 35.0, "el": 14.0, "detail": ((0.0, -R, 1.6), 25.0, 6.0, 3.2)}))


# ----------------------------------------------------------------------------------------------- adapter
def adapter_geo(lod):
    H = F.ADAPTER_H
    m = Mesh("adapter")
    seg = F.SEG[lod]
    r2 = F.R_25
    prof = [(R - 0.08, 0.0), (R, 0.0), (R, 0.08), (R - 0.04, 0.10), (r2 + 0.04, H - 0.14), (r2, H - 0.10), (r2, H),
            (r2 - 0.06, H), (r2 - 0.06, H - 0.10), (R - 0.08, 0.10)]
    prof = fillet(prof, [0, 0.006, 0.0, 0.02, 0.02, 0.0, 0.004, 0, 0, 0], F.FIL[lod], closed=True)
    lathe(m, prof, seg, "shell", "al_li", "cone", closed=True,
          density=lambda rmin, rmax, kind: 0.6 if kind == "A" and rmin < 1.2 else 1.0)
    # separation clamp band at the top interface
    lathe(m, fillet([(r2 - 0.004, H - 0.085), (r2 + 0.022, H - 0.08), (r2 + 0.022, H - 0.02), (r2 - 0.004, H - 0.015)],
                    [0, 0.004, 0.004, 0], F.FIL[lod], closed=True), seg, "clamp", "stainless", "clamp", closed=True)
    nodes = [
        {"name": "node_stack_bottom", "pos": (0, 0, 0), "axis_z": (0, 0, -1), "kind": "stack", "diameter": 3.7},
        {"name": "node_stack_top", "pos": (0, 0, H), "axis_z": (0, 0, 1), "kind": "stack", "diameter": 2.5},
    ]
    return Geo(root=m, nodes=nodes)


def adapter_surface(s):
    H = F.ADAPTER_H
    cone = s.t("cone")
    nz = s.N[:, 2]
    outer = cone & (nz > 0.2) & (s.z > 0.09) & (s.z < H - 0.11)
    # machined isogrid: triangular rib pattern on the cone (outer face), primer-green-free bare aluminium
    h = 0.19  # isogrid rib spacing: three families of lines at 0 / +60 / -60 deg -> equilateral pockets
    a = s.arc(1.0, 0.0) * s.r
    zz = s.z
    s60, c60 = math.sin(math.pi / 3), math.cos(math.pi / 3)
    rib = np.minimum(np.minimum(periodic(zz, h), periodic(a * s60 + zz * c60, h)), periodic(-a * s60 + zz * c60, h))
    pocket = np.clip((rib - 0.012) / 0.01, 0, 1)
    s.height -= np.where(outer, 0.004 * pocket, 0).astype(np.float32)
    s.cavity *= np.where(outer, 1 - 0.25 * pocket, 1).astype(np.float32)
    s.rough = np.where(outer & (pocket > 0.5), s.rough + 0.10, s.rough)
    s.tint(np.where(outer & (pocket > 0.5), 0.12, 0), outer, s2l((0.8, 0.82, 0.86)))
    rivet_ring(s, cone & (np.abs(nz) < 0.3), R, 0.04, 0.05, radius=0.007, height=0.0012)
    rivet_ring(s, cone & (np.abs(nz) < 0.3), F.R_25, H - 0.11, 0.05, radius=0.006)
    s.text(s.arc(R, -math.pi / 2) * 0.85, s.z - 0.55, "PAF 2500", 0.06, outer & (np.abs(s.arc(1.0, -math.pi / 2)) < 0.4), BLACK)
    cl = s.t("clamp")
    s.groove(periodic(s.arc(F.R_25, 0.3), F.R_25 * math.pi / 2), 0.012, 0.004, cl, darken=0.6)
    s.dots(np.hypot(periodic(s.arc(F.R_25, 0.0), 0.08), s.z - (H - 0.05)), 0.008, 0.002, cl & (np.abs(nz) < 0.3))


register(PartSpec(
    id="adapter_payload_3m7", category="adapter", budget_class="adapter", out_dir="Parts", tex=2048,
    build=adapter_geo, surface=adapter_surface, tags=TAGS,
    description="Payload adapter, 3.7 m to 2.5 m, 1.2 m tall: machined aluminium grid-stiffened cone (ribs with diagonals) with bolted "
                "flanges and a separation clamp band at the 2.5 m interface.",
    shell={"al_li": (0.006, 2700.0), "stainless": (0.004, 8000.0)},
    seed=61, preview={"az": 30.0, "el": 22.0, "detail": ((0.0, -1.5, 0.7), 20.0, 18.0, 2.0)}))
