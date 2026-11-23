"""LV-9 launch pad: pad9_mount, pad9_tower, pad9_apron (shared pad frame, as batch 1: origin on the apron at
the pad centre, vehicle axis +Z, tower on +Y, flame trench towards +X)."""
import math
import numpy as np

from spatium_art import geom
from spatium_art.geom import Mesh, lathe, prism, box, beam, tube, fillet3d, circle2d, rounded_rect2d
from spatium_art.surface import s2l, PALETTE
from . import PartSpec, Geo, register, family as F
from .common import BLACK, YELLOW, periodic, restyle, streaks, soot
from .facility import handrail
from .facility import pad_tower_surface

TAGS = ["deck", "leg", "clamp", "jaw", "tsm", "pipe", "member", "core", "floor", "arm", "mast", "apron", "trench",
        "diverter", "tray", "pole", "farm", "whiteroom"]
WHITE = PALETTE["paint_white"][0]
T9 = F.PAD9_TABLE_TOP
CLAMP9_R = 6.9


# ----------------------------------------------------------------------------------------------- pad9_mount
def clamp9_mesh(name, a, lod):
    m = Mesh(name)
    Rz = geom.mat_rz(a)
    R3 = Rz[:3, :3]
    box(m, (1.4, 1.2, 0.8), "base", "steel_painted", "clamp", M=geom.chain(Rz, geom.mat_t(CLAMP9_R + 0.3, 0, T9 + 0.4)),
        chamfer=0.05)
    jaw_r = F.LUG9_R - 0.25
    p0 = np.array([CLAMP9_R, 0.0, T9 + 0.6])
    p1 = np.array([jaw_r + 0.45, 0.0, F.VEHICLE9_Z - 0.35])
    beam(m, R3 @ p0, R3 @ p1, 0.7, 0.6, "arm", "steel_painted", "clamp", chamfer=0.04)
    box(m, (0.9, 0.9, 0.3), "jaw", "stainless", "jaw", M=geom.chain(Rz, geom.mat_t(jaw_r, 0, F.VEHICLE9_Z + 0.02 - 0.15)),
        chamfer=0.03)
    if lod < 2:
        q0 = np.array([CLAMP9_R + 0.8, 0.0, T9 + 0.9])
        q1 = np.array([CLAMP9_R - 1.0, 0.0, T9 + 1.3])
        tube(m, [R3 @ q0, R3 @ q1], 0.14, (12, 8)[lod], "cyl", "paint_grey", "clamp", density=0.5)
        tube(m, [R3 @ q1, R3 @ (q1 + (q1 - q0) * 0.3)], 0.07, (12, 8)[lod], "rod", "stainless", "clamp", density=0.5)
    return m, tuple(R3 @ np.array([CLAMP9_R, 0.0, T9 + 0.5]))


def pad9_mount_geo(lod):
    m = Mesh("pad9_mount")
    half = 17.0
    hole = circle2d(F.FLAME9_HOLE_R, (96, 48, 24)[lod])
    prism(m, rounded_rect2d(2 * half, 2 * half, 0.6, (2, 1, 0)[lod]), T9 - 0.2, T9, "deck", "steel_painted", "deck",
          holes=[list(reversed(hole))], max_w=10.0)
    prism(m, rounded_rect2d(2 * half - 0.5, 2 * half - 0.5, 0.5, (2, 1, 0)[lod]), T9 - 3.2, T9 - 0.2, "table", "concrete",
          "deck", holes=[list(reversed(circle2d(F.FLAME9_HOLE_R + 0.1, (96, 48, 24)[lod])))], max_w=10.0)
    for k, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        box(m, (6.0, 6.0, T9 - 3.2), f"leg{k}", "concrete", "leg", M=geom.mat_t(sx * 13.0, sy * 13.0, (T9 - 3.2) / 2),
            chamfer=0.15, density=0.5)
    # water-cooled steel flame diverter cone at ground level under the opening
    lathe(m, [(0.0, 0.0), (9.0, 0.0), (9.0, 0.6), (1.2, 5.6), (0.0, 5.9)], (64, 32, 16)[lod], "diverter",
          "steel_painted", "diverter", max_w=6.0, density=0.6)
    ring_r = F.FLAME9_HOLE_R + 2.2
    tor = [(ring_r + 0.3 * math.cos(t), T9 + 0.4 + 0.3 * math.sin(t)) for t in
           np.linspace(-math.pi / 2, 1.5 * math.pi, (12, 8, 6)[lod], endpoint=False)]
    lathe(m, tor, (128, 64, 24)[lod], "deluge", "galvanised", "pipe", closed=True, max_w=6.0, label=lambda *a: "t")
    if lod < 2:
        for k in range((36, 18)[lod]):
            a = k * 2 * math.pi / (36, 18)[lod]
            c, s = math.cos(a), math.sin(a)
            tube(m, [((ring_r - 0.2) * c, (ring_r - 0.2) * s, T9 + 0.45), ((ring_r - 0.8) * c, (ring_r - 0.8) * s, T9 + 0.6)],
                 0.08, (8, 6)[lod], f"noz{k}", "galvanised", "pipe", density=0.4)
        handrail(m, [(-half + 0.5, -half + 0.5, T9), (half - 0.5, -half + 0.5, T9), (half - 0.5, half - 0.5, T9),
                     (-half + 0.5, half - 0.5, T9), (-half + 0.5, -half + 0.5, T9)], "rail", lod)
    # two tail service masts on +Y feeding the aft skirt (LOX / CH4 quick disconnects)
    for k, x in enumerate((-3.0, 3.0)):
        box(m, (2.4, 2.0, 7.0), f"tsm{k}", "steel_painted", "tsm", M=geom.mat_t(x, 9.5, T9 + 3.5), chamfer=0.06)
        box(m, (1.2, 4.0, 1.0), f"tsm_arm{k}", "steel_painted", "tsm", M=geom.mat_t(x * 0.8, F.R9 + 2.5, F.VEHICLE9_Z + 1.6),
            chamfer=0.04)
        if lod < 2:
            tube(m, fillet3d([(x, 8.4, T9 + 6.0), (x, 7.0, T9 + 4.5), (x * 0.8, F.R9 + 1.0, F.VEHICLE9_Z + 2.0)], 1.0,
                             (4, 2)[lod]), 0.22, (12, 8)[lod], f"hose{k}", "rubber_black", "pipe", density=0.5)
    children = []
    for k in range(8):
        a = math.pi / 8 + k * math.pi / 4
        cm, piv = clamp9_mesh(f"clamp_{k}", a, lod)
        children.append((f"clamp_{k}", cm, piv))
    nodes = [{"name": "node_vehicle", "pos": (0, 0, F.VEHICLE9_Z), "axis_z": (0, 0, 1), "kind": "vehicle", "diameter": 9.0,
              "note": "LV-9 bottom plane (mount_9m_34 node_stack_bottom) seats here on the eight clamp jaws"}]
    mech = {"type": "hold_down_release", "objects": {f"clamp_{k}": {"pivot": list(children[k][2]),
            "axis": [-math.sin(math.pi / 8 + k * math.pi / 4), math.cos(math.pi / 8 + k * math.pi / 4), 0.0],
            "held_angle_deg": 0.0, "released_angle_deg": 32.0} for k in range(8)},
            "note": "rotate each clamp about its tangential hinge axis (positive swings the jaw outward)"}
    return Geo(root=m, children=children, nodes=nodes, mechanism=mech)


def pad9_mount_surface(s):
    deck = s.t("deck")
    top = deck & (s.N[:, 2] > 0.9) & (s.z > T9 - 0.01)
    tread = np.minimum(periodic(s.x + s.y, 0.04), periodic(s.x - s.y, 0.04))
    s.height += np.where(top, 0.0012 * (tread < 0.007), 0).astype(np.float32)
    s.groove(np.minimum(periodic(s.x, 2.5), periodic(s.y, 2.5)), 0.01, 0.002, top)
    burn = np.clip(1 - (s.r - F.FLAME9_HOLE_R) / 6.0, 0, 1)
    soot(s, deck | s.t("leg"), burn * (0.55 + 0.45 * s.noise(0.4, 4, 3)))
    soot(s, deck & (s.r < F.FLAME9_HOLE_R + 0.15) & (np.abs(s.N[:, 2]) < 0.5), 0.9)
    edge = top & (np.maximum(np.abs(s.x), np.abs(s.y)) > 16.0)
    s.paint(edge.astype(np.float32), top, YELLOW, 0.6)
    haz = top & (s.r > F.FLAME9_HOLE_R + 3.0) & (s.r < F.FLAME9_HOLE_R + 3.6)
    stripe = periodic(s.arc(1.0, 0.0) * (F.FLAME9_HOLE_R + 3.3), 0.8) < 0.2
    s.paint(np.where(stripe, 1.0, 0.0), haz, YELLOW, 0.6)
    s.paint(np.where(~stripe, 1.0, 0.0), haz, BLACK, 0.6)
    s.text(-s.x, -(s.y + 13.5), "NO STEP - FLAME OPENING", 0.6, top & (s.y < -12.0), YELLOW)
    leg = s.t("leg")
    streaks(s, leg, 0.35, scale=0.3, seed=11, dark=(0.55, 0.50, 0.45))
    s.groove(periodic(s.z, 1.5), 0.015, 0.004, leg & (np.abs(s.N[:, 2]) < 0.5))
    dv = s.t("diverter")
    soot(s, dv, 0.55 + 0.4 * s.noise(0.5, 4, 21))
    s.groove(periodic(s.arc(1.0, 0.0) * np.maximum(s.r, 0.5), 0.9), 0.02, 0.006, dv & (s.N[:, 2] > 0.3))
    s.dots(np.hypot(periodic(s.r, 0.6), periodic(s.arc(1.0, 0.0) * np.maximum(s.r, 0.5), 0.6)), 0.03, 0.006,
           dv & (s.N[:, 2] > 0.3))
    cl = s.t("clamp", "jaw")
    s.dots(np.hypot(periodic(s.x, 0.18), periodic(s.y, 0.18)), 0.025, 0.008, s.t("clamp") & (s.N[:, 2] > 0.9))
    soot(s, cl, 0.25 * s.noise(1.0, 3, 4))
    tsm = s.t("tsm")
    s.groove(np.minimum(periodic(s.z, 1.2), periodic(s.x + s.y, 0.9)), 0.01, 0.002, tsm & (np.abs(s.N[:, 2]) < 0.5))
    s.text(s.x - np.sign(s.x) * 3.0, s.z - (T9 + 5.0), "TSM", 0.4, tsm & (s.N[:, 1] < -0.9) & (s.y > 8.0), BLACK)
    streaks(s, s.t("tsm", "clamp"), 0.3, scale=0.5, seed=12, dark=(0.62, 0.48, 0.38))


register(PartSpec(
    id="pad9_mount", category="facility", budget_class="facility", out_dir="Facilities", tex=4096,
    build=pad9_mount_geo, surface=pad9_mount_surface, tags=TAGS, stack_role="facility",
    description="LV-9 launch mount, pad frame: 34 m steel-decked concrete table on four 6 m legs, deck top z = 18 m, "
                "12.4 m flame opening for the 34-engine cluster (8.98 m envelope), water-cooled steel flame "
                "diverter cone at ground level, deluge ring, two tail service masts (+Y). Eight hold-down clamps "
                "clamp_0..7 (22.5 + k*45 deg, matching mount_9m_34's lugs) are child objects on tangential hinges. "
                "node_vehicle = vehicle bottom plane at z = 19.0 m.",
    shell={"concrete": (0.5, 2400.0), "steel_painted": (0.03, 7850.0)}, seed=91,
    preview={"az": 30.0, "el": 22.0, "lens": 35.0, "detail": ((4.0, -4.0, 18.6), 35.0, 22.0, 10.0)}))


# ----------------------------------------------------------------------------------------------- pad9_tower
def pad9_tower_geo(lod):
    m = Mesh("pad9_tower")
    cy, w, H = F.TOWER9_Y, F.TOWER9_W, F.TOWER9_H
    hw = w / 2
    corners = [(-hw, cy - hw), (hw, cy - hw), (hw, cy + hw), (-hw, cy + hw)]
    levels = np.arange(0.0, H + 0.01, 6.0)
    dm = 0.35
    step = 2 if lod < 2 else 4
    for k, (x, y) in enumerate(corners):
        for j in range(0, len(levels) - 1, step):
            z0, z1 = levels[j], levels[min(j + step, len(levels) - 1)]
            beam(m, (x, y, z0), (x, y, z1), 1.1, 1.1, f"leg{k}_{j}", "steel_painted", "member", chamfer=0.03, density=dm)
    for j, z in enumerate(levels[1:]):
        if lod == 2 and j % 2 == 0 and z < H - 0.01:
            continue
        for k in range(4):
            a, b = corners[k], corners[(k + 1) % 4]
            beam(m, (a[0], a[1], z), (b[0], b[1], z), 0.6, 0.7, f"h{j}_{k}", "steel_painted", "member", chamfer=0.02,
                 density=dm)
            if lod < 2:
                z0 = levels[j]
                p, q = (a, b) if (j + k) % 2 == 0 else (b, a)
                beam(m, (p[0], p[1], z0 + 0.4), (q[0], q[1], z - 0.4), 0.42, 0.42, f"d{j}_{k}", "steel_painted", "member",
                     chamfer=0.015, density=dm)
        if (j % 2 == 1 and lod < 2) or z >= H - 0.01:
            box(m, (w - 1.2, w - 1.2, 0.15), f"floor{j}", "galvanised", "floor", M=geom.mat_t(0, cy, z + 0.43),
                chamfer=0.01, density=0.15)
    box(m, (4.5, 4.5, H - 0.4), "core", "steel_painted", "core", M=geom.mat_t(2.8, cy + 2.6, (H - 0.4) / 2), chamfer=0.04,
        density=0.25)
    if lod < 2:
        for k, x in enumerate((-hw + 1.2, -hw + 2.0, -hw + 2.7)):
            tube(m, [(x, cy - hw + 0.9, 0.5), (x, cy - hw + 0.9, F.CREW_ARM_Z - 30.0)], (0.35, 0.28, 0.15)[k],
                 (12, 8)[lod], f"riser{k}", "galvanised" if k else "stainless", "pipe", density=0.25, max_len=20.0)
    box(m, (w + 1.0, w + 1.0, 0.7), "roof", "steel_painted", "floor", M=geom.mat_t(0, cy, H + 0.35), chamfer=0.04,
        density=0.15)
    mast = [(0.0, H + 0.7), (0.6, H + 0.7), (0.6, H + 2.0), (0.3, H + 4.0), (0.14, H + 22.0), (0.06, H + 25.0), (0.0, H + 25.5)]
    for k, (mx, my) in enumerate(((-hw + 0.8, cy - hw + 0.8), (hw - 0.8, cy + hw - 0.8))):
        lathe(m, mast, (24, 12, 8)[lod], f"mast{k}", "galvanised", "mast", M=geom.mat_t(mx, my, 0), max_w=2.0,
              density=0.4)
    # crew access arm (child, vertical hinge at the tower face) with a white room at the capsule hatch
    arm = Mesh("crew_arm")
    za = F.CREW_ARM_Z - 0.3
    y_face = cy - hw
    y_end = 1.25 + 1.6
    for k, (x, z) in enumerate(((-1.2, za), (1.2, za), (-1.2, za + 2.8), (1.2, za + 2.8))):
        beam(arm, (x, y_face, z), (x, y_end + 1.2, z), 0.3, 0.3, f"chord{k}", "steel_painted", "arm", chamfer=0.012,
             density=0.5)
    if lod < 2:
        n = 7
        for i in range(n + 1):
            y = y_face - (y_face - y_end - 1.2) * i / n
            for x in (-1.2, 1.2):
                beam(arm, (x, y, za), (x, y, za + 2.8), 0.2, 0.2, f"post{i}{x:+.0f}", "steel_painted", "arm",
                     chamfer=0.008, density=0.5)
            if i < n:
                y2 = y_face - (y_face - y_end - 1.2) * (i + 1) / n
                for x in (-1.2, 1.2):
                    beam(arm, (x, y, za), (x, y2, za + 2.8), 0.16, 0.16, f"diag{i}{x:+.0f}", "steel_painted", "arm",
                         chamfer=0.006, density=0.5)
    box(arm, (2.6, y_face - y_end, 0.12), "walk", "galvanised", "floor", M=geom.mat_t(0, (y_face + y_end) / 2, za + 0.2),
        chamfer=0.01, density=0.4)
    box(arm, (3.4, 2.6, 3.2), "whiteroom", "paint_white", "whiteroom", M=geom.mat_t(0, y_end + 0.9, za + 1.6), chamfer=0.06)
    children = [("crew_arm", arm, (0.0, y_face, za))]
    mech = {"type": "swing_arm", "objects": {"crew_arm": {"pivot": [-1.2, y_face, za], "axis": [0, 0, 1],
            "extended_angle_deg": 0.0, "retracted_angle_deg": 120.0}},
            "note": "author pose = extended to the capsule hatch; retract by rotating about the vertical hinge at the "
                    "-X chord (pivot recorded on the arm root object at the tower face centre)",
            "crew_arm_sill_z": round(F.CREW_ARM_Z, 3)}
    return Geo(root=m, children=children, nodes=[], mechanism=mech)


def pad9_tower_surface(s):
    pad_tower_surface(s)
    wr = s.t("whiteroom")
    s.groove(np.minimum(periodic(s.z, 0.8), periodic(s.x + s.y, 1.1)), 0.008, 0.002, wr & (np.abs(s.N[:, 2]) < 0.5))
    s.text(s.x, s.z - (F.CREW_ARM_Z + 2.6), "CREW ACCESS", 0.25, wr & (s.N[:, 1] < -0.9), BLACK)


register(PartSpec(
    id="pad9_tower", category="facility", budget_class="facility", out_dir="Facilities", tex=4096,
    build=pad9_tower_geo, surface=pad9_tower_surface, tags=TAGS, stack_role="facility",
    description="LV-9 integration / service tower, pad frame: 14 m square steel lattice, levels every 6 m, roof at "
                "198 m (the capsule hatch is 187.5 m above the apron), centre y = +22 m, stair/elevator core, "
                "propellant risers, two lightning masts to ~223 m. crew_arm (child, vertical hinge at the tower face) "
                "carries a white room to the capsule hatch.",
    shell={"steel_painted": (0.015, 7850.0), "galvanised": (0.008, 7850.0)}, seed=92,
    preview={"az": 35.0, "el": 8.0, "lens": 35.0, "detail": ((0.0, 8.0, F.CREW_ARM_Z), 40.0, 10.0, 26.0)}))


# ----------------------------------------------------------------------------------------------- pad9_apron
def pad9_apron_geo(lod):
    m = Mesh("pad9_apron")
    S = 150.0
    tw = 9.0
    depth = 12.0
    outer = [(-S, -S), (S, -S), (S, -tw), (-tw - 1.0, -tw), (-tw - 1.0, tw), (S, tw), (S, S), (-S, S)]
    prism(m, outer, -1.5, 0.0, "slab", "concrete", "apron", max_w=150.0, side_density=0.02, bot_density=0.01)
    x0 = -tw - 3.0
    wz = (-depth + (-1.502)) / 2
    for nm, yy in (("wall_n", tw + 1.0), ("wall_s", -tw - 1.0)):
        box(m, (S - x0, 2.0, depth - 1.502), nm, "concrete", "trench", M=geom.mat_t((S + x0) / 2, yy, wz), chamfer=0.03,
            density=0.1)
    box(m, (2.0, 2 * tw + 4.0, depth - 1.502), "wall_w", "concrete", "trench", M=geom.mat_t(-tw - 2.0, 0, wz),
        chamfer=0.03, density=0.1)
    box(m, (S + tw + 1.0, 2 * tw, 1.0), "floor", "concrete", "trench", M=geom.mat_t((S - tw - 1.0) / 2, 0, -depth + 0.5),
        chamfer=0.03, density=0.1)
    # tank farm suggestion at the -X edge: horizontal LOX / CH4 tanks, spheres, a pipe rack towards the pad
    if lod < 2:
        for k, y in enumerate((-40.0, -26.0, 26.0, 40.0)):
            prof = [(0.0, -14.0), (3.2, -14.0), (4.0, -12.5), (4.0, 12.5), (3.2, 14.0), (0.0, 14.0)]
            lathe(m, prof, (24, 12)[lod], f"htank{k}", "paint_white", "farm", M=geom.chain(geom.mat_t(-128.0, y, 5.0),
                  geom.mat_rx(math.pi / 2)), max_w=8.0, density=0.15)
            for j, yy in enumerate((-9.0, 9.0)):
                box(m, (3.0, 1.2, 1.2), f"saddle{k}{j}", "concrete", "farm", M=geom.mat_t(-128.0, y + yy, 0.6),
                    chamfer=0.05, density=0.2)
        for k, y in enumerate((-8.0, 8.0)):
            prof = [(0.0, 0.0)] + [(7.5 * math.sin(t), 8.5 - 7.5 * math.cos(t)) for t in np.linspace(0.15, math.pi, (12, 8)[lod])]
            prof[-1] = (0.0, 16.0)
            lathe(m, prof, (24, 12)[lod], f"sphere{k}", "paint_white", "farm", M=geom.mat_t(-128.0, y, 0.0), max_w=8.0,
                  density=0.15)
        for k, z in enumerate((3.0, 3.6)):
            tube(m, [(-120.0, 0.0 + 0.7 * k, z), (-30.0, 0.7 * k, z), (-12.0, 12.0 + 0.7 * k, z)], 0.3, (10, 6)[lod],
                 f"prop_line{k}", "galvanised", "pipe", density=0.1, max_len=30.0)
        for k, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
            px, py = sx * (S - 10.0), sy * (S - 10.0)
            tube(m, [(px, py, 0.0), (px, py, 40.0)], 0.4, (16, 8)[lod], f"pole{k}", "galvanised", "pole", density=0.15,
                 max_len=20.0)
            d = np.array([-sx, -sy, 0.0]) / math.sqrt(2)
            box(m, (4.0, 0.8, 1.4), f"lamp{k}", "paint_grey", "pole",
                M=geom.chain(geom.mat_t(px + d[0] * 0.6, py + d[1] * 0.6, 40.5), geom.mat_rz(math.atan2(d[1], d[0]) + math.pi / 2)),
                chamfer=0.04, density=0.3)
    return Geo(root=m, nodes=[], markers=apron_markers(S, tw, depth, 10.0, 40.5, 1.0, (0.0, 0.0, 75.0), 3.2))


def apron_markers(S, tw, depth, inset, lamp_z, lamp_out, aim, mcd):
    """The site's ground fits round the apron (ground_apron: its half size; ground_trench: the trench's half width and depth, at its
    mouth on the +X edge) and the corner floodlights (light_flood_<n>, aimed at the vehicle; size = (MCd, casts shadows))."""
    out = [{"name": "ground_apron", "pos": (0.0, 0.0, 0.0), "axis_z": (0.0, 0.0, 1.0), "size": [S, S]},
           {"name": "ground_trench", "pos": (S, 0.0, -depth), "axis_z": (1.0, 0.0, 0.0), "size": [tw, depth]}]
    for k, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        p = np.array([sx * (S - inset), sy * (S - inset), lamp_z])
        d = np.array([-sx, -sy, 0.0]) / math.sqrt(2)
        lamp = p + d * lamp_out
        beam = np.array(aim) - lamp
        beam /= np.linalg.norm(beam)
        out.append({"name": f"light_flood_{k}", "pos": tuple(float(x) for x in lamp), "axis_z": tuple(float(x) for x in beam),
                    "size": [mcd, 1.0]})
    return out


def pad9_apron_surface(s):
    top = s.t("apron") & (s.N[:, 2] > 0.9) & (s.z > -0.01)
    x, y = s.x, s.y
    s.groove(np.minimum(periodic(x, 7.5), periodic(y, 7.5)), 0.03, 0.01, top, darken=0.5)
    s.tint(np.clip((s.noise(0.03, 4, 31) - 0.45) * 2.2, 0, 1) * 0.35, top, s2l((0.72, 0.70, 0.66)))
    s.tint(np.clip((s.noise(0.2, 4, 32) - 0.55) * 3.0, 0, 1) * 0.25, top, s2l((0.6, 0.58, 0.55)))
    d_tr = np.where(x > -10.0, np.abs(np.abs(y) - 9.0), np.hypot(x + 10.0, np.maximum(np.abs(y) - 9.0, 0)))
    soot(s, top, np.clip(1 - d_tr / 22.0, 0, 1) ** 1.5 * (0.35 + 0.4 * s.noise(0.2, 4, 34)))
    soot(s, top, np.clip(1 - s.r / 30.0, 0, 1) * 0.35)
    edge = top & (x > -10.0) & (np.abs(np.abs(y) - 9.0) < 3.0) & (np.abs(y) > 9.0)
    hatch_ = periodic(x + np.abs(y), 2.4) < 0.6
    s.paint(np.where(hatch_, 1.0, 0.0), edge & (np.abs(np.abs(y) - 9.0) > 0.5), YELLOW, 0.7)
    s.paint(np.where(~hatch_, 1.0, 0.0), edge & (np.abs(np.abs(y) - 9.0) > 0.5), BLACK, 0.7)
    off = top & ~((x > -13.0) & (np.abs(y) < 13.0))
    for rr in (26.0, 26.8):
        s.paint(s.cover(np.abs(s.r - rr), 0.15), off, YELLOW, 0.7)
    s.text(x - 40.0, y + 18.0, "DANGER FLAME TRENCH", 2.2, top, YELLOW)
    s.text(x - 40.0, -y + 18.0 - 36.0, "DANGER FLAME TRENCH", 2.2, top & (y > 0), YELLOW)
    s.text(-y, x + 110.0, "PROPELLANT FARM - NO IGNITION SOURCES", 1.6, top & (x < -100.0), YELLOW)
    s.text(x, y + 60.0, "PAD 39", 6.0, top, WHITE)
    tr = s.t("trench")
    soot(s, tr, 0.55 + 0.35 * s.noise(0.2, 4, 35))
    streaks(s, tr, 0.4, scale=0.2, seed=14, dark=(0.55, 0.5, 0.45))
    farm = s.t("farm")
    s.groove(np.abs(np.abs(s.y) - 0.0) * 0 + periodic(s.z, 3.0), 0.03, 0.006, farm & (np.abs(s.N[:, 2]) < 0.6))
    streaks(s, farm, 0.15, scale=0.3, seed=15)
    s.text(s.x + 128.0, s.z - 5.0, "LOX", 2.0, farm & (s.y > 20) & (s.N[:, 0] > 0.7), BLACK)
    s.text(s.x + 128.0, s.z - 5.0, "CH4", 2.0, farm & (s.y < -20) & (s.N[:, 0] > 0.7), BLACK)


register(PartSpec(
    id="pad9_apron", category="facility", budget_class="facility", out_dir="Facilities", tex=4096,
    build=pad9_apron_geo, surface=pad9_apron_surface, tags=TAGS, stack_role="facility",
    description="LV-9 pad apron, 300 m square, top at z = 0 (pad frame): opening under pad9_mount running as an 18 m "
                "wide, 12 m deep flame trench to the +X edge, low-detail propellant farm at the -X edge (four "
                "horizontal tanks, two spheres, pipe rack), floodlight masts, painted markings and joints.",
    shell={"concrete": (1.0, 2400.0)}, seed=93,
    preview={"az": 30.0, "el": 30.0, "lens": 30.0, "detail": ((-110.0, 0.0, 6.0), 60.0, 18.0, 60.0)}))
