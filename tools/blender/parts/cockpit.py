"""Crew capsule interior (hero): cockpit_2m5 -- the inside of capsule_2m5, in the capsule's part frame.

Shares capsule_2m5's frame (Blender Z up = stack axis, +Y = crew/hatch side, origin = the capsule's bottom attach plane), so
the game parents it to the capsule's visual at identity. It fits inside the exterior's pressure-vessel profile (the cone
wall r_ext(z) of spacecraft.capsule_profile, less a 16 cm wall) and its window openings are real holes on the exterior's
three windows (spacecraft.CAPSULE_WINDOWS: the glass area, q < 0.82), with the panes in their own slot (`glass`).

Layout: two reclined couches facing +Y (commander left, -X), the commander's eye at EYE looking at a three-facet main
panel (displays left / centre / right at 0.48 m, facing the eye), the two forward windows above the panel's hood, the
hatch window behind the centre display. Lamps, needles, the chute-arm lever and the hand controller are children with
pivots (sidecar `mechanism`); display quads are not modelled -- their frames are the `display_*` markers (position =
screen centre 1 mm proud of the bezel well, direction = towards the eye, `up`, `size` in metres) and Unity builds the
RenderTexture quads on them. `eye_commander` is the eye point (direction = forward, `up`). `light_flood_<n>` are the
panel floodlights (direction = beam). Labels are generic stencils (font.py).
"""
import math
import numpy as np

from spatium_art import geom
from spatium_art.geom import Mesh, lathe, prism, box, beam, tube, fillet, rounded_rect2d, circle2d
from spatium_art.surface import s2l, PALETTE
from . import PartSpec, Geo, register, family as F
from .common import periodic, restyle
from .spacecraft import CAPSULE_WINDOWS

TAU = 2 * math.pi
TAGS = ["liner", "floor", "ceiling", "frame", "glass", "console", "bezel", "screen", "hood", "lamp", "dial", "needle",
        "switch", "guard", "knob", "seat", "seatframe", "strap", "handle", "stow", "locker", "cable", "hatch", "ctrl",
        "flood", "breaker"]

# ---- the pressure vessel (exterior cone r_ext from capsule_profile: (1.24, 0.14) -> (0.70, 1.72))
WALL = 0.16          # backshell + insulation + pressure wall, horizontal
SKIN = 0.012         # the liner's outer face sits this far inside the exterior
Z_FLOOR, Z_CEIL = 0.30, 1.66
TUNNEL_R, Z_HATCH = 0.40, 2.20
SEG = (96, 48, 24)


def r_ext(z):
    return 1.24 - 0.54 * (z - 0.14) / 1.58


def r_in(z):
    return r_ext(z) - WALL


def r_out(z):
    return r_ext(z) - SKIN


def window_openings():
    """(theta_c, half_angle, z0, z1) of each exterior window's glass (q < 0.82 of its frame)."""
    out = []
    for wa, wz, ww, wh in CAPSULE_WINDOWS:
        hw = 0.82 * ww / 2 / r_ext(wz)
        out.append((wa, hw, wz - 0.82 * wh / 2, wz + 0.82 * wh / 2))
    return sorted(out)


# ---- the commander's eye and the main panel (three facets facing the eye)
EYE = np.array([-0.30, -0.33, 1.10])
EYE_PITCH = math.radians(-5.0)           # the default look: down onto the panel, the windows above it
PANEL_DIST = 0.50
PANEL_PITCH = math.radians(-11.0)
FACET_YAW = 2 * math.atan(0.145 / 0.50)   # adjacent 0.29 m facets meet at 0.50 m (32.3 deg): all three in a 70 deg view
FACET_W, FACET_TOP, FACET_BOT = 0.29, 0.135, -0.37
DISPLAY_W, DISPLAY_H = 0.26, 0.195       # 4:3 screens; Unity's RenderTexture quads take this size


def _dir(yaw, pitch):
    """Unit vector: yaw positive towards -X (left) from +Y, pitch positive up."""
    return np.array([-math.sin(yaw) * math.cos(pitch), math.cos(yaw) * math.cos(pitch), math.sin(pitch)])


def facet(name, yaw, pitch=PANEL_PITCH, dist=PANEL_DIST, eye=None):
    eye = EYE if eye is None else eye
    f = _dir(yaw, pitch)
    c = -f                                   # towards the eye
    a = np.array([f[1], -f[0], 0.0])
    a /= np.linalg.norm(a)                   # right (horizontal)
    b = np.cross(c, a)                       # up the facet
    b /= np.linalg.norm(b)
    o = eye + dist * f
    M = np.eye(4)
    M[:3, 0], M[:3, 1], M[:3, 2], M[:3, 3] = a, b, c, o
    return {"name": name, "o": o, "a": a, "b": b, "c": c, "M": M}


FACETS = [facet("left", FACET_YAW), facet("centre", 0.0), facet("right", -FACET_YAW)]
FAC = {f["name"]: f for f in FACETS}
PILOT_EYE = EYE * np.array([-1.0, 1.0, 1.0])
PILOT = facet("pilot", 0.0, eye=PILOT_EYE)                         # the pilot's breaker panel, facing the pilot
SIDE = facet("side", 2 * FACET_YAW, pitch=math.radians(-35.0), dist=0.42)   # low on the commander's left


def at(fc, a, b, c=0.0):
    """Facet-local point -> part space."""
    return fc["o"] + a * fc["a"] + b * fc["b"] + c * fc["c"]


def fm(fc, a=0.0, b=0.0, c=0.0, rot=None):
    M = geom.chain(fc["M"], geom.mat_t(a, b, c))
    return M if rot is None else geom.chain(M, rot)


# ---- instruments on the facets (facet, a, b): one home for each, read by geometry, surface and markers
LAMPS = [  # name, facet, a, b, w, h, label lines, lit colour (linear)
    ("lamp_master_alarm", "left", -0.065, -0.165, 0.085, 0.048, ("MASTER", "ALARM"), (1.0, 0.10, 0.06)),
    ("lamp_master_caution", "left", 0.065, -0.165, 0.085, 0.048, ("MASTER", "CAUTION"), (1.0, 0.62, 0.10)),
    ("lamp_contact", "centre", -0.105, -0.160, 0.062, 0.036, ("CONTACT",), (1.0, 0.70, 0.22)),
    ("lamp_drogue", "centre", -0.035, -0.160, 0.062, 0.036, ("DROGUE",), (1.0, 0.70, 0.22)),
    ("lamp_main", "centre", 0.035, -0.160, 0.062, 0.036, ("MAIN",), (1.0, 0.70, 0.22)),
    ("lamp_stage", "centre", 0.105, -0.160, 0.062, 0.036, ("STAGE",), (1.0, 0.70, 0.22)),
]
TIMER = ("centre", -0.035, -0.245, 0.150, 0.042)          # facet, a, b, w, h (RenderTexture quad)
DIAL = ("right", -0.075, -0.245, 0.058)                   # facet, a, b, radius (G meter)
DIAL_SCALE = {"min_g": 0.0, "max_g": 12.0, "start_deg": -135.0, "sweep_deg": 270.0}
SWITCHES = [(-0.115, -0.265), (-0.045, -0.265), (0.025, -0.265), (0.095, -0.265)]   # left facet; [0] = CHUTE ARM
SWITCH_LABELS = ("CHUTE ARM", "PYRO A", "PYRO B", "LOGIC")
CHUTE_ON_DEG = 50.0
KNOBS = [("right", 0.075, -0.205, "DISPLAY"), ("right", 0.075, -0.300, "FLOOD"), ("centre", 0.105, -0.250, "TIMER")]

# hand controller: on a pedestal by the commander's right hand
CTRL_PIVOT = np.array([0.0, -0.02, 0.70])
CTRL_MAX_DEG = 15.0


# ----------------------------------------------------------------------------------------------- geometry
def wall(m, lod):
    """The cone wall as closed angular pieces around the window openings (each window a real hole), the floor slab, the
    ceiling ring with the docking tunnel; the glass panes (slot 1) sit in the holes."""
    wins = window_openings()
    cuts = []
    a = 0.0
    for th, hw, z0, z1 in wins:
        if th - hw > a + 1e-6:
            cuts.append((a, th - hw, None))
        cuts.append((th - hw, th + hw, (z0, z1)))
        a = th + hw
    if a < TAU - 1e-6:
        cuts.append((a, TAU, None))
    dens = lambda rmin, rmax, kind: 0.9

    def piece(key, a0, a1, z0, z1):
        prof = [(r_in(z0), z0), (r_out(z0), z0), (r_out(z1), z1), (r_in(z1), z1)]
        seg = max(2, int(round(SEG[lod] * (a1 - a0) / TAU)))
        lathe(m, prof, seg, key, "blanket_aft", "liner", closed=True, arc=(a0, a1), max_w=1.2, density=dens)

    for k, (a0, a1, win) in enumerate(cuts):
        if win is None:
            piece(f"wall{k}", a0, a1, Z_FLOOR, Z_CEIL)
        else:
            piece(f"wall{k}lo", a0, a1, Z_FLOOR, win[0])
            piece(f"wall{k}hi", a0, a1, win[1], Z_CEIL)
            zg0, zg1 = win
            rg = lambda z: r_ext(z) - 0.06
            pane = [(rg(zg0) - 0.004, zg0), (rg(zg0) + 0.004, zg0), (rg(zg1) + 0.004, zg1), (rg(zg1) - 0.004, zg1)]
            lathe(m, pane, max(2, (8, 4, 2)[lod]), f"glass{k}", "paint_black", "glass", slot=1, closed=True, arc=(a0, a1),
                  density=0.05)
    # floor slab
    lathe(m, [(0.0, 0.16), (r_out(0.16), 0.16), (r_out(Z_FLOOR), Z_FLOOR), (0.0, Z_FLOOR)], SEG[lod], "floor", "paint_dark",
          "floor", density=0.8)
    # ceiling ring and docking tunnel (closed: the hatch face at Z_HATCH faces down into the cabin)
    prof = [(TUNNEL_R, Z_CEIL), (r_out(Z_CEIL), Z_CEIL), (0.68, 1.72), (0.61, 1.80), (0.61, 2.26), (0.0, 2.26), (0.0, Z_HATCH),
            (TUNNEL_R, Z_HATCH)]
    lathe(m, prof, SEG[lod], "ceiling", "paint_grey", "ceiling", closed=True, density=0.5)


def cone_frame(theta, z, inset=0.0):
    """Frame on the inner cone wall at (theta, z): x = tangent (+theta), y = up the slope, z = into the cabin."""
    n_out = np.array([math.cos(theta), math.sin(theta), 0.342])
    n_out /= np.linalg.norm(n_out)
    x = np.array([math.sin(theta), -math.cos(theta), 0.0])   # right as seen from the cabin
    zc = -n_out
    y = np.cross(zc, x)
    p = np.array([r_in(z) * math.cos(theta), r_in(z) * math.sin(theta), z]) + zc * inset
    M = np.eye(4)
    M[:3, 0], M[:3, 1], M[:3, 2], M[:3, 3] = x, y, zc, p
    return M


def window_frames(m, lod):
    segs = (4, 2, 1)[lod]
    for k, (th, hw, z0, z1) in enumerate(window_openings()):
        zc = 0.5 * (z0 + z1)
        w = 2 * hw * r_in(zc) + 0.012
        h = (z1 - z0) * 1.057 + 0.012
        M = cone_frame(th, zc)
        outer = rounded_rect2d(w + 0.09, h + 0.09, 0.034, segs)   # corner != the 0.045 margin: no T-junction in the cap
        hole = list(reversed(rounded_rect2d(w, h, 0.012, segs)))
        prism(m, outer, -0.02, 0.022, f"wframe{k}", "titanium", "frame", M=M, holes=[hole], density=1.6)
        if lod < 2:  # grab handle under each window
            p0 = geom.apply(M, [(-w / 2, -h / 2 - 0.075, 0.0)])[0]
            p1 = geom.apply(M, [(w / 2, -h / 2 - 0.075, 0.0)])[0]
            q0 = geom.apply(M, [(-w / 2, -h / 2 - 0.075, 0.05)])[0]
            q1 = geom.apply(M, [(w / 2, -h / 2 - 0.075, 0.05)])[0]
            tube(m, geom.fillet3d([p0, q0, q1, p1], 0.02, (3, 2)[lod]), 0.011, (10, 6)[lod], f"wgrab{k}", "stainless",
                 "handle", density=1.0)


def panel(m, lod):
    """The three facets: plate, display bezels and wells, hood, lamp housings, the timer window, the dial, switches,
    knobs, and the console body behind them down to the floor."""
    segs = (3, 2, 1)[lod]
    for fc in FACETS:
        n = fc["name"]
        hgt = FACET_TOP - FACET_BOT
        box(m, (FACET_W, hgt, 0.03), f"plate_{n}", "paint_dark", "console", M=fm(fc, 0, (FACET_TOP + FACET_BOT) / 2, -0.015),
            chamfer=0.004, density=3.0)
        # console body behind the plate (to the wall); hidden faces get little texture
        box(m, (FACET_W - 0.01, hgt - 0.02, 0.16), f"body_{n}", "paint_dark", "console",
            M=fm(fc, 0, (FACET_TOP + FACET_BOT) / 2, -0.11), chamfer=0.01, density=0.3)
        # display bezel ring and well
        outer = rounded_rect2d(DISPLAY_W + 0.034, DISPLAY_H + 0.034, 0.014, segs)
        hole = list(reversed(rounded_rect2d(DISPLAY_W + 0.004, DISPLAY_H + 0.004, 0.004, segs)))
        prism(m, outer, 0.0, 0.010, f"bezel_{n}", "paint_black", "bezel", M=fm(fc), holes=[hole], density=3.5)
        box(m, (DISPLAY_W + 0.006, DISPLAY_H + 0.006, 0.004), f"screen_{n}", "paint_black", "screen", M=fm(fc, 0, 0, 0.002),
            chamfer=0.001, density=0.15)
        # hood over the facet (the glareshield)
        box(m, (FACET_W + 0.004, 0.018, 0.075), f"hood_{n}", "paint_dark", "hood", M=fm(fc, 0, FACET_TOP + 0.004, 0.030),
            chamfer=0.006, density=1.5)
        if lod < 2:  # bezel side buttons (soft keys, four each side)
            for side in (-1, 1):
                for j in range(4):
                    box(m, (0.012, 0.016, 0.008), f"key_{n}{side}{j}", "rubber_black", "knob",
                        M=fm(fc, side * (DISPLAY_W / 2 + 0.010), 0.075 - j * 0.05, 0.012), chamfer=0.002, density=1.5)
    # lamp housings (the lenses are children)
    for name, f_, a, b, w, h, _, _ in LAMPS:
        box(m, (w + 0.012, h + 0.012, 0.012), f"lh_{name}", "paint_black", "bezel", M=fm(FAC[f_], a, b, 0.006), chamfer=0.002,
            density=3.0)
    # event timer window
    f_, a, b, w, h = TIMER
    outer = rounded_rect2d(w + 0.022, h + 0.022, 0.006, segs)
    hole = list(reversed(rounded_rect2d(w + 0.002, h + 0.002, 0.002, segs)))
    prism(m, outer, 0.0, 0.009, "timer_bezel", "paint_black", "bezel", M=fm(FAC[f_], a, b), holes=[hole], density=3.0)
    box(m, (w + 0.004, h + 0.004, 0.004), "timer_well", "paint_black", "screen", M=fm(FAC[f_], a, b, 0.002), chamfer=0.001,
        density=0.2)
    # G meter dial: case and face (the needles are children)
    f_, a, b, R = DIAL
    prof = [(0.0, -0.004), (R + 0.006, -0.004), (R + 0.006, 0.016), (R - 0.001, 0.016), (R - 0.004, 0.006), (0.0, 0.006)]
    lathe(m, fillet(prof, [0, 0.003, 0.003, 0.002, 0.002, 0], segs - 1 if segs > 1 else 0), (48, 24, 12)[lod], "dial",
          "paint_black", "dial", M=fm(FAC[f_], a, b), density=5.0)
    # switches on the left facet: bases; the chute-arm lever is a child, the others are fixed levers
    for k, (a, b) in enumerate(SWITCHES):
        fc = FAC["left"]
        box(m, (0.030, 0.036, 0.010), f"swb{k}", "stainless", "switch", M=fm(fc, a, b, 0.005), chamfer=0.002, density=2.0)
        if k == 0:
            # the red guard over the chute-arm switch (hinged up: open)
            box(m, (0.036, 0.006, 0.040), "guard", "paint_red", "guard", M=fm(fc, a, b + 0.040, 0.030,
                rot=geom.mat_rx(math.radians(-10))), chamfer=0.002, density=3.0)
            for s_ in (-1, 1):
                box(m, (0.004, 0.012, 0.012), f"guardhinge{s_}", "stainless", "switch", M=fm(fc, a + s_ * 0.016, b + 0.022, 0.012),
                    chamfer=0.001, density=1.0)
        elif lod < 2:
            lever = at(fc, a, b, 0.008)
            tip = lever + 0.030 * (0.94 * fc["c"] - 0.34 * fc["b"])
            tube(m, [lever, tip], 0.0035, (8, 6)[lod], f"lever{k}", "stainless", "switch", density=1.5)
    # knobs
    for k, (f_, a, b, _) in enumerate(KNOBS):
        lathe(m, fillet([(0.0, 0.0), (0.016, 0.0), (0.016, 0.014), (0.012, 0.020), (0.0, 0.020)], [0, 0.002, 0.003, 0.003, 0],
                        segs - 1 if segs > 1 else 0), (20, 12, 8)[lod], f"knob{k}", "rubber_black", "knob", M=fm(FAC[f_], a, b),
              density=2.0)
    # pilot-side panel (switches and breakers; no displays)
    fc = PILOT
    box(m, (0.30, 0.46, 0.03), "plate_pilot", "paint_dark", "console", M=fm(fc, 0.0, -0.10, -0.015), chamfer=0.004, density=2.0)
    box(m, (0.29, 0.44, 0.14), "body_pilot", "paint_dark", "console", M=fm(fc, 0.0, -0.10, -0.10), chamfer=0.01, density=0.3)
    if lod < 2:
        for r_ in range(3):
            for c_ in range(6):
                lathe(m, [(0.0, 0.0), (0.0075, 0.0), (0.0075, 0.012), (0.0, 0.012)], (10, 6)[lod], f"brk{r_}{c_}", "paint_black",
                      "breaker", closed=False, M=fm(fc, -0.11 + c_ * 0.044, 0.07 - r_ * 0.06), density=1.0)
        for k in range(4):
            box(m, (0.030, 0.036, 0.010), f"pswb{k}", "stainless", "switch", M=fm(fc, -0.09 + k * 0.06, -0.20, 0.005), chamfer=0.002,
                density=1.5)
            lever = at(fc, -0.09 + k * 0.06, -0.20, 0.008)
            tube(m, [lever, lever + 0.03 * (0.94 * fc["c"] + 0.34 * fc["b"])], 0.0035, (8, 6)[lod], f"plever{k}", "stainless",
                 "switch", density=1.5)
    # left side console (below the window, beside the commander)
    fl = SIDE
    box(m, (0.26, 0.34, 0.03), "plate_side", "paint_dark", "console", M=fm(fl, 0.0, -0.16, -0.015), chamfer=0.004, density=1.5)
    box(m, (0.25, 0.32, 0.12), "body_side", "paint_dark", "console", M=fm(fl, 0.0, -0.16, -0.09), chamfer=0.01, density=0.3)
    # pedestal under the panel's centre (hand controller mount) down to the floor
    beam(m, (CTRL_PIVOT[0], CTRL_PIVOT[1] + 0.02, Z_FLOOR), (CTRL_PIVOT[0], CTRL_PIVOT[1] + 0.02, CTRL_PIVOT[2] - 0.02), 0.12, 0.16,
         "pedestal", "paint_dark", "console", chamfer=0.012, density=0.8)
    box(m, (0.13, 0.17, 0.02), "pedestal_top", "paint_black", "bezel", M=geom.mat_t(CTRL_PIVOT[0], CTRL_PIVOT[1] + 0.02,
        CTRL_PIVOT[2] - 0.01), chamfer=0.004, density=1.5)


def floods(m, lod):
    """Panel floodlights: small housings under the hood's ends, aimed at the panel. Returns their markers."""
    out = []
    for k, (fname, a) in enumerate((("left", -0.10), ("centre", 0.0), ("right", 0.10))):
        fc = FAC[fname]
        p = at(fc, a, FACET_TOP + 0.010, 0.085)
        tgt = at(fc, a * 0.6, -0.12, 0.0)
        d = (tgt - p) / np.linalg.norm(tgt - p)
        lathe(m, [(0.0, -0.02), (0.016, -0.02), (0.016, 0.004), (0.0, 0.004)], (16, 10, 6)[lod], f"flood{k}", "paint_black", "flood",
              M=geom.chain(geom.mat_t(*p), geom.mat_align_z(d)), density=1.5)
        out.append({"name": f"light_flood_{k}", "pos": tuple(p + d * 0.006), "axis_z": tuple(d)})
    # two cabin floods on the ceiling ring, over the couches, aimed down past the crew onto the panel
    for k, x in enumerate((-0.30, 0.30)):
        p = np.array([x, -0.30, Z_CEIL - 0.012])
        tgt = np.array([x * 0.8, 0.15, 0.85])
        d = (tgt - p) / np.linalg.norm(tgt - p)
        lathe(m, [(0.0, -0.03), (0.035, -0.03), (0.040, 0.006), (0.0, 0.006)], (20, 12, 6)[lod], f"cflood{k}", "paint_grey", "flood",
              M=geom.chain(geom.mat_t(*p), geom.mat_align_z(d)), density=1.0)
        out.append({"name": f"light_flood_{3 + k}", "pos": tuple(p + d * 0.010), "axis_z": tuple(d)})
    return out


def seat(m, lod, x, key):
    """A reclined couch: cushions (beige), aluminium frame, headrest, harness."""
    recline = math.radians(30)
    hip = np.array([x, -0.12, 0.58])
    up = np.array([0.0, -math.sin(recline), math.cos(recline)])
    head = hip + up * 0.60
    w = 0.44
    beam(m, hip + up * 0.04 + np.array([0, 0, 0.0]), hip + up * 0.50, w, 0.09, f"{key}back", "blanket_aft", "seat", chamfer=0.03,
         density=1.0, up=(0, 1, 0))
    beam(m, head - up * 0.06, head + up * 0.12, 0.26, 0.10, f"{key}head", "blanket_aft", "seat", chamfer=0.03, density=1.0,
         up=(0, 1, 0))
    knee = np.array([x, 0.25, 0.60])
    beam(m, hip + np.array([0, 0.02, -0.03]), knee, w, 0.08, f"{key}pan", "blanket_aft", "seat", chamfer=0.03, density=1.0,
         up=(0, 0, 1))
    foot = np.array([x, 0.33, 0.36])
    beam(m, knee + np.array([0, 0.01, -0.03]), foot, w - 0.06, 0.06, f"{key}leg", "blanket_aft", "seat", chamfer=0.025,
         density=0.8, up=(0, 1, 0))
    # frame rails and struts
    sides = (12, 8, 6)[lod]
    for s_ in (-1, 1):
        xo = x + s_ * (w / 2 + 0.02)
        rail = [np.array([xo, foot[1], foot[2] - 0.02]), np.array([xo, knee[1], knee[2] - 0.05]),
                np.array([xo, hip[1], hip[2] - 0.06]), np.array([xo, head[1] - 0.04, head[2] - 0.05])]
        tube(m, geom.fillet3d(rail, 0.05, (3, 2, 1)[lod]), 0.016, sides, f"{key}rail{s_}", "al_li", "seatframe", density=0.8)
        for k, p in enumerate((hip, knee)):
            tube(m, [np.array([xo, p[1], Z_FLOOR]), np.array([xo, p[1], p[2] - 0.06])], 0.018, sides, f"{key}strut{s_}{k}",
                 "al_li", "seatframe", density=0.6)
        # armrest
        a0 = hip + up * 0.10 + np.array([s_ * (w / 2 + 0.03), 0.0, 0.10])
        beam(m, a0, a0 + np.array([0, 0.28, -0.02]), 0.05, 0.035, f"{key}arm{s_}", "rubber_black", "seatframe", chamfer=0.012,
             density=0.8)
    if lod < 2:  # harness: two shoulder straps and a lap belt with a buckle
        for s_ in (-1, 1):
            p0 = head - up * 0.08 + np.array([s_ * 0.09, 0.05, 0.0])
            p1 = hip + up * 0.10 + np.array([s_ * 0.05, 0.075, 0.0])
            beam(m, p0, p1, 0.045, 0.004, f"{key}strap{s_}", "paint_grey", "strap", chamfer=0.001, density=1.2, up=(0, 1, 0))
        beam(m, hip + np.array([-0.20, 0.10, 0.06]), hip + np.array([0.20, 0.10, 0.06]), 0.045, 0.004, f"{key}lap", "paint_grey",
             "strap", chamfer=0.001, density=1.2, up=(0, 0, 1))
        box(m, (0.07, 0.05, 0.014), f"{key}buckle", "stainless", "handle", M=geom.mat_t(*(hip + np.array([0, 0.12, 0.08]))),
            chamfer=0.004, density=1.5)
    return head


def stowage(m, lod):
    """Padded bags strapped to the side walls (as in the mood frame), aft lockers, cable runs, handholds, the hatch."""
    for k, (th, z, w, h) in enumerate(((math.radians(196), 1.18, 0.40, 0.28), (math.radians(-16), 1.18, 0.40, 0.28),
                                        (math.radians(222), 0.82, 0.36, 0.26), (math.radians(-42), 0.82, 0.36, 0.26))):
        M = cone_frame(th, z, inset=0.07)
        box(m, (w, h, 0.14), f"bag{k}", "blanket_aft", "stow", M=M, chamfer=0.04, density=0.8)
        if lod < 2:
            for s_ in (-1, 1):
                box(m, (0.04, h + 0.02, 0.150), f"bagstrap{k}{s_}", "paint_grey", "strap", M=geom.chain(M, geom.mat_t(s_ * w * 0.3, 0, 0.002)),
                    chamfer=0.004, density=0.8)
    for k, th in enumerate((math.radians(250), math.radians(290))):
        M = cone_frame(th, 0.52, inset=0.09)
        box(m, (0.42, 0.34, 0.18), f"locker{k}", "paint_grey", "locker", M=M, chamfer=0.01, density=0.9)
    if lod < 2:
        # cable runs: bundles along the wall from the floor to the ceiling, and under the panel
        for k, th in enumerate((math.radians(160), math.radians(20), math.radians(235), math.radians(305))):
            pts = []
            for z in np.linspace(Z_FLOOR + 0.02, Z_CEIL - 0.02, 6):
                r = r_in(z) - 0.03
                pts.append((r * math.cos(th), r * math.sin(th), z))
            for j, off in enumerate((-0.025, 0.0, 0.025)):
                t = np.array([-math.sin(th), math.cos(th), 0.0]) * off
                tube(m, [np.array(p) + t for p in pts], 0.010 if j != 1 else 0.014, (8, 6)[lod], f"cable{k}{j}",
                     "rubber_black" if j != 1 else "paint_grey", "cable", density=0.4)
        for k, (fname, a) in enumerate((("left", -0.12), ("centre", 0.0), ("right", 0.12))):
            fc = FAC[fname]
            p0 = at(fc, a, FACET_BOT - 0.02, -0.12)
            p1 = np.array([p0[0], p0[1] + 0.15, Z_FLOOR + 0.02])
            tube(m, [p0, p0 + np.array([0, 0.05, -0.15]), p1], 0.012, (8, 6)[lod], f"pcable{k}", "rubber_black", "cable",
                 density=0.4)
        # handholds on the hood's top edge and the tunnel rim
        for k, fname in enumerate(("left", "right")):
            fc = FAC[fname]
            q0, q1 = at(fc, -0.09, FACET_TOP + 0.016, 0.05), at(fc, 0.09, FACET_TOP + 0.016, 0.05)
            u = fc["b"] * 0.035
            tube(m, geom.fillet3d([q0, q0 + u, q1 + u, q1], 0.012, (3, 2)[lod]), 0.009, (10, 6)[lod], f"hold{k}", "stainless",
                 "handle", density=1.0)
        for k in range(4):
            th = k * math.pi / 2 + math.pi / 4
            c, s_ = math.cos(th), math.sin(th)
            t = np.array([-s_, c, 0.0])
            base = np.array([c * (TUNNEL_R + 0.03), s_ * (TUNNEL_R + 0.03), Z_CEIL])
            tube(m, geom.fillet3d([base - t * 0.08, base - t * 0.08 + np.array([0, 0, -0.04]), base + t * 0.08 + np.array([0, 0, -0.04]),
                                   base + t * 0.08], 0.012, (3, 2)[lod]), 0.009, (10, 6)[lod], f"thold{k}", "stainless", "handle",
                 density=1.0)
    # the docking hatch at the tunnel's top: a dished door with its handwheel
    lathe(m, [(0.0, Z_HATCH - 0.05), (0.36, Z_HATCH - 0.05), (0.38, Z_HATCH - 0.02), (0.38, Z_HATCH - 0.001), (0.0, Z_HATCH - 0.001)],
          (48, 24, 12)[lod], "hatch", "paint_grey", "hatch", closed=False, density=0.8)
    if lod < 2:
        ring = [(0.12 * math.cos(t), 0.12 * math.sin(t), Z_HATCH - 0.10) for t in np.linspace(0, TAU, 17)]
        tube(m, ring, 0.010, (8, 6)[lod], "wheel", "stainless", "handle", density=0.8)
        for k in range(3):
            t = k * TAU / 3
            tube(m, [(0, 0, Z_HATCH - 0.05), (0.115 * math.cos(t), 0.115 * math.sin(t), Z_HATCH - 0.10)], 0.007, (6, 4)[lod],
                 f"spoke{k}", "stainless", "handle", density=0.5)


# ---- children
def lamp_child(name, f_, a, b, w, h):
    m = Mesh(name)
    box(m, (w, h, 0.010), "lens", "composite_black", "lamp", M=fm(FAC[f_], a, b, 0.014), chamfer=0.0025, density=8.0)
    return (name, m, tuple(at(FAC[f_], a, b, 0.014)))


def needle_child(name, length, width, c, mat, lod):
    f_, a, b, R = DIAL
    fc = FAC[f_]
    m = Mesh(name)
    box(m, (width, length, 0.0016), "blade", mat, "needle", M=fm(fc, a, b + length / 2 - 0.008, c), chamfer=0.0004, density=6.0)
    lathe(m, [(0.0, -0.002), (0.0065, -0.002), (0.0065, 0.003), (0.0, 0.003)], (16, 10, 6)[lod], "hub", "paint_black", "needle",
          closed=False, M=fm(fc, a, b, c), density=4.0)
    return (name, m, tuple(at(fc, a, b, c)))


def chute_lever(lod):
    fc = FAC["left"]
    a, b = SWITCHES[0]
    m = Mesh("chute_arm")
    base = at(fc, a, b, 0.010)
    v = 0.94 * fc["c"] - 0.34 * fc["b"]       # authored down (SAFE)
    tube(m, [base, base + 0.032 * v], 0.0038, (10, 8, 6)[lod], "lever", "stainless", "switch", density=2.0)
    lathe(m, [(0.0, 0.0), (0.006, 0.0), (0.006, 0.010), (0.0, 0.012)], (12, 8, 6)[lod], "tip", "stainless", "switch", closed=False,
          M=geom.chain(geom.mat_t(*(base + 0.030 * v)), geom.mat_align_z(v)), density=2.0)
    axis = np.cross(v, fc["b"])
    axis /= np.linalg.norm(axis)
    return ("chute_arm", m, tuple(base)), axis


def hand_controller(lod):
    m = Mesh("hand_controller")
    p = CTRL_PIVOT
    lathe(m, fillet([(0.0, 0.0), (0.045, 0.0), (0.045, 0.010), (0.022, 0.035), (0.0, 0.040)], [0, 0.004, 0.01, 0.01, 0],
                    (2, 1, 0)[lod]), (20, 12, 8)[lod], "boot", "rubber_black", "ctrl", closed=False,
          M=geom.mat_t(*(p - np.array([0, 0, 0.004]))), density=1.5)
    tube(m, [p + np.array([0, 0, 0.03]), p + np.array([0, 0.0, 0.07])], 0.012, (12, 8, 6)[lod], "stem", "stainless", "ctrl", density=1.5)
    grip = fillet([(0.0, 0.0), (0.020, 0.0), (0.024, 0.04), (0.022, 0.09), (0.026, 0.11), (0.014, 0.125), (0.0, 0.128)],
                  [0, 0.006, 0.02, 0.02, 0.008, 0.008, 0], (3, 2, 1)[lod])
    lathe(m, grip, (24, 14, 8)[lod], "grip", "rubber_black", "ctrl", closed=False,
          M=geom.chain(geom.mat_t(*(p + np.array([0, 0, 0.065]))), geom.mat_rx(math.radians(-8))), density=1.5)
    box(m, (0.018, 0.012, 0.03), "trigger", "paint_grey", "ctrl", M=geom.mat_t(*(p + np.array([0, 0.026, 0.12]))), chamfer=0.003,
        density=1.5)
    box(m, (0.012, 0.012, 0.010), "thumb", "paint_red", "ctrl", M=geom.mat_t(*(p + np.array([-0.012, 0.0, 0.196]))), chamfer=0.003,
        density=1.5)
    return ("hand_controller", m, tuple(p))


def cockpit_geo(lod):
    m = Mesh("cockpit")
    wall(m, lod)
    window_frames(m, lod)
    panel(m, lod)
    markers = floods(m, lod)
    seat(m, lod, -0.30, "cdr")
    seat(m, lod, 0.30, "plt")
    stowage(m, lod)

    children = [lamp_child(n, f_, a, b, w, h) for n, f_, a, b, w, h, _, _ in LAMPS]
    children.append(needle_child("g_needle", 0.050, 0.0045, 0.010, "paint_white", lod))
    children.append(needle_child("g_needle_max", 0.054, 0.0025, 0.0075, "paint_yellow", lod))
    lever, lever_axis = chute_lever(lod)
    children.append(lever)
    children.append(hand_controller(lod))

    fwd = _dir(0.0, EYE_PITCH)
    up = np.cross(np.array([1.0, 0.0, 0.0]), fwd)
    markers.append({"name": "eye_commander", "pos": tuple(EYE), "axis_z": tuple(fwd), "up": [round(float(x), 5) for x in up]})
    for fc in FACETS:
        markers.append({"name": f"display_{fc['name']}", "pos": tuple(at(fc, 0, 0, 0.0045)), "axis_z": tuple(fc["c"]),
                        "up": [round(float(x), 5) for x in fc["b"]], "size": [DISPLAY_W, DISPLAY_H]})
    f_, a, b, w, h = TIMER
    markers.append({"name": "display_timer", "pos": tuple(at(FAC[f_], a, b, 0.0045)), "axis_z": tuple(FAC[f_]["c"]),
                    "up": [round(float(x), 5) for x in FAC[f_]["b"]], "size": [w, h]})

    dial_fc = FAC[DIAL[0]]
    cw = [round(float(x), 6) for x in -dial_fc["c"]]   # clockwise as seen from the eye = about -normal
    mech = {
        "type": "cockpit",
        "host": "capsule_2m5",
        "axes": "right-handed (Blender part space): +angle about an axis turns by the right-hand rule",
        "frame": "capsule_2m5 part frame (Blender): parent the interior to the capsule's visual at identity",
        "eye": {"marker": "eye_commander"},
        "g_meter": dict(DIAL_SCALE, needles=["g_needle", "g_needle_max"], axis=cw,
                        note="angle 0 = authored (needle up the dial); g -> start_deg + (g - min_g) / (max_g - min_g) * sweep_deg"),
        "chute_arm": {"object": "chute_arm", "axis": [round(float(x), 6) for x in lever_axis], "on_deg": CHUTE_ON_DEG,
                      "note": "authored SAFE (down); ARMED = on_deg about axis"},
        "hand_controller": {"object": "hand_controller", "pitch_axis": [-1.0, 0.0, 0.0], "roll_axis": [0.0, 1.0, 0.0],
                            "yaw_axis": [0.0, 0.0, -1.0], "max_deg": CTRL_MAX_DEG,
                            "note": "positive pitch = stick forward (+Y), roll = stick right, yaw = twist"},
        "lamps": [{"object": n, "colour": list(col), "label": " ".join(lab)} for n, _, _, _, _, _, lab, col in LAMPS],
    }
    return Geo(root=m, children=children, markers=markers, mechanism=mech)


# ----------------------------------------------------------------------------------------------- surface
LIGHT_INK = tuple(s2l((0.80, 0.80, 0.76)))
DIM_INK = tuple(s2l((0.55, 0.55, 0.52)))
SCREEN = tuple(s2l((0.018, 0.020, 0.024)))


def facet_coords(s, fc):
    d = s.P - fc["o"][None, :]
    return d @ fc["a"], d @ fc["b"], d @ fc["c"]


def text_lines(s, a, b, lines, h, sel, colour, gap=1.45):
    n = len(lines)
    for i, ln in enumerate(lines):
        s.text(a, b - (i - (n - 1) / 2) * (-h * gap), ln, h, sel, colour)


def cockpit_surface(s):
    s.ao = 0.45 + 0.55 * s.ao   # an enclosed cabin: AO keeps the corners, not the whole room, dark
    z = s.z
    liner = s.t("liner")
    inner = liner & (s.r < r_in(np.clip(z, 0.2, 1.7)) + 0.02)
    # lower wall: grey metal close-out panels with fasteners; upper wall: quilted beige blankets with stitch lines
    low = inner & (z < 0.78)
    restyle(s, low, "paint_grey")
    arcw = s.th * np.maximum(s.r, 0.3)
    seam = np.minimum(periodic(arcw, 0.42), periodic(z - Z_FLOOR, 0.24))
    s.groove(seam, 0.005, 0.0012, low)
    s.dots(np.hypot(np.abs(seam - 0.02), periodic(arcw + z, 0.06)), 0.0035, 0.0006, low & (seam < 0.03))
    up = inner & ~low
    q = np.minimum(periodic(arcw, 0.16), periodic(z, 0.16))
    s.height = np.where(up, s.height + 0.004 * np.clip(q / 0.08, 0, 1) ** 0.5, s.height).astype(np.float32)
    s.groove(q, 0.004, 0.0015, up, darken=0.25)
    stitch = up & (np.abs(q - 0.012) < 0.0015) & (periodic(arcw + z, 0.012) < 0.004)
    s.cavity = np.where(stitch, s.cavity * 0.7, s.cavity)
    s.base[up] *= (0.92 + 0.08 * s.noise(3.0, 2, 3)[up])[:, None]
    # window jambs: bare metal
    restyle(s, liner & ~inner & (s.r < r_out(np.clip(z, 0.2, 1.7)) - 0.005), "titanium")
    ceil = s.t("ceiling")
    s.groove(periodic(s.th * np.maximum(s.r, 0.3), 0.30), 0.004, 0.001, ceil & (s.N[:, 2] < -0.5))
    fl = s.t("floor")
    top = fl & (s.N[:, 2] > 0.9)
    diamond = np.minimum(periodic(s.x + s.y, 0.03), periodic(s.x - s.y, 0.03))
    s.bead(diamond, 0.004, 0.0006, top)
    s.groove(np.minimum(periodic(s.x, 0.5), periodic(s.y, 0.5)), 0.006, 0.0015, top)
    s.tint(0.15 * s.noise(2.0, 3, 7), top, s2l((0.6, 0.58, 0.55)))
    # window frames: fastener rings, a stencil under the commander's window
    # window frames: a fastener ring on the bezel's face (on the band between the opening and the outer edge)
    fr = s.t("frame")
    for th, hw, z0, z1 in window_openings():
        zc = 0.5 * (z0 + z1)
        M = cone_frame(th, zc)
        d = s.P - M[:3, 3][None, :]
        u, v, w = d @ M[:3, 0], d @ M[:3, 1], d @ M[:3, 2]
        hx, hy = hw * r_in(zc) + 0.006 + 0.022, (z1 - z0) * 1.057 / 2 + 0.006 + 0.022
        face = fr & (np.abs(u) < hx + 0.05) & (np.abs(v) < hy + 0.05) & (w > 0.015)
        ring = np.abs(np.maximum(np.abs(u) / hx, np.abs(v) / hy) - 1.0) * min(hx, hy)
        along = np.where(np.abs(u) / hx > np.abs(v) / hy, v, u)
        s.dots(np.hypot(ring, periodic(along, 0.032)), 0.0032, 0.0008, face & (ring < 0.01))
        s.groove(np.abs(np.maximum(np.abs(u) / (hx + 0.016), np.abs(v) / (hy + 0.016)) - 1.0) * min(hx, hy), 0.002, 0.0006, face)

    con = s.t("console", "hood")
    s.rough = np.where(con, 0.62, s.rough)
    s.base[con] *= (0.95 + 0.07 * s.noise(6.0, 3, 11)[con])[:, None]
    # console bodies: access-panel seams and fasteners on their sides (front plates get their own layout below)
    facing = np.zeros(len(s.P), bool)
    for fc in FACETS + [PILOT, SIDE]:
        facing |= s.N @ fc["c"] > 0.8
    sides = con & ~facing
    seams = np.minimum(np.minimum(periodic(s.x, 0.14), periodic(s.y, 0.14)), periodic(s.z, 0.12))
    s.groove(seams, 0.003, 0.0008, sides, darken=0.3)
    s.dots(np.hypot(np.abs(seams - 0.012), periodic(s.x + s.y + s.z, 0.05)), 0.0025, 0.0005, sides & (seams < 0.016))
    for fc in FACETS:
        a, b, c = facet_coords(s, fc)
        front = con & (np.abs(c) < 0.004) & (s.N @ fc["c"] > 0.8) & (np.abs(a) < FACET_W / 2 + 0.01)
        # corner screws and a faint border line
        e = np.minimum(FACET_W / 2 - np.abs(a), np.minimum(FACET_TOP - b, b - FACET_BOT))
        s.groove(np.abs(e - 0.012), 0.002, 0.0004, front & (e < 0.02), darken=0.3)
        corner = np.hypot(np.abs(a) - (FACET_W / 2 - 0.012), np.minimum(np.abs(b - (FACET_TOP - 0.012)), np.abs(b - (FACET_BOT + 0.012))))
        s.dots(corner, 0.0035, 0.0008, front)
        # subtle wear: hand-rub on the lower edge
        s.tint(0.10 * np.clip((FACET_BOT + 0.06 - b) / 0.06, 0, 1), front, s2l((0.75, 0.75, 0.75)))
        name = fc["name"]
        s.text(a, b - (FACET_BOT + 0.016), {"left": "CAUTION - WARNING - RECOVERY", "centre": "EVENTS - TIMING",
                                             "right": "ACCELERATION - LIGHTING"}[name], 0.0085, front, DIM_INK)
        s.text(a, b - (DISPLAY_H / 2 + 0.026), {"left": "DISPLAY 1", "centre": "DISPLAY 2", "right": "DISPLAY 3"}[name],
               0.0085, front, LIGHT_INK)
        if name == "left":
            for (sa, sb), lab in zip(SWITCHES, SWITCH_LABELS):
                s.text(a - sa, b - (sb - 0.031), lab, 0.0065, front, LIGHT_INK)
                s.text(a - sa, b - (sb + 0.024), "ARM" if lab == "CHUTE ARM" else "ON", 0.005, front, DIM_INK)
            # yellow-black hazard border round the chute-arm switch
            sa, sb = SWITCHES[0]
            qa, qb = np.abs(a - sa), np.abs(b - sb - 0.004)
            ring = front & (np.maximum(qa / 0.030, qb / 0.040) > 0.80) & (np.maximum(qa / 0.030, qb / 0.040) < 1.0)
            s.paint(ring.astype(np.float32), front, PALETTE["paint_yellow"][0], 0.55)
            hz = ring & (periodic(a + b, 0.014) < 0.0035)
            s.paint(hz.astype(np.float32), front, PALETTE["paint_black"][0])
        if name == "centre":
            f_, ta, tb, tw, th_ = TIMER
            s.text(a - ta, b - (tb + th_ / 2 + 0.019), "EVENT TIMER", 0.0065, front, LIGHT_INK)
        if name == "right":
            for kf, ka, kb, lab in KNOBS:
                if kf == "right":
                    s.text(a - ka, b - (kb + 0.026), lab, 0.0055, front, LIGHT_INK)
                    for t in np.linspace(-2.2, 2.2, 7):   # pointer ticks round the knob
                        d = np.hypot(a - ka - 0.022 * math.sin(t), b - kb - 0.022 * math.cos(t))
                        s.paint((d < 0.0015).astype(np.float32), front, LIGHT_INK)
            s.text(a - DIAL[1], b - (DIAL[2] + DIAL[3] + 0.018), "G METER", 0.0065, front, LIGHT_INK)
        if name == "centre":
            for kf, ka, kb, lab in KNOBS:
                if kf == "centre":
                    s.text(a - ka, b - (kb + 0.026), lab, 0.0055, front, LIGHT_INK)
        # bezel: legends by the soft keys
        bz = s.t("bezel") & (np.abs(c - 0.010) < 0.002) & (np.abs(b) < DISPLAY_H / 2 + 0.02) & (np.abs(a) < DISPLAY_W / 2 + 0.03)
        s.rough = np.where(bz, 0.45, s.rough)
        s.dots(np.hypot(np.abs(a) - (DISPLAY_W / 2 + 0.011), np.abs(b) - (DISPLAY_H / 2 + 0.011)), 0.0022, 0.0005, bz)
    # screens and wells: near-black glass
    scr = s.t("screen")
    s.paint(scr.astype(np.float32), scr, SCREEN, 0.10, 0.0)
    # the side and pilot panels: labels
    for name, fc in (("pilot", PILOT), ("side", SIDE)):
        a, b, c = facet_coords(s, fc)
        front = con & (np.abs(c) < 0.004) & (s.N @ fc["c"] > 0.8) & (np.abs(a) < 0.16)
        if name == "pilot":
            for r_, lab in enumerate(("BUS A", "BUS B", "CABIN")):
                s.text(a + 0.13, b - (0.07 - r_ * 0.06), lab, 0.006, front & (a < -0.10), LIGHT_INK)
            for k, lab in enumerate(("O2 FLOW", "PRESS", "FANS", "H2O")):
                s.text(a - (-0.09 + k * 0.06), b - (-0.20 + 0.03), lab, 0.0055, front, LIGHT_INK)
            s.text(a, b - 0.12, "CIRCUIT BREAKERS", 0.008, front, DIM_INK)
        else:
            s.text(a, b + 0.02, "COMM - AUDIO", 0.009, front, DIM_INK)
            for k in range(3):
                d = np.hypot(a - (-0.07 + k * 0.07), b + 0.12)
                s.groove(np.abs(d - 0.016), 0.003, 0.001, front)
    # lamps: smoked lens with the legend; the emissive mask lights the legend's lens (the view sets the strength)
    lam = s.t("lamp")
    for n, f_, la, lb, w, h, lab, col in LAMPS:
        fc = FAC[f_]
        a, b, c = facet_coords(s, fc)
        sel = lam & (np.abs(a - la) < w / 2 + 0.001) & (np.abs(b - lb) < h / 2 + 0.001) & (c > 0.010)
        face = sel & (s.N @ fc["c"] > 0.9)
        dark = np.array(s2l(tuple(0.10 + 0.12 * x for x in col)), np.float32)
        s.paint(sel.astype(np.float32), sel, dark, 0.25, 0.0)
        hgt = min(0.0085, h * 0.26)
        cov_before = s.base.copy()
        text_lines(s, a - la, b - lb, lab, hgt, face, LIGHT_INK)
        legend = np.clip((s.base - cov_before).max(axis=1) * 6.0, 0, 1)
        e = np.where(face, 0.30 + 0.70 * legend, 0.0)
        s.emis = np.where(face[:, None], e[:, None] * np.array(col, np.float32)[None, :], s.emis).astype(np.float32)
    # G meter face: ticks every 1 g (long every 2), numbers every 2, the red zone above 9 g
    f_, da, db, R = DIAL
    fc = FAC[f_]
    a, b, c = facet_coords(s, fc)
    rr = np.hypot(a - da, b - db)
    face = s.t("dial") & (np.abs(c - 0.006) < 0.0015) & (rr < R - 0.003)
    s.paint(face.astype(np.float32), face, SCREEN, 0.5, 0.0)
    ang = np.degrees(np.arctan2(a - da, b - db))          # clockwise from up, as the eye sees the dial
    sc = DIAL_SCALE
    gpos = (ang - sc["start_deg"]) / sc["sweep_deg"] * (sc["max_g"] - sc["min_g"]) + sc["min_g"]
    on_arc = (gpos >= sc["min_g"] - 0.02) & (gpos <= sc["max_g"] + 0.02)
    tick_d = np.abs(gpos - np.round(gpos)) * (math.radians(sc["sweep_deg"]) / (sc["max_g"] - sc["min_g"])) * rr
    long_ = (np.round(gpos) % 2) == 0
    tick = face & on_arc & (tick_d < 0.0009) & (rr > R - 0.012 - 0.006 * long_) & (rr < R - 0.006)
    s.paint(tick.astype(np.float32), face, LIGHT_INK)
    red = face & on_arc & (gpos > 9.0) & (rr > R - 0.0095) & (rr < R - 0.0065)
    s.paint(red.astype(np.float32), face, PALETTE["paint_red"][0])
    for g in range(int(sc["min_g"]), int(sc["max_g"]) + 1, 2):
        t = math.radians(sc["start_deg"] + (g - sc["min_g"]) / (sc["max_g"] - sc["min_g"]) * sc["sweep_deg"])
        cx, cy = da + (R - 0.022) * math.sin(t), db + (R - 0.022) * math.cos(t)
        s.text(a - cx, b - cy, str(g), 0.0065, face, LIGHT_INK)
    s.text(a - da, b - db + 0.018, "G", 0.008, face, LIGHT_INK)
    s.text(a - da, b - db - 0.020, "MAX", 0.0045, face, s2l((0.85, 0.65, 0.15)))
    # guard
    gd = s.t("guard")
    s.rough = np.where(gd, 0.40, s.rough)
    # seats: quilted cushions, a darker headrest band, worn edges
    st = s.t("seat")
    qs = np.minimum(periodic(s.x, 0.11), periodic(s.y + s.z, 0.11))
    s.groove(qs, 0.005, 0.003, st, darken=0.2)
    s.height = np.where(st, s.height + 0.003 * np.clip(qs / 0.05, 0, 1), s.height).astype(np.float32)
    s.base[st] *= (0.90 + 0.12 * s.noise(4.0, 3, 21)[st])[:, None]
    s.tint(0.12 * np.clip(s.noise(1.5, 2, 23) - 0.5, 0, 1) * 2, st, s2l((0.62, 0.58, 0.52)))
    strap = s.t("strap")
    s.groove(periodic(s.x + s.y + s.z, 0.004), 0.0012, 0.0002, strap, darken=0.15)
    # bags: quilting and a stencil; lockers: latches and numbers
    bag = s.t("stow")
    qb = np.minimum(periodic(s.th * np.maximum(s.r, 0.3), 0.10), periodic(s.z, 0.10))
    s.groove(qb, 0.004, 0.002, bag, darken=0.2)
    s.base[bag] *= (0.9 + 0.1 * s.noise(3.0, 2, 31)[bag])[:, None]
    lk = s.t("locker")
    s.groove(periodic(s.z - 0.52, 0.17), 0.004, 0.001, lk & (np.abs(s.N[:, 2]) < 0.6))
    for k, th in enumerate((math.radians(250), math.radians(290))):
        u = -(s.th - th) * np.maximum(s.r, 0.3)      # seen from the cabin
        s.text(u, s.z - 0.60, f"A{k + 1}", 0.022, lk & (np.abs(u) < 0.2), LIGHT_INK)
        s.dots(np.hypot(np.abs(u) - 0.15, s.z - 0.52), 0.008, 0.002, lk)
    cab = s.t("cable")
    s.groove(periodic(s.z + s.x, 0.09), 0.006, 0.0015, cab, darken=0.4)   # cable ties
    hatch = s.t("hatch")
    s.groove(np.abs(s.r - 0.30), 0.004, 0.001, hatch)
    s.text(-s.x, s.y + 0.20, "DOCKING HATCH", 0.022, hatch & (s.N[:, 2] < -0.9), BLACK_INK)
    # controller grip: knurl
    ct = s.t("ctrl")
    s.groove(periodic(s.z, 0.006), 0.0015, 0.0003, ct & (np.abs(s.N[:, 2]) < 0.6), darken=0.2)


BLACK_INK = tuple(s2l((0.10, 0.10, 0.10)))


register(PartSpec(
    id="cockpit_2m5", category="interior", budget_class="capsule", out_dir="Interiors", tex=4096,
    build=cockpit_geo, surface=cockpit_surface, tags=TAGS, slots=["main", "glass"], emissive=True,
    description="Interior of capsule_2m5 in its part frame: padded pressure-wall liner with real window openings on the "
                "exterior's three windows (panes in the glass slot), floor and docking tunnel, a three-facet main panel facing "
                "the commander's eye (display bezels left/centre/right, hood, event lamps, master caution/alarm, event timer, "
                "G meter, guarded chute-arm switch), pilot and side panels, two reclined couches (commander left), hand "
                "controller, bags, lockers, cable runs, handholds, floodlights. Children: six lamps, two G needles, the "
                "chute-arm lever and the hand controller (pivots in the sidecar mechanism). Markers: eye_commander, "
                "display_left|centre|right|timer (RenderTexture quads), light_flood_0..2.",
    shell={"blanket_aft": (0.01, 400.0), "paint_dark": (0.002, 2700.0), "paint_grey": (0.002, 2700.0)},
    mass_override={"value_kg": 0.0, "method": "interior: mass is the capsule's (capsule_2m5 catalogue value)"},
    seed=106, stack_role="interior",
    preview={"interior": True}))
