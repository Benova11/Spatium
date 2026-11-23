"""The launch site's own pieces (Sprint 6 T2): site_towers, site_tanks, site_masts, site_assembly.

Site frame, shared by every pad set: origin at SEA LEVEL under the vehicle axis, +Z up, +X east (the flame trench runs east toward the
sea), +Y north. Positions come from site_layout.json (one home, also read by the game's ground builder). The ground under a piece is
the game's (a low coastal plain at +1 to +3.5 m, sunk round a pad set's apron — 12.5 m below sea level for the 9 m pad), so every piece
stands on footings that reach down to z = -15 m: whatever the ground, nothing floats.
"""
import json
import math
from pathlib import Path

import numpy as np

from spatium_art import geom
from spatium_art.geom import Mesh, lathe, prism, box, beam, tube, circle2d
from spatium_art.surface import s2l, PALETTE
from . import PartSpec, Geo, register
from .common import BLACK, periodic, streaks, soot

LAYOUT = json.loads((Path(__file__).parent / "site_layout.json").read_text())
FOOT = -15.0       # every footing reaches down to here (below any ground the game draws)
TAGS = ["member", "leg", "mast", "wire", "plinth", "tank", "skirt", "pipe", "stair", "pole", "lamp", "wall", "roof", "door", "band"]
WHITE = PALETTE["paint_white"][0]
RED = PALETTE["paint_red"][0]


def _plinth(m, key, cx, cy, w, d, top=3.0, yaw=0.0, density=0.05):
    box(m, (w, d, top - FOOT), key, "concrete", "plinth", M=geom.chain(geom.mat_t(cx, cy, (top + FOOT) / 2), geom.mat_rz(yaw)),
        chamfer=0.1, density=density)


# ----------------------------------------------------------------------------------------------- site_towers
def lattice_tower(m, key, cx, cy, height, base_w, top_w, lod, step=8.0):
    """A tapering square lattice mast from FOOT to `height` (legs, horizontals, X-bracing), a fibreglass mast on top."""
    levels = np.arange(FOOT, height + 1e-3, step)
    if levels[-1] < height - 1e-3:
        levels = np.append(levels, height)

    def w_at(z):
        t = (z - FOOT) / (height - FOOT)
        return base_w + (top_w - base_w) * t

    def corners(z):
        h = w_at(z) / 2
        return [(cx - h, cy - h, z), (cx + h, cy - h, z), (cx + h, cy + h, z), (cx - h, cy + h, z)]

    leg_every = (1, 2, 8)[lod]
    for j in range(0, len(levels) - 1, leg_every):
        z0, z1 = levels[j], levels[min(j + leg_every, len(levels) - 1)]
        for k, (a, b) in enumerate(zip(corners(z0), corners(z1))):
            beam(m, a, b, 0.9, 0.9, f"{key}l{k}_{j}", "steel_painted", "member", chamfer=0.02, density=0.15)
    for j, z in enumerate(levels[1:]):
        if (lod == 1 and j % 2) or (lod == 2 and j % 6):
            continue
        c1 = corners(z)
        for k in range(4):
            beam(m, c1[k], c1[(k + 1) % 4], 0.45, 0.5, f"{key}h{j}_{k}", "steel_painted", "member", chamfer=0.012, density=0.15)
            if lod == 0:
                c0 = corners(levels[j])
                p, q = (c0[k], c1[(k + 1) % 4]) if (j + k) % 2 == 0 else (c0[(k + 1) % 4], c1[k])
                beam(m, p, q, 0.3, 0.3, f"{key}d{j}_{k}", "steel_painted", "member", chamfer=0.008, density=0.15)
    top = height
    lathe(m, [(0.0, top), (0.55, top), (0.4, top + 2.0), (0.16, top + 18.0), (0.0, top + 18.5)], (12, 8, 6)[lod], f"{key}mast",
          "paint_white", "mast", M=geom.mat_t(cx, cy, 0.0), max_w=2.0, density=0.3)
    _plinth(m, f"{key}base", cx, cy, base_w + 4.0, base_w + 4.0, top=2.6)
    return np.array([cx, cy, top + 18.0])


def towers_geo(lod):
    m = Mesh("site_towers")
    spec = LAYOUT["lightning_towers"]
    tops = [lattice_tower(m, f"t{k}", x, y, spec["height"], 11.0, 2.6, lod) for k, (x, y) in enumerate(spec["points"])]
    # Catenary wires between the mast tops, sagging over the pad.
    sides = (6, 5, 4)[lod]
    nseg = (24, 12, 6)[lod]
    for k in range(3):
        a, b = tops[k], tops[(k + 1) % 3]
        pts = []
        for i in range(nseg + 1):
            t = i / nseg
            p = a + (b - a) * t
            p[2] -= 4.0 * 30.0 * t * (1 - t)
            pts.append(p)
        tube(m, pts, 0.12, sides, f"wire{k}", "galvanised", "wire", density=0.05, max_len=40.0)
    return Geo(root=m, nodes=[])


def towers_surface(s):
    mem = s.t("member")
    joints = np.clip(1 - periodic(s.z, 8.0) / 0.9, 0, 1)
    s.tint(0.22 * joints * s.noise(2.0, 3, 41), mem, s2l((0.52, 0.36, 0.25)))
    streaks(s, mem, 0.3, scale=0.6, seed=42, dark=(0.70, 0.64, 0.58))
    # Obstruction marking: the top 48 m in alternate red and white bands.
    top = LAYOUT["lightning_towers"]["height"]
    band = (np.floor((s.z - (top - 48.0)) / 8.0) % 2) == 0
    s.paint(np.where(band, 1.0, 0.0), mem & (s.z > top - 48.0), RED, 0.5, 0.0)
    s.paint(np.where(~band, 1.0, 0.0), mem & (s.z > top - 48.0), WHITE, 0.45, 0.0)
    pl = s.t("plinth")
    s.groove(np.minimum(periodic(s.x, 3.0), periodic(s.y, 3.0)), 0.02, 0.006, pl & (s.N[:, 2] > 0.9))
    soot(s, pl, 0.3 * s.noise(0.3, 3, 43))


register(PartSpec(
    id="site_towers", category="facility", budget_class="facility", out_dir="Facilities", tex=4096,
    build=towers_geo, surface=towers_surface, tags=TAGS, stack_role="facility",
    description="Three lightning-protection towers round the pad, site frame (origin at sea level under the vehicle axis): "
                "tapering steel lattices 11 m to 2.6 m square, 236 m tall with 18 m fibreglass masts, red/white bands on the top 48 m, "
                "catenary wires between the mast tops sagging over the pad; footings to z = -15 m.",
    shell={"steel_painted": (0.012, 7850.0)}, seed=101,
    preview={"az": 30.0, "el": 12.0, "lens": 28.0, "detail": ((168.0, 104.0, 200.0), 40.0, 10.0, 40.0)}))


# ----------------------------------------------------------------------------------------------- site_tanks
def sphere_profile(r, cz, n):
    pts = [(0.0, cz - r)]
    for i in range(1, n):
        t = -math.pi / 2 + math.pi * i / n
        pts.append((r * math.cos(t), cz + r * math.sin(t)))
    pts.append((0.0, cz + r))
    return pts


def tanks_geo(lod):
    m = Mesh("site_tanks")
    seg = (48, 24, 12)[lod]
    # The water tower (deluge and sound suppression): six legs, a central riser, a ring girder, an elliptical tank.
    wt = LAYOUT["water_tower"]
    cx, cy = wt["at"]
    H, R = wt["height"], wt["radius"]
    girder = H - 2.0 * R * 0.7
    for k in range(6):
        a = k * math.pi / 3
        foot = (cx + 1.35 * R * math.cos(a), cy + 1.35 * R * math.sin(a), FOOT)
        head = (cx + 0.85 * R * math.cos(a), cy + 0.85 * R * math.sin(a), girder)
        tube(m, [foot, head], 0.7, (12, 8, 6)[lod], f"wleg{k}", "paint_white", "leg", density=0.12, max_len=20.0)
        if lod < 2:
            for zb in np.arange(10.0, girder - 4.0, 16.0):
                b = (k + 1) * math.pi / 3
                t0 = (zb - FOOT) / (girder - FOOT)
                p = np.array(foot) + (np.array(head) - np.array(foot)) * t0
                q = np.array([cx + (1.35 - 0.5 * t0) * R * math.cos(b), cy + (1.35 - 0.5 * t0) * R * math.sin(b), zb])
                tube(m, [p, q], 0.22, 6, f"wbr{k}_{zb:.0f}", "paint_white", "leg", density=0.12)
    tube(m, [(cx, cy, FOOT), (cx, cy, girder + 1.0)], 1.4, (16, 10, 6)[lod], "riser", "paint_white", "pipe", density=0.12, max_len=20.0)
    lathe(m, [(0.0, girder - 0.6), (R * 0.95, girder - 0.6), (R * 0.95, girder + 0.6), (0.0, girder + 0.6)], seg, "girder",
          "steel_painted", "leg", M=geom.mat_t(cx, cy, 0.0), max_w=4.0, density=0.12)
    prof = [(0.0, girder)] + [(R * math.cos(t), girder + R * 0.7 + R * 0.7 * math.sin(t))
                              for t in np.linspace(-math.pi / 2 + 0.25, math.pi / 2, (16, 10, 6)[lod])[0:]]
    prof[-1] = (0.0, girder + 1.4 * R)
    lathe(m, prof, seg, "wtank", "paint_white", "tank", M=geom.mat_t(cx, cy, 0.0), max_w=6.0, density=0.12)
    _plinth(m, "wplinth", cx, cy, 3.2 * R, 3.2 * R, top=2.4)

    # The propellant spheres: insulated double-walled, on a skirt, with a stair and pipe stubs.
    for k, sp in enumerate(LAYOUT["spheres"]):
        sx, sy = sp["at"]
        r = sp["radius"]
        cz = 3.0 + r * 1.35
        lathe(m, sphere_profile(r, cz, (24, 14, 8)[lod]), seg, f"sph{k}", "paint_white", "tank", M=geom.mat_t(sx, sy, 0.0),
              max_w=6.0, density=0.12)
        for j in range(8):
            a = j * math.pi / 4 + math.pi / 8
            foot = (sx + r * 0.95 * math.cos(a), sy + r * 0.95 * math.sin(a), FOOT)
            head = (sx + r * 0.92 * math.cos(a), sy + r * 0.92 * math.sin(a), cz - 0.1)
            tube(m, [foot, head], 0.55, (10, 6, 4)[lod], f"sleg{k}{j}", "steel_painted", "skirt", density=0.12, max_len=15.0)
        if lod < 2:
            tube(m, [(sx + r * 1.2, sy, 3.0), (sx + r * 1.2, sy, cz + r * 0.6), (sx + r * 0.4, sy, cz + r * 1.0)], 0.35, 8,
                 f"stair{k}", "paint_yellow", "stair", density=0.12)
            tube(m, [(sx, sy, cz - r - 0.5), (sx, sy, 2.2), (sx + 45.0 * (1 if sx < 0 else -1), sy * 0.92, 2.2)], 0.45, 8,
                 f"line{k}", "galvanised", "pipe", density=0.12, max_len=20.0)
        _plinth(m, f"splinth{k}", sx, sy, 3.0 * r, 3.0 * r, top=2.6)
    return Geo(root=m, nodes=[])


def tanks_surface(s):
    tank = s.t("tank")
    streaks(s, tank, 0.25, scale=0.8, seed=51, dark=(0.78, 0.74, 0.68))
    s.groove(periodic(s.z, 2.4), 0.015, 0.003, tank & (np.abs(s.N[:, 2]) < 0.8), darken=0.85)
    for sp in LAYOUT["spheres"]:
        sx, sy = sp["at"]
        side = tank & (np.hypot(s.x - sx, s.y - sy) < sp["radius"] * 1.1) & (s.N[:, 0] * (-1 if sx < 0 else 1) < -0.6)
        s.text(s.y - sy, s.z - (3.0 + sp["radius"] * 1.35), sp["label"], sp["radius"] * 0.45, side, BLACK)
    leg = s.t("leg", "skirt")
    streaks(s, leg, 0.3, scale=0.5, seed=52, dark=(0.70, 0.64, 0.58))
    pl = s.t("plinth")
    s.groove(np.minimum(periodic(s.x, 4.0), periodic(s.y, 4.0)), 0.02, 0.006, pl & (s.N[:, 2] > 0.9))
    soot(s, pl, 0.25 * s.noise(0.3, 3, 53))


register(PartSpec(
    id="site_tanks", category="facility", budget_class="facility", out_dir="Facilities", tex=4096,
    build=tanks_geo, surface=tanks_surface, tags=TAGS, stack_role="facility",
    description="The site's tanks, site frame: the deluge water tower (six legs, riser, 88 m to the top of its elliptical tank) and "
                "the two insulated propellant spheres (LOX, methane) on skirts, with stairs and transfer-line stubs; plinths with "
                "footings to z = -15 m.",
    shell={"paint_white": (0.02, 7850.0)}, seed=102,
    preview={"az": 200.0, "el": 10.0, "lens": 28.0, "detail": ((-470.0, 360.0, 60.0), 40.0, 10.0, 70.0)}))


# ----------------------------------------------------------------------------------------------- site_masts
def masts_geo(lod):
    m = Mesh("site_masts")
    spec = LAYOUT["flood_masts"]
    H, R = spec["height"], spec["radius"]
    aim = np.array(spec["aim"], float)
    markers = []
    n = 0
    for k, deg in enumerate(spec["angles_deg"]):
        a = math.radians(deg)
        x, y = R * math.cos(a), R * math.sin(a)
        lathe(m, [(0.0, FOOT), (0.55, FOOT), (0.55, 2.0), (0.32, H), (0.0, H)], (16, 10, 6)[lod], f"pole{k}", "galvanised", "pole",
              M=geom.mat_t(x, y, 0.0), max_w=2.0, density=0.2)
        inward = np.array([-math.cos(a), -math.sin(a), 0.0])
        across = np.array([-inward[1], inward[0], 0.0])
        yaw = math.atan2(inward[1], inward[0])
        box(m, (1.4, 5.2, 0.35), f"frame{k}", "steel_painted", "pole", M=geom.chain(geom.mat_t(x, y, H + 0.2), geom.mat_rz(yaw)),
            chamfer=0.03, density=0.3)
        for j in range(spec["lamps"]):
            off = (j - (spec["lamps"] - 1) / 2) * 2.4
            c = np.array([x, y, H + 1.1]) + across * off + inward * 0.4
            beam_dir = aim - c
            beam_dir /= np.linalg.norm(beam_dir)
            box(m, (1.1, 1.6, 1.2), f"lamp{k}{j}", "paint_grey", "lamp", M=geom.chain(geom.mat_t(*c), geom.mat_rz(yaw)), chamfer=0.05,
                density=0.4)
            markers.append({"name": f"light_flood_{n}", "pos": tuple(float(v) for v in c + beam_dir * 0.8),
                            "axis_z": tuple(float(v) for v in beam_dir), "size": [spec["mcd"], 0.0]})
            n += 1
        _plinth(m, f"base{k}", x, y, 2.4, 2.4, top=2.2, density=0.3)
    return Geo(root=m, nodes=[], markers=markers)


def masts_surface(s):
    pole = s.t("pole")
    streaks(s, pole, 0.25, scale=0.4, seed=61, dark=(0.70, 0.66, 0.62))
    lamp = s.t("lamp")
    # The lamps' faces: dark glass in a grey housing.
    s.paint(np.where(np.abs(s.N[:, 2]) < 0.5, 0.6, 0.0), lamp, PALETTE["paint_black"][0], 0.15, 0.0)


register(PartSpec(
    id="site_masts", category="facility", budget_class="facility", out_dir="Facilities", tex=2048,
    build=masts_geo, surface=masts_surface, tags=TAGS, stack_role="facility",
    description="Six floodlight masts on a 340 m ring round the pad, site frame: 46 m galvanised poles, a head frame with two lamp "
                "housings each; light_flood_<n> markers at the lamp faces aimed at the vehicle (size = MCd, casts shadows: no).",
    shell={"galvanised": (0.008, 7850.0)}, seed=103,
    preview={"az": 30.0, "el": 10.0, "lens": 30.0, "detail": ((320.0, 116.0, 44.0), 40.0, 10.0, 12.0)}))


# ----------------------------------------------------------------------------------------------- site_assembly
def assembly_geo(lod):
    m = Mesh("site_assembly")
    for key, spec, tall in (("vab", LAYOUT["assembly"], True), ("lcc", LAYOUT["control_centre"], False)):
        cx, cy = spec["at"]
        w, d, h = spec["size"]
        yaw = math.radians(spec["yaw_deg"])
        M = geom.chain(geom.mat_t(cx, cy, 0.0), geom.mat_rz(yaw))
        box(m, (w, d, h - FOOT), f"{key}_body", "paint_white", "wall", M=geom.chain(M, geom.mat_t(0, 0, (h + FOOT) / 2)), chamfer=0.4,
            density=0.02)
        if lod < 2:
            box(m, (w + 1.0, d + 1.0, 1.6), f"{key}_roof", "steel_painted", "roof", M=geom.chain(M, geom.mat_t(0, 0, h + 0.8)), chamfer=0.2,
                density=0.02)
        if lod == 0:
            # Roof plant: air handlers and stair housings.
            for k in range(6):
                box(m, (9.0, 6.0, 4.0), f"{key}_plant{k}", "paint_grey", "roof",
                    M=geom.chain(M, geom.mat_t(-w * 0.35 + k * w * 0.14, d * 0.2 * (1 if k % 2 else -1), h + 3.6)), chamfer=0.2, density=0.05)
        if tall and lod < 2:
            # The high bays' doors on the east face (+x in the building's frame): four tall slots, darker, recessed.
            for k in range(4):
                off = -d / 2 + d * (k + 0.5) / 4
                box(m, (2.0, d / 6, h * 0.86), f"{key}_door{k}", "paint_grey", "door",
                    M=geom.chain(M, geom.mat_t(w / 2 + 0.6, off, h * 0.43 + 0.5)), chamfer=0.1, density=0.02)
        if tall:
            # The low bay along the north side.
            box(m, (w * 0.75, d * 0.45, 64.0 - FOOT), f"{key}_lowbay", "paint_white", "wall",
                M=geom.chain(M, geom.mat_t(-w * 0.1, d * 0.72, (64.0 + FOOT) / 2)), chamfer=0.3, density=0.02)
    return Geo(root=m, nodes=[])


def assembly_surface(s):
    wall = s.t("wall")
    side = wall & (np.abs(s.N[:, 2]) < 0.5)
    # Panel courses and mullions, weathered streaks down from the roof line.
    s.groove(periodic(s.z, 6.0), 0.12, 0.02, side, darken=0.8)
    s.groove(periodic(s.x + s.y, 9.0), 0.08, 0.015, side, darken=0.85)
    streaks(s, side, 0.35, scale=3.0, seed=71, dark=(0.72, 0.70, 0.66))
    door = s.t("door")
    s.groove(periodic(s.z, 4.0), 0.1, 0.02, door, darken=0.7)


register(PartSpec(
    id="site_assembly", category="facility", budget_class="facility", out_dir="Facilities", tex=2048,
    build=assembly_geo, surface=assembly_surface, tags=TAGS, stack_role="facility",
    description="The vehicle assembly building (218 x 158 x 160 m, four high-bay doors on its east face, a low bay to the north) and "
                "the control centre beside it, 5.8 km west-south-west of the pad at the crawlerway's end, site frame; seen across "
                "the plain on the horizon, not up close. Generic: no markings or emblems.",
    shell={"paint_white": (0.01, 7850.0)}, seed=104,
    preview={"az": 120.0, "el": 6.0, "lens": 30.0, "detail": ((-5560.0, -1980.0, 80.0), 120.0, 6.0, 500.0)}))
