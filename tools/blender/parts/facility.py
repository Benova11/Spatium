"""Launch-pad facility pieces: pad_mount, pad_tower, pad_apron.

All three share one frame: origin = pad centre on the apron surface (z = 0), vehicle axis = +Z through the
origin, umbilical tower on +Y, flame trench exhausting towards +X, transporter rails approaching from -Y.
So the three FBXs assemble with identity transforms; the vehicle's bottom plane sits on pad_mount
node_vehicle.
"""
import math
import numpy as np

from spatium_art import geom
from spatium_art.geom import Mesh, lathe, prism, box, beam, tube, fillet, fillet3d, circle2d, rounded_rect2d
from spatium_art.surface import s2l, PALETTE
from . import PartSpec, Geo, register, family as F
from .common import BLACK, YELLOW, periodic, restyle, streaks, soot

TAGS = ["pole", "deck", "leg", "clamp", "jaw", "tsm", "pipe", "rail", "grate", "member", "core", "floor", "arm", "mast",
        "apron", "trench", "deflector", "sleeper", "tray", "hole"]
WHITE = PALETTE["paint_white"][0]


def handrail(m, pts, key, lod, h=1.1):
    """Simple two-bar handrail with posts along a polyline at deck level."""
    sides = (8, 6, 4)[lod]
    for k, (a, b) in enumerate(zip(pts[:-1], pts[1:])):
        a, b = np.array(a, float), np.array(b, float)
        L = np.linalg.norm(b - a)
        for zz in (h, h * 0.5):
            tube(m, [a + (0, 0, zz), b + (0, 0, zz)], 0.025, sides, f"{key}{k}h{zz:.2f}", "paint_yellow", "pipe",
                 density=0.3)
        n = max(1, int(L / 2.0))
        for i in range(n + 1):
            p = a + (b - a) * i / n
            tube(m, [p, p + (0, 0, h)], 0.025, sides, f"{key}{k}p{i}", "paint_yellow", "pipe", density=0.3)


# ----------------------------------------------------------------------------------------------- pad_mount
CLAMP_R = 2.95  # clamp hinge radius on the deck


def clamp_mesh(name, a, lod):
    """Hold-down clamp in pad space, hinge at (CLAMP_R, 0, deck + 0.25) rotated by angle a."""
    m = Mesh(name)
    T = F.PAD_TABLE_TOP
    Rz = geom.mat_rz(a)
    box(m, (0.70, 0.62, 0.42), "base", "steel_painted", "clamp", M=geom.chain(Rz, geom.mat_t(CLAMP_R + 0.12, 0, T + 0.21)),
        chamfer=0.03)
    # arm reaching inward to the hold-down fitting at r = 1.64, seat at the vehicle bottom plane
    r_fit = F.R - F.WALL - 0.16
    p0 = np.array([CLAMP_R, 0.0, T + 0.30])
    p1 = np.array([r_fit + 0.10, 0.0, F.VEHICLE_Z - 0.16])
    R3 = Rz[:3, :3]
    beam(m, R3 @ p0, R3 @ p1, 0.34, 0.30, "arm", "steel_painted", "clamp", chamfer=0.025)
    box(m, (0.40, 0.36, 0.16), "jaw", "stainless", "jaw", M=geom.chain(Rz, geom.mat_t(r_fit, 0, F.VEHICLE_Z - 0.08)),
        chamfer=0.015)
    if lod < 2:
        # hydraulic release cylinder
        q0 = np.array([CLAMP_R + 0.35, 0.0, T + 0.42])
        q1 = np.array([CLAMP_R - 0.55, 0.0, T + 0.62])
        tube(m, [R3 @ q0, R3 @ q1], 0.07, (12, 8)[lod], "cyl", "paint_grey", "clamp", density=0.6)
        tube(m, [R3 @ q1, R3 @ (q1 + (q1 - q0) * 0.35)], 0.035, (12, 8)[lod], "rod", "stainless", "clamp", density=0.6)
    pivot = tuple(R3 @ np.array([CLAMP_R, 0.0, T + 0.25]))
    return m, pivot


def pad_mount_geo(lod):
    m = Mesh("pad_mount")
    T = F.PAD_TABLE_TOP
    hole = circle2d(F.FLAME_HOLE_R, (64, 32, 16)[lod])
    half = 8.0
    outer = rounded_rect2d(2 * half, 2 * half, 0.4, (2, 1, 0)[lod])
    # steel deck plate on a concrete table
    prism(m, outer, T - 0.12, T, "deck", "steel_painted", "deck", holes=[list(reversed(hole))], max_w=8.0)
    prism(m, rounded_rect2d(2 * half - 0.3, 2 * half - 0.3, 0.3, (2, 1, 0)[lod]), T - 1.6, T - 0.12, "table",
          "concrete", "deck", holes=[list(reversed(circle2d(F.FLAME_HOLE_R + 0.05, (64, 32, 16)[lod])))], max_w=8.0)
    for k, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        box(m, (3.0, 3.0, T - 1.6), f"leg{k}", "concrete", "leg", M=geom.mat_t(sx * 6.3, sy * 6.3, (T - 1.6) / 2),
            chamfer=0.08, density=0.6)
    # deluge ring around the opening with water spray nozzles
    ring_r = F.FLAME_HOLE_R + 1.15  # outside the clamp bases
    tor = [(ring_r + 0.16 * math.cos(t), T + 0.20 + 0.16 * math.sin(t)) for t in
           np.linspace(-math.pi / 2, 1.5 * math.pi, (12, 8, 6)[lod], endpoint=False)]
    lathe(m, tor, (96, 48, 24)[lod], "deluge", "galvanised", "pipe", closed=True, max_w=4.0)
    if lod < 2:
        for k in range((24, 12)[lod]):
            a = k * 2 * math.pi / (24, 12)[lod]
            c, s = math.cos(a), math.sin(a)
            tube(m, [((ring_r - 0.10) * c, (ring_r - 0.10) * s, T + 0.24), ((ring_r - 0.36) * c, (ring_r - 0.36) * s, T + 0.30)],
                 0.045, (8, 6)[lod], f"noz{k}", "galvanised", "pipe", density=0.5)
    # tail service mast (+Y) with T-0 umbilical carrier reaching the aft-skirt plate
    tsm_y = 4.6
    box(m, (1.6, 1.4, 4.2), "tsm", "steel_painted", "tsm", M=geom.mat_t(0, tsm_y, T + 2.1), chamfer=0.04)
    box(m, (0.8, 2.4, 0.7), "tsm_arm", "steel_painted", "tsm",
        M=geom.mat_t(0, F.R + 0.08 + 1.2 + 0.02, F.VEHICLE_Z + 0.95), chamfer=0.03)
    if lod < 2:
        for k, (x, r) in enumerate(((-0.45, 0.10), (0.0, 0.08), (0.45, 0.10))):  # umbilical hoses
            path = [(x, tsm_y - 0.7, T + 3.6), (x, tsm_y - 1.6, T + 2.9), (x * 0.6, F.R + 1.0, F.VEHICLE_Z + 1.2),
                    (x * 0.4, F.R + 0.45, F.VEHICLE_Z + 1.0)]
            tube(m, fillet3d(path, 0.5, (4, 2)[lod]), r, (12, 8)[lod], f"hose{k}", "rubber_black", "pipe", density=0.6)
        handrail(m, [(-half + 0.3, -half + 0.3, T), (half - 0.3, -half + 0.3, T), (half - 0.3, half - 0.3, T),
                     (-half + 0.3, half - 0.3, T), (-half + 0.3, -half + 0.3, T)], "rail", lod)
        # cable trays and a deck-level pipe run to the tail service mast
        box(m, (0.6, 7.0, 0.18), "tray", "galvanised", "tray", M=geom.mat_t(1.4, 4.4, T + 0.09), chamfer=0.01, density=0.5)
        tube(m, [(-1.5, half, T + 0.25), (-1.5, 4.0, T + 0.25), (-0.6, 4.0, T + 0.25)], 0.12, (12, 8)[lod], "lox_gse",
             "galvanised", "pipe", density=0.5)
    children = []
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        cm, piv = clamp_mesh(f"clamp_{k}", a, lod)
        children.append((f"clamp_{k}", cm, piv))
    nodes = [{"name": "node_vehicle", "pos": (0, 0, F.VEHICLE_Z), "axis_z": (0, 0, 1), "kind": "vehicle", "diameter": 3.7,
              "note": "vehicle bottom plane (mount_3m7_9 node_stack_bottom) seats here on the four clamp jaws"}]
    return Geo(root=m, children=children, nodes=nodes)


def pad_mount_surface(s):
    T = F.PAD_TABLE_TOP
    deck = s.t("deck")
    top = deck & (s.N[:, 2] > 0.9) & (s.z > T - 0.01)
    # anti-slip deck plate: diamond tread, plate seams, scorched around the opening
    tread = np.minimum(periodic(s.x + s.y, 0.035), periodic(s.x - s.y, 0.035))
    s.height += np.where(top, 0.0012 * (tread < 0.006), 0).astype(np.float32)
    s.groove(np.minimum(periodic(s.x, 2.0), periodic(s.y, 2.0)), 0.008, 0.002, top)
    r = s.r
    burn = np.clip(1 - (r - F.FLAME_HOLE_R) / 3.0, 0, 1)
    soot(s, deck | s.t("leg"), burn * (0.55 + 0.45 * s.noise(0.6, 4, 3)))
    soot(s, deck & (s.r < F.FLAME_HOLE_R + 0.06) & (np.abs(s.N[:, 2]) < 0.5), 0.9)
    # yellow edge stripe + hatched hazard band at the opening, stencils
    edge = top & (np.maximum(np.abs(s.x), np.abs(s.y)) > 7.3)
    s.paint(edge.astype(np.float32), top, YELLOW, 0.6)
    haz = top & (r > F.FLAME_HOLE_R + 1.45) & (r < F.FLAME_HOLE_R + 1.85)
    stripe = (periodic(s.arc(1.0, 0.0) * (F.FLAME_HOLE_R + 1.65), 0.5) < 0.125)
    s.paint(np.where(stripe, 1.0, 0.0), haz, YELLOW, 0.6)
    s.paint(np.where(~stripe, 1.0, 0.0), haz, BLACK, 0.6)
    soot(s, haz, burn * 0.35)
    s.text(-s.x, -(s.y + 6.4), "NO STEP - FLAME OPENING", 0.35, top & (s.y < -5.5), YELLOW)
    leg = s.t("leg")
    streaks(s, leg, 0.35, scale=0.4, seed=11, dark=(0.55, 0.50, 0.45))
    s.groove(periodic(s.z, 1.2), 0.012, 0.003, leg & (np.abs(s.N[:, 2]) < 0.5))  # formwork lift lines
    cl = s.t("clamp", "jaw")
    s.dots(np.hypot(periodic(s.x, 0.12), periodic(s.y, 0.12)), 0.018, 0.006, s.t("clamp") & (s.N[:, 2] > 0.9))
    soot(s, cl, 0.25 * s.noise(1.2, 3, 4))
    tsm = s.t("tsm")
    s.groove(np.minimum(periodic(s.z, 1.0), periodic(s.x + s.y, 0.7)), 0.008, 0.002, tsm & (np.abs(s.N[:, 2]) < 0.5))
    s.text(s.x, s.z - (T + 3.2), "TSM 1", 0.22, tsm & (s.N[:, 1] < -0.9), BLACK)
    streaks(s, s.t("tsm", "clamp"), 0.3, scale=0.6, seed=12, dark=(0.62, 0.48, 0.38))


register(PartSpec(
    id="pad_mount", category="facility", budget_class="facility", out_dir="Facilities", tex=4096,
    build=pad_mount_geo, surface=pad_mount_surface, tags=TAGS, stack_role="facility",
    description="Launch table / mount, pad frame (origin on the apron at pad centre): 16 m steel-decked concrete "
                "table on four legs, deck top z = 6.5 m, 5.2 m flame opening for the nine-engine cluster, deluge "
                "ring, tail service mast with T-0 umbilical carrier (+Y), handrails. Four hold-down clamps "
                "clamp_0..3 at 45 deg are child objects pivoting on their base hinge (r = 2.95 m, tangential axis). "
                "node_vehicle = vehicle bottom plane at z = 7.05 m.",
    shell={"concrete": (0.4, 2400.0), "steel_painted": (0.02, 7850.0)}, seed=71,
    preview={"az": 30.0, "el": 22.0, "detail": ((1.6, -1.6, 6.9), 35.0, 22.0, 4.5)}))


# ----------------------------------------------------------------------------------------------- pad_tower
def pad_tower_geo(lod):
    m = Mesh("pad_tower")
    cy, w, H = F.TOWER_Y, F.TOWER_W, F.TOWER_H
    hw = w / 2
    corners = [(-hw, cy - hw), (hw, cy - hw), (hw, cy + hw), (-hw, cy + hw)]
    levels = np.arange(0.0, H + 0.01, 5.0)
    ch = 0.01 if lod < 2 else 0.003
    dm = 0.5
    # legs per bay (one box per 10 m so UV islands stay packable)
    for k, (x, y) in enumerate(corners):
        for j in range(0, len(levels) - 1, 2):
            z0, z1 = levels[j], levels[min(j + 2, len(levels) - 1)]
            beam(m, (x, y, z0), (x, y, z1), 0.70, 0.70, f"leg{k}_{j}", "steel_painted", "member", chamfer=0.02, density=dm)
    for j, z in enumerate(levels[1:]):
        for k in range(4):
            a, b = corners[k], corners[(k + 1) % 4]
            beam(m, (a[0], a[1], z), (b[0], b[1], z), 0.40, 0.45, f"h{j}_{k}", "steel_painted", "member",
                 chamfer=0.015, density=dm)
            if lod < 2:
                z0 = levels[j]
                if (j + k) % 2 == 0:
                    beam(m, (a[0], a[1], z0 + 0.3), (b[0], b[1], z - 0.3), 0.28, 0.28, f"d{j}_{k}", "steel_painted",
                         "member", chamfer=0.01, density=dm)
                else:
                    beam(m, (b[0], b[1], z0 + 0.3), (a[0], a[1], z - 0.3), 0.28, 0.28, f"d{j}_{k}", "steel_painted",
                         "member", chamfer=0.01, density=dm)
                if lod == 0:
                    mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
                    beam(m, (a[0], a[1], z0 + 2.5), (b[0], b[1], z0 + 2.5), 0.22, 0.22, f"m{j}_{k}", "steel_painted",
                         "member", chamfer=0.008, density=dm)
        # floors (open grating panels) every other level
        if j % 2 == 1 or z >= H - 0.01:
            box(m, (w - 0.8, w - 0.8, 0.12), f"floor{j}", "galvanised", "floor", M=geom.mat_t(0, cy, z + 0.29),
                chamfer=0.01, density=0.25)
    # elevator / stair core
    box(m, (3.2, 3.2, H - 0.3), "core", "steel_painted", "core", M=geom.mat_t(1.8, cy + 1.6, (H - 0.3) / 2), chamfer=0.03,
        density=0.35)
    # propellant / pneumatic risers on the vehicle-facing leg pair
    if lod < 2:
        for k, x in enumerate((-hw + 0.9, -hw + 1.4, -hw + 1.85)):
            tube(m, [(x, cy - hw + 0.6, 0.5), (x, cy - hw + 0.6, F.ARM_UPPER_Z)], (0.20, 0.16, 0.10)[k], (12, 8)[lod],
                 f"riser{k}", "galvanised" if k else "stainless", "pipe", density=0.4, max_len=10.0)
    # roof cap, lightning mast
    box(m, (w + 0.6, w + 0.6, 0.5), "roof", "steel_painted", "floor", M=geom.mat_t(0, cy, H + 0.25), chamfer=0.03,
        density=0.25)
    mh = 22.0 * H / 85.0  # lightning mast in proportion to the tower
    mast = [(0.0, H + 0.5), (0.5, H + 0.5), (0.5, H + 1.6), (0.24, H + 3.4), (0.11, H + mh - 2.5), (0.05, H + mh - 0.5),
            (0.0, H + mh)]
    lathe(m, list(reversed([(r, z) for r, z in mast]))[::-1], (24, 12, 8)[lod], "mast", "galvanised", "mast",
          M=geom.mat_t(0, cy, 0), max_w=2.0, density=0.5)
    y_face = cy - hw
    y_end = F.R + 0.35   # clear of the 3.7 m envelope and the +Y raceway (r 1.96)
    children = [("swing_arm", tower_arm("swing_arm", F.ARM_UPPER_Z, y_face, y_end, lod), (0.0, y_face, F.ARM_UPPER_Z)),
                ("swing_arm_lower", tower_arm("swing_arm_lower", F.ARM_LOWER_Z, y_face, y_end, lod, light=True),
                 (0.0, y_face, F.ARM_LOWER_Z))]
    mech = {"type": "swing_arms", "objects": {
        "swing_arm": {"pivot": [0.0, y_face, F.ARM_UPPER_Z], "axis": [0, 0, 1], "arm_z": F.ARM_UPPER_Z,
                      "serves": "upper stage (tank_3m7_l6_upper, 62.65-68.65 m above the apron)",
                      "extended_angle_deg": 0.0, "retracted_angle_deg": 110.0},
        "swing_arm_lower": {"pivot": [0.0, y_face, F.ARM_LOWER_Z], "axis": [0, 0, 1], "arm_z": F.ARM_LOWER_Z,
                            "serves": "first stage (upper tank_3m7_l16)",
                            "extended_angle_deg": 0.0, "retracted_angle_deg": 110.0}},
        "roof_z": H, "mast_top_z": round(H + mh, 3), "arm_end_y": round(y_end, 3),
        "note": "author pose = extended; arms swing about the vertical axis through their pivot at the tower face"}
    return Geo(root=m, children=children, nodes=[], mechanism=mech)


def tower_arm(name, z_arm, y_face, y_end, lod, light=False):
    """Umbilical swing arm: two-chord truss with posts and diagonals, walkway and an umbilical hood."""
    arm = Mesh(name)
    hgt = 1.8 if light else 2.4
    L = y_face - y_end
    for k, (x, z) in enumerate(((-1.0, z_arm), (1.0, z_arm), (-1.0, z_arm + hgt), (1.0, z_arm + hgt))):
        beam(arm, (x, y_face, z), (x, y_end + 0.4, z), 0.25, 0.25, f"chord{k}", "steel_painted", "arm", chamfer=0.01,
             density=0.6)
    if lod < 2:
        n = 5
        for i in range(n + 1):
            y = y_face - (y_face - y_end - 0.4) * i / n
            for x in (-1.0, 1.0):
                beam(arm, (x, y, z_arm), (x, y, z_arm + hgt), 0.18, 0.18, f"post{i}{x:+.0f}", "steel_painted", "arm",
                     chamfer=0.008, density=0.6)
            if i < n:
                y2 = y_face - (y_face - y_end - 0.4) * (i + 1) / n
                for x in (-1.0, 1.0):
                    beam(arm, (x, y, z_arm), (x, y2, z_arm + hgt), 0.14, 0.14, f"diag{i}{x:+.0f}", "steel_painted",
                         "arm", chamfer=0.006, density=0.6)
    box(arm, (2.3, L - 0.2, 0.10), "walk", "galvanised", "floor", M=geom.mat_t(0, (y_face + y_end) / 2 + 0.1, z_arm + 0.18),
        chamfer=0.01, density=0.5)
    # umbilical plate / hood at the vehicle end
    hs = 1.4 if light else 2.0
    box(arm, (hs, 0.7, hs), "hood", "paint_white", "arm", M=geom.mat_t(0, y_end + 0.35, z_arm + hgt / 2), chamfer=0.05)
    if lod < 2:  # umbilical hoses from the walkway into the hood
        for k, x in enumerate((-0.5, 0.0, 0.5)):
            tube(arm, fillet3d([(x, y_face - 0.6, z_arm + 0.35), (x, (y_face + y_end) / 2, z_arm + 0.05),
                                (x * 0.6, y_end + 0.75, z_arm + hgt / 2 - 0.3)], 1.0, (4, 2)[lod]),
                 0.07 if light else 0.09, (10, 6)[lod], f"hose{k}", "rubber_black", "pipe", density=0.4)
    return arm


def pad_tower_surface(s):
    mem = s.t("member", "arm", "core")
    # weathered grey paint: rust bleed at bolted joints, grime streaks, galvanised floors
    level_d = periodic(s.z, 5.0)
    joints = np.clip(1 - level_d / 0.8, 0, 1)
    s.tint(0.25 * joints * s.noise(2.0, 3, 21), mem, s2l((0.55, 0.36, 0.24)))
    streaks(s, mem, 0.35, scale=0.5, seed=13, dark=(0.70, 0.62, 0.55))
    s.dots(np.hypot(periodic(s.x + s.y, 0.12), periodic(s.z, 0.12)), 0.012, 0.004,
           mem & (level_d < 0.35) & (np.abs(s.N[:, 2]) < 0.5))
    soot(s, mem, np.clip((8.0 - s.z) / 8.0, 0, 1) * 0.4 * s.noise(0.8, 3, 22))
    fl = s.t("floor")
    grate = np.minimum(periodic(s.x, 0.04), periodic(s.y, 0.12))
    s.groove(grate, 0.012, 0.004, fl & (np.abs(s.N[:, 2]) > 0.9), darken=0.7)
    core = s.t("core")
    s.groove(periodic(s.z, 2.5), 0.01, 0.002, core & (np.abs(s.N[:, 2]) < 0.5))
    s.groove(periodic(s.x + s.y, 0.6), 0.006, 0.0015, core & (np.abs(s.N[:, 2]) < 0.5))
    for k, z in enumerate(range(5, int(F.TOWER_H), 10)):  # level numbers on the core
        s.text(s.x - 1.8, s.z - (z + 1.5), f"L{z:02d}", 0.5, core & (s.N[:, 1] < -0.9), WHITE)
    arm = s.t("arm")
    for zz, lab in ((F.ARM_UPPER_Z, "SWING ARM 2"), (F.ARM_LOWER_Z, "SWING ARM 1")):
        s.text(s.x, s.z - (zz + 0.9), lab, 0.22, arm & (s.N[:, 1] < -0.9) & (s.y < F.R + 0.5), BLACK)
    mast = s.t("mast")
    band = (np.floor((s.z - F.TOWER_H) / 2.0) % 2) == 0
    s.paint(np.where(band & (s.z > F.TOWER_H + 2.0), 1.0, 0.0), mast, PALETTE["paint_red"][0], 0.5, 0.0)


register(PartSpec(
    id="pad_tower", category="facility", budget_class="facility", out_dir="Facilities", tex=4096,
    build=pad_tower_geo, surface=pad_tower_surface, tags=TAGS, stack_role="facility",
    description="Fixed service / umbilical tower, pad frame: 9 m square steel lattice, 85 m to the roof (the "
                "stretched LV-1's nose is at 77.7 m), centre at y = +12.5 m, levels every 5 m, stair/elevator core, "
                "propellant risers, lightning mast to 107 m. Two umbilical swing arms are child objects pivoting on "
                "vertical hinges at the tower face: swing_arm at z = 65 m (upper stage) and swing_arm_lower at "
                "z = 35 m (first stage); heights in 'mechanism'.",
    shell={"steel_painted": (0.012, 7850.0), "galvanised": (0.008, 7850.0)}, seed=72,
    preview={"az": 35.0, "el": 10.0, "lens": 35.0, "detail": ((0.0, 7.0, 66.0), 40.0, 10.0, 16.0)}))


# ----------------------------------------------------------------------------------------------- pad_apron
def pad_apron_geo(lod):
    m = Mesh("pad_apron")
    S = 60.0
    tw = 4.5          # trench half-width
    depth = 8.0
    # slab with an opening under the table that runs as a trench to the +X edge
    outer = [(-S, -S), (S, -S), (S, -tw), (-tw - 0.5, -tw), (-tw - 0.5, tw), (S, tw), (S, S), (-S, S)]
    prism(m, outer, -1.0, 0.0, "slab", "concrete", "apron", max_w=60.0, side_density=0.03, bot_density=0.02)
    # trench liner: side walls, end wall, floor
    x0 = -tw - 2.0
    wz = (-depth + (-1.002)) / 2
    for nm, yy in (("wall_n", tw + 0.75), ("wall_s", -tw - 0.75)):
        box(m, (S - x0, 1.5, depth - 1.002), nm, "concrete", "trench", M=geom.mat_t((S + x0) / 2, yy, wz),
            chamfer=0.02, density=0.15)
    box(m, (1.5, 2 * tw + 3.0, depth - 1.002), "wall_w", "concrete", "trench", M=geom.mat_t(-tw - 1.25, 0, wz),
        chamfer=0.02, density=0.15)
    box(m, (S + tw + 0.5, 2 * tw, 1.0), "floor", "concrete", "trench", M=geom.mat_t((S - tw - 0.5) / 2, 0, -depth + 0.5),
        chamfer=0.02, density=0.15)
    # flame deflector wedge under the opening, turning the plume towards +X
    wedge = [(-tw - 0.5, -depth + 1.0), (3.5, -depth + 1.0), (-tw - 0.5, -2.2)]
    prism(m, wedge, -tw + 0.01, tw - 0.01, "deflector", "steel_painted", "deflector",
          M=geom.chain(geom.mat_rx(math.pi / 2)), max_w=10.0, density=0.3)
    # floodlight masts at the corners (LOD0/1 only)
    if lod < 2:
        for k, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
            px, py = sx * (S - 6.0), sy * (S - 6.0)
            tube(m, [(px, py, 0.0), (px, py, 24.0)], 0.22, (16, 8)[lod], f"pole{k}", "galvanised", "pole", density=0.3,
                 max_len=12.0)
            box(m, (0.9, 0.9, 0.5), f"pbase{k}", "concrete", "pole", M=geom.mat_t(px, py, 0.25), chamfer=0.03, density=0.3)
            d = np.array([-sx, -sy, 0.0]) / math.sqrt(2)
            box(m, (2.4, 0.5, 0.9), f"lamp{k}", "paint_grey", "pole",
                M=geom.chain(geom.mat_t(px + d[0] * 0.4, py + d[1] * 0.4, 24.4), geom.mat_rz(math.atan2(d[1], d[0]) + math.pi / 2)),
                chamfer=0.03, density=0.5)
    # transporter rails from the -Y edge to the table, on a raised sleeper strip
    rail = [(-0.075, 0.0), (0.075, 0.0), (0.075, 0.02), (0.02, 0.03), (0.02, 0.13), (0.04, 0.14), (0.04, 0.17),
            (-0.04, 0.17), (-0.04, 0.14), (-0.02, 0.13), (-0.02, 0.03), (-0.075, 0.02)]
    for k, x in enumerate((-2.8, 2.8)):
        box(m, (0.9, S - 9.0, 0.12), f"strip{k}", "concrete", "sleeper", M=geom.mat_t(x, -(S + 9.0) / 2, 0.06),
            chamfer=0.02, density=0.2)
        if lod < 2:
            prism(m, rail, 9.0, S, f"rail{k}", "galvanised", "rail",
                  M=geom.chain(geom.mat_t(x, 0, 0.12), geom.mat_rx(math.pi / 2)), max_w=20.0, density=0.3)
    nodes = []
    from .facility9 import apron_markers
    return Geo(root=m, nodes=nodes, markers=apron_markers(S, tw, depth, 6.0, 24.4, 0.6, (0.0, 0.0, 30.0), 1.2))


def pad_apron_surface(s):
    top = s.t("apron") & (s.N[:, 2] > 0.9) & (s.z > -0.01)
    x, y = s.x, s.y
    # expansion joints every 6 m, staining, tyre tracks along the rails, drainage grates
    joint = np.minimum(periodic(x, 6.0), periodic(y, 6.0))
    s.groove(joint, 0.02, 0.008, top, darken=0.5)
    stain = s.noise(0.05, 4, 31)
    s.tint(np.clip((stain - 0.45) * 2.2, 0, 1) * 0.35, top, s2l((0.72, 0.70, 0.66)))
    blotch = s.noise(0.35, 4, 32)
    s.tint(np.clip((blotch - 0.55) * 3.0, 0, 1) * 0.25, top, s2l((0.6, 0.58, 0.55)))
    tyre = (np.abs(np.abs(x) - 2.8) < 1.6) & (y < -8)
    s.tint(np.where(tyre, 0.10 * s.noise((3.0, 0.1, 1.0), 2, 33), 0), top, s2l((0.5, 0.5, 0.5)))
    # scorch and run-off around the trench and opening
    d_tr = np.where(x > -5.0, np.abs(np.abs(y) - 4.5), np.hypot(x + 5.0, np.maximum(np.abs(y) - 4.5, 0)))
    soot(s, top, np.clip(1 - d_tr / 9.0, 0, 1) ** 1.5 * (0.35 + 0.4 * s.noise(0.4, 4, 34)))
    # painted markings: trench edge lines, hazard hatching, centre circle, rail clearance lines, stencils
    edge = top & (x > -5.0) & (np.abs(np.abs(y) - 4.5) < 1.6) & (np.abs(y) > 4.5)
    hatch = periodic(x + np.abs(y), 1.2) < 0.3
    s.paint(np.where(hatch, 1.0, 0.0), edge & (np.abs(np.abs(y) - 4.5) > 0.3), YELLOW, 0.7)
    s.paint(np.where(~hatch, 1.0, 0.0), edge & (np.abs(np.abs(y) - 4.5) > 0.3), BLACK, 0.7)
    off_trench = top & ~((x > -6.5) & (np.abs(y) < 6.5))
    for rr in (11.0, 11.4):
        s.paint(s.cover(np.abs(s.r - rr), 0.08), off_trench, YELLOW, 0.7)
    for xr in (-4.4, 4.4):
        s.paint(s.cover(np.abs(x - xr), 0.06), top & (y < -12), WHITE, 0.6)
    s.text(x - 18.0, y + 9.0, "DANGER FLAME TRENCH", 1.1, top, YELLOW)
    s.text(x - 18.0, -y + 9.0 - 18.0, "DANGER FLAME TRENCH", 1.1, top & (y > 0), YELLOW)
    s.text(x, y + 20.0, "TRANSPORTER WAY", 0.9, top, WHITE)
    s.text(-x + 20.0, -y + 20.0, "NO VEHICLES", 0.9, top & (y > 10), WHITE)
    for gx in (-20.0, 20.0):
        for gy in (-20.0, 20.0):
            d = np.maximum(np.abs(x - gx) - 1.2, np.abs(y - gy) - 0.4)
            s.groove(np.maximum(d, 0), 0.04, 0.01, top & (d < 0.1), darken=0.5)
            s.paint((d < 0).astype(np.float32), top, PALETTE["galvanised"][0], 0.5, 0.8)
            s.groove(periodic(x, 0.08), 0.03, 0.01, top & (d < -0.05), darken=0.8)
    tr = s.t("trench", "deflector")
    soot(s, tr, 0.55 + 0.35 * s.noise(0.3, 4, 35))
    streaks(s, tr, 0.4, scale=0.3, seed=14, dark=(0.55, 0.5, 0.45))
    rail = s.t("rail")
    s.tint(0.3 * s.noise(0.6, 3, 36), rail, s2l((0.55, 0.38, 0.26)))
    s.metal = np.where(rail & (s.N[:, 2] > 0.9), 1.0, s.metal)
    s.rough = np.where(rail & (s.N[:, 2] > 0.9), 0.28, s.rough)
    sl = s.t("sleeper")
    s.groove(periodic(s.y, 0.75), 0.03, 0.01, sl & (s.N[:, 2] > 0.9))


register(PartSpec(
    id="pad_apron", category="facility", budget_class="facility", out_dir="Facilities", tex=4096,
    build=pad_apron_geo, surface=pad_apron_surface, tags=TAGS, stack_role="facility",
    description="Concrete pad apron + flame-trench deck tile, 120 m square, top surface at z = 0 (pad frame): "
                "opening under the launch table running as an 8 m deep, 9 m wide trench to the +X edge, steel "
                "flame deflector wedge, transporter rails approaching from -Y, painted markings, expansion joints "
                "and drainage grates in the textures.",
    shell={"concrete": (1.0, 2400.0)}, seed=73,
    preview={"az": 30.0, "el": 32.0, "lens": 35.0, "detail": ((-2.0, -6.0, 0.0), 40.0, 28.0, 22.0)}))
