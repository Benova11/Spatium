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
from spatium_art.surface import s2l, PALETTE, cell_hash
from . import PartSpec, Geo, register, family as F
from .common import periodic, restyle
from .spacecraft import CAPSULE_WINDOWS

TAU = 2 * math.pi
TAGS = ["liner", "floor", "ceiling", "frame", "glass", "console", "bezel", "screen", "hood", "lamp", "dial", "needle",
        "switch", "guard", "knob", "seat", "seatframe", "strap", "handle", "stow", "locker", "cable", "hatch", "ctrl",
        "flood", "breaker", "binding", "buckle"]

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
        if lod < 2:
            if h > 0.3:  # forward windows: a vertical grab handle on the outer jamb, clear of the window's lower edge
                sx = 1.0 if th < math.pi / 2 else -1.0      # outer side, as seen from the cabin
                ex = sx * (w / 2 + 0.075)
                pts = [(ex, -h / 2 + 0.02, 0.0), (ex, -h / 2 + 0.02, 0.05), (ex, h / 2 - 0.06, 0.05), (ex, h / 2 - 0.06, 0.0)]
            else:        # the hatch window: horizontal, under it
                pts = [(-w / 2, -h / 2 - 0.075, 0.0), (-w / 2, -h / 2 - 0.075, 0.05), (w / 2, -h / 2 - 0.075, 0.05),
                       (w / 2, -h / 2 - 0.075, 0.0)]
            tube(m, geom.fillet3d([np.array(p) for p in geom.apply(M, pts)], 0.02, (3, 2)[lod]), 0.011, (10, 6)[lod],
                 f"wgrab{k}", "stainless", "handle", density=1.0)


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


# ---- switch wings flanking the display row (as in the mood frame): guarded switches with red flip guards
WING_W, WING_H, WING_YAW, WING_B = 0.11, 0.24, math.radians(34.0), -0.045
WING_SW = {  # side: (a, b, kind, label, guard open?)
    -1: [(-0.026, 0.050, "guarded", "ABORT", True), (0.026, 0.050, "guarded", "SEP", False),
         (-0.026, -0.070, "toggle", "BUS A", None), (0.026, -0.070, "toggle", "BUS B", None)],
    1: [(-0.026, 0.050, "guarded", "JETT", True), (0.026, 0.050, "guarded", "PYRO", False),
        (0.0, -0.075, "knob", "VOL", None)],
}
GUARD_W, GUARD_H, GUARD_L, GUARD_OPEN_DEG = 0.034, 0.032, 0.060, 105.0


def wing(side):
    """Facet-like frame for the switch wing on the left (-1) or right (+1) of the display row: its inner edge meets the
    outer edge of the left/right facet; turned a further WING_YAW towards the eye."""
    fc = FAC["left" if side < 0 else "right"]
    E = at(fc, side * FACET_W / 2, WING_B)
    yaw = -side * (FACET_YAW + WING_YAW)
    wf = facet(f"wing{side}", yaw)
    o = E + side * wf["a"] * WING_W / 2
    wf["o"] = o
    wf["M"] = wf["M"].copy()
    wf["M"][:3, 3] = o
    return wf


WINGS = {-1: wing(-1), 1: wing(1)}
_GUARD_BASIS = np.array([[1.0, 0, 0, 0], [0, 0, -1.0, 0], [0, 1.0, 0, 0], [0, 0, 0, 1.0]])   # guard x,y,z -> a, c, -b


def wings(m, lod):
    segs = (3, 2, 1)[lod]
    for side, wf in WINGS.items():
        box(m, (WING_W, WING_H, 0.03), f"wplate{side}", "paint_dark", "console", M=fm(wf, 0, 0, -0.015), chamfer=0.004, density=3.0)
        box(m, (WING_W - 0.01, WING_H - 0.02, 0.12), f"wbody{side}", "paint_dark", "console", M=fm(wf, 0, 0, -0.09), chamfer=0.01,
            density=0.3)
        for a, b, kind, _, opened in WING_SW[side]:
            if kind == "guarded":
                box(m, (0.040, 0.074, 0.006), f"wgb{side}{a:+.2f}", "stainless", "switch", M=fm(wf, a, b - 0.004, 0.003), chamfer=0.002,
                    density=2.5)
                hb = b + GUARD_L / 2 - 0.004
                for s_ in ((-1, 1) if lod < 2 else ()):
                    box(m, (0.005, 0.012, 0.012), f"wgh{side}{a:+.2f}{s_}", "stainless", "switch",
                        M=fm(wf, a + s_ * (GUARD_W / 2 + 0.003), hb, 0.012), chamfer=0.001, density=1.5)
                # toggle (ARMED up when the guard is open, SAFE down under the closed guard)
                base = at(wf, a, b, 0.006)
                if lod >= 2:
                    base = None
                v = (0.80 * wf["c"] + 0.60 * wf["b"]) if opened else (0.78 * wf["c"] - 0.63 * wf["b"])
                if base is not None:
                    tube(m, [base, base + 0.022 * v], 0.0034, (10, 8, 6)[lod], f"wgt{side}{a:+.2f}", "stainless", "switch", density=2.0)
                    lathe(m, fillet([(0.0, -0.004), (0.0045, -0.004), (0.0045, 0.004), (0.0, 0.0045)], [0, 0.003, 0.003, 0], segs),
                          (12, 8, 6)[lod], f"wgk{side}{a:+.2f}", "stainless", "switch", closed=False,
                          M=geom.chain(geom.mat_t(*(base + 0.024 * v)), geom.mat_align_z(v)), density=2.0)
                # the red flip guard: a U-channel hinged at its top edge
                t_ = 0.0028
                U = [(-GUARD_W / 2, 0.0), (-GUARD_W / 2 + t_, 0.0), (-GUARD_W / 2 + t_, GUARD_H - t_), (GUARD_W / 2 - t_, GUARD_H - t_),
                     (GUARD_W / 2 - t_, 0.0), (GUARD_W / 2, 0.0), (GUARD_W / 2, GUARD_H), (-GUARD_W / 2, GUARD_H)]
                ang = math.radians(GUARD_OPEN_DEG if opened else 0.0)
                Mg = fm(wf, a, hb, 0.004, rot=geom.chain(_GUARD_BASIS, geom.mat_rx(-ang)))
                prism(m, U, 0.0, GUARD_L, f"wguard{side}{a:+.2f}", "paint_red", "guard", M=Mg, density=3.0)
                if lod < 2:
                    box(m, (GUARD_W - 2 * t_ - 0.0004, GUARD_H - t_ - 0.0004, t_), f"wgcap{side}{a:+.2f}", "paint_red", "guard",
                        M=geom.chain(Mg, geom.mat_t(0, (GUARD_H - t_) / 2, GUARD_L - t_ / 2)), chamfer=0.0008, density=3.0)
            elif kind == "toggle":
                box(m, (0.028, 0.036, 0.010), f"wtb{side}{a:+.2f}", "stainless", "switch", M=fm(wf, a, b, 0.005), chamfer=0.002,
                    density=2.0)
                if lod < 2:
                    base = at(wf, a, b, 0.008)
                    v = 0.94 * wf["c"] + 0.34 * wf["b"]
                    tube(m, [base, base + 0.028 * v], 0.0035, (8, 6)[lod], f"wtl{side}{a:+.2f}", "stainless", "switch", density=1.5)
            else:
                lathe(m, fillet([(0.0, 0.0), (0.016, 0.0), (0.016, 0.014), (0.012, 0.020), (0.0, 0.020)], [0, 0.002, 0.003, 0.003, 0],
                                segs - 1 if segs > 1 else 0), (20, 12, 8)[lod], f"wknob{side}", "rubber_black", "knob", M=fm(wf, a, b),
                      density=2.0)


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


# ---- soft stowage: quilted Beta-cloth bags strapped to the side walls. One home for each bag, read by geometry and surface.
BAGS = [  # theta, z centre, width, height, depth, cells (u, v), strap s-positions, buckle t, seed
    (math.radians(150), 1.25, 0.42, 0.36, 0.15, (5, 4), (-0.56, 0.56), -0.30, 1),   # beside the forward windows
    (math.radians(30), 1.25, 0.42, 0.36, 0.15, (5, 4), (-0.56, 0.56), -0.30, 2),
    (math.radians(221), 0.82, 0.34, 0.30, 0.13, (4, 3), (-0.50, 0.50), -0.20, 3),   # low, behind the side console
    (math.radians(-41), 0.82, 0.34, 0.30, 0.13, (4, 3), (-0.50, 0.50), -0.20, 4),
]
BAG_EDGE = 0.10          # the front's rim height as a fraction of depth (the skirt below it meets the wall)
BAG_PUFF = 0.013         # puffed-cell height between stitch lines
BAG_SQN = 6.0            # superellipse exponent of the outline (rounded corners)
BAG_SUB = (6, 3, 1)      # grid subdivisions per quilt cell per LOD
STRAP_W, STRAP_T = 0.038, 0.003
_CN = np.array([-1.0, -0.342]) / math.hypot(1.0, 0.342)     # into the cabin, (r, z)
_CY = np.array([-0.342, 1.0]) / math.hypot(1.0, 0.342)      # up the cone wall, (r, z)


def bag_map(bag, u, v, dz):
    """Bag-local (u right, v up the wall, dz into the cabin; metres) -> part space, bent round the cone wall."""
    th, zc = bag[0], bag[1]
    R = r_in(zc)
    u, v, dz = (np.asarray(x, float) for x in np.broadcast_arrays(u, v, dz))
    t = th - u / R
    rr = R + v * _CY[0] + dz * _CN[0]
    zz = zc + v * _CY[1] + dz * _CN[1]
    return np.stack([rr * np.cos(t), rr * np.sin(t), zz], axis=-1)


def bag_side(bag, u):
    """Unit 'right' vector (as seen from the cabin) on the wall at bag-local u."""
    t = bag[0] - np.asarray(u, float) / r_in(bag[1])
    return np.stack([np.sin(t), -np.cos(t), np.zeros_like(t)], axis=-1)


def bag_unmap(bag, P):
    """Part space -> bag-local (u, v, dz) (the inverse of bag_map)."""
    th, zc = bag[0], bag[1]
    R = r_in(zc)
    u = -(((np.arctan2(P[:, 1], P[:, 0]) - th + math.pi) % TAU) - math.pi) * R
    dr, dzz = np.hypot(P[:, 0], P[:, 1]) - R, P[:, 2] - zc
    det = _CY[0] * _CN[1] - _CN[0] * _CY[1]
    v = (dr * _CN[1] - _CN[0] * dzz) / det
    dz = (_CY[0] * dzz - dr * _CY[1]) / det
    return u, v, dz


def _sq_gain(s, t):
    """Square -> superellipse radial gain (degree 0 in (s, t))."""
    a, b = np.abs(s), np.abs(t)
    mx = np.maximum(a, b)
    nn = (a ** BAG_SQN + b ** BAG_SQN) ** (1 / BAG_SQN)
    return np.where(mx > 1e-9, mx / np.maximum(nn, 1e-12), 1.0)


def bag_st(bag, u, v):
    """Bag-local metres -> outline parameters (s, t) in [-1, 1]^2 (cells and straps live on the parameter grid)."""
    X, Y = 2 * u / bag[2], 2 * v / bag[3]
    g = _sq_gain(X, Y)
    return X / g, Y / g


def bag_uv(bag, s, t):
    g = _sq_gain(s, t)
    return s * g * bag[2] / 2, t * g * bag[3] / 2


def _bag_rng(bag):
    rng = np.random.RandomState(1060 + bag[8])
    waves = [(rng.uniform(0, math.pi), rng.uniform(6, 14), rng.uniform(0, TAU), rng.uniform(0.6, 1.0)) for _ in range(4)]
    folds = [(rng.uniform(0, math.pi), rng.uniform(-0.5, 0.5), rng.uniform(0.7, 1.0)) for _ in range(2)]
    return waves, folds


def bag_dz(bag, s, t, puff=True):
    """Front surface height (dz) at outline parameters (s, t): a stuffed envelope, puffed quilt cells pinched at the
    stitch lines (squashed under the straps), seeded folds and slack."""
    w, h, depth, (cu, cv), straps = bag[2], bag[3], bag[4], bag[5], bag[6]
    E = np.clip((1 - np.abs(s) ** 5) * (1 - np.abs(t) ** 5), 0, 1) ** 0.42
    dz = depth * (BAG_EDGE + (1 - BAG_EDGE) * E * (1 - 0.06 * t))        # slightly fuller low down (loaded)
    u, v = bag_uv(bag, s, t)
    waves, folds = _bag_rng(bag)
    cr = sum(a * 0.0022 * np.sin(k * TAU * (u * math.cos(d) + v * math.sin(d)) + p) for d, k, p, a in waves)
    for d, off, a in folds:   # two soft folds across the face
        dist = u * math.sin(d) - v * math.cos(d) - off * min(w, h) / 2
        cr = cr - a * 0.0045 * np.exp(-(dist / 0.016) ** 2)
    if puff:
        fu = ((s + 1) / 2 * cu) % 1.0
        fv = ((t + 1) / 2 * cv) % 1.0
        p_ = BAG_PUFF * (np.sin(math.pi * fu) * np.sin(math.pi * fv)) ** 0.55
        for sk in straps:
            p_ = p_ * (1 - 0.88 * np.exp(-(((s - sk) * w / 2) / 0.045) ** 2))
    else:
        p_ = 0.30 * BAG_PUFF
    return dz + E * (p_ + cr)


def ribbon(m, pts, side, w, t, key, mat, tag, L_ref, density=1.0, out=None):
    """Flat strap: a w x t rectangle swept along pts (N, 3) with its width along `side` (N, 3); closed (end caps).
    `out` (3,) or (N, 3): the side the strap's top faces. UV island bounds are analytic (L_ref = reference length)."""
    P = np.asarray(pts, float)
    S = np.asarray(side, float)
    n = len(P)
    T = np.gradient(P, axis=0)
    T /= np.linalg.norm(T, axis=1, keepdims=True)
    S = S - T * np.sum(S * T, axis=1, keepdims=True)
    S /= np.linalg.norm(S, axis=1, keepdims=True)
    Nn = np.cross(T, S)
    if out is not None and np.sum(Nn * np.broadcast_to(out, Nn.shape)) < 0:
        S, Nn = -S, -Nn
    corners = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    rings = [m.verts([tuple(P[i] + S[i] * cs * w / 2 + Nn[i] * cn * t / 2) for cs, cn in corners]) for i in range(n)]
    acc = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])
    vv = acc / acc[-1] * L_ref
    per = [w, t, w, t]
    uu = np.concatenate([[0.0], np.cumsum(per)])
    isl = m.island(f"{key}.side", 0.0, 0.0, uu[-1], L_ref, density)
    for i in range(n - 1):
        for k in range(4):
            k2 = (k + 1) % 4
            m.face((rings[i] + k, rings[i] + k2, rings[i + 1] + k2, rings[i + 1] + k),
                   ((uu[k], vv[i]), (uu[k + 1], vv[i]), (uu[k + 1], vv[i + 1]), (uu[k], vv[i + 1])), isl, mat, tag)
    cuv = [(cs * w / 2, cn * t / 2) for cs, cn in corners]
    for end, i in ((0, 0), (1, n - 1)):
        ic = m.island(f"{key}.cap{end}", -w / 2, -t / 2, w / 2, t / 2, density)
        idx = [rings[i] + k for k in range(4)]
        if end == 0:
            m.face(tuple(reversed(idx)), tuple(reversed(cuv)), ic, mat, tag)
        else:
            m.face(tuple(idx), tuple(cuv), ic, mat, tag)


def _strap_path(bag, sk, N):
    """Strap centre line over a bag at outline parameter sk: wall anchor above, over the top, down the face (taut over
    the squashed cells), over the bottom, wall anchor below. Returns (points, bag-local u per point)."""
    h, depth = bag[3], bag[4]
    tt = np.linspace(1.0, -1.0, N)
    u, v = bag_uv(bag, np.full(N, sk), tt)
    dz = bag_dz(bag, np.full(N, sk), tt, puff=False) + 0.006
    u0, _ = bag_uv(bag, np.array([sk]), np.array([1.0]))
    e = depth * BAG_EDGE
    top = [(u0[0], h / 2 + 0.050, 0.004), (u0[0], h / 2 + 0.018, e * 0.55)]
    bot = [(u0[0], -h / 2 - 0.018, e * 0.55), (u0[0], -h / 2 - 0.050, 0.004)]
    U = np.array([p[0] for p in top] + list(u) + [p[0] for p in bot])
    V = np.array([p[1] for p in top] + list(v) + [p[1] for p in bot])
    D = np.array([p[2] for p in top] + list(dz) + [p[2] for p in bot])
    return bag_map(bag, U, V, D), U


def bags(m, lod):
    sub = BAG_SUB[lod]
    for k, bag in enumerate(BAGS):
        th, zc, w, h, depth, (cu, cv), straps, tb, _ = bag
        nu, nv = cu * sub, cv * sub
        s_, t_ = np.meshgrid(np.linspace(-1, 1, nu + 1), np.linspace(-1, 1, nv + 1), indexing="ij")
        U, V = bag_uv(bag, s_, t_)
        D = bag_dz(bag, s_, t_)
        P = bag_map(bag, U, V, D)
        idx = m.verts([tuple(p) for p in P.reshape(-1, 3)])
        vid = lambda i, j: idx + i * (nv + 1) + j
        fi = m.island(f"bag{k}.front", -w / 2, -h / 2, w / 2, h / 2, 1.8)
        for i in range(nu):
            for j in range(nv):
                q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                m.face([vid(a, b) for a, b in q], [(U[a, b], V[a, b]) for a, b in q], fi, "blanket_aft", "stow")
        # skirt: the front's rim down to the wall (open at the back, against the liner)
        loop = [(i, 0) for i in range(nu)] + [(nu, j) for j in range(nv)] + [(i, nv) for i in range(nu, 0, -1)] + \
               [(0, j) for j in range(nv, 0, -1)]
        LU = np.array([U[a, b] for a, b in loop])
        LV = np.array([V[a, b] for a, b in loop])
        back = m.verts([tuple(p) for p in bag_map(bag, LU * 1.01, LV * 1.01, np.full(len(loop), -0.012))])
        seg = np.hypot(np.diff(np.append(LU, LU[0])), np.diff(np.append(LV, LV[0])))
        acc = np.concatenate([[0.0], np.cumsum(seg)])
        P_ref = 2 * (w + h) * 0.94                 # ~ the superellipse perimeter (analytic island bound)
        acc = acc / acc[-1] * P_ref
        hs = depth * BAG_EDGE + 0.012
        si = m.island(f"bag{k}.skirt", 0.0, 0.0, P_ref, hs, 0.6)
        n_ = len(loop)
        for q in range(n_):
            q2 = (q + 1) % n_
            a0, a1 = loop[q], loop[q2]
            m.face((back + q, back + q2, vid(*a1), vid(*a0)),
                   ((acc[q], 0.0), (acc[q + 1], 0.0), (acc[q + 1], hs), (acc[q], hs)), si, "blanket_aft", "stow")
        # back (against the liner, unseen): a fan closing the skirt
        bc = m.verts([tuple(bag_map(bag, 0.0, 0.0, -0.012))])
        bi = m.island(f"bag{k}.back", -w / 2 * 1.01, -h / 2 * 1.01, w / 2 * 1.01, h / 2 * 1.01, 0.05)
        for q in range(n_):
            q2 = (q + 1) % n_
            m.face((bc, back + q2, back + q), ((0.0, 0.0), (LU[q2] * 1.01, LV[q2] * 1.01), (LU[q] * 1.01, LV[q] * 1.01)), bi,
                   "blanket_aft", "stow")
        if lod >= 2:
            continue
        # sewn edge binding: piping round the rim
        step = 1 if lod == 0 else 2
        pts = [P[a, b] for a, b in loop[::step]]
        pts = pts[(nu // step) // 2:] + pts[:(nu // step) // 2 + 1]      # start mid-bottom: the seam lands on a straight
        tube(m, pts, 0.0055, (6, 4)[lod], f"bagbind{k}", "blanket_aft", "binding", density=0.6)
        # webbing straps with cam-lock buckles, tails and wall anchors
        Ns = (44, 18)[lod]
        out = -np.array([math.cos(th), math.sin(th), 0.342])
        for j, sk in enumerate(straps):
            pts_ref, _ = _strap_path(bag, sk, 44)
            L_ref = float(np.sum(np.linalg.norm(np.diff(pts_ref, axis=0), axis=1)))
            pts, U_ = _strap_path(bag, sk, Ns)
            ribbon(m, pts, bag_side(bag, U_), STRAP_W, STRAP_T, f"bagstrap{k}{j}", "paint_grey", "strap", L_ref, 1.2, out)
            for e_, p in enumerate((pts[0], pts[-1])):
                M = cone_frame(th - U_[0] / r_in(zc), zc)
                M[:3, 3] = p
                box(m, (0.056, 0.026, 0.010), f"baganchor{k}{j}{e_}", "titanium", "buckle", M=M, chamfer=0.003, density=1.2)
            # buckle on the face
            ub, vb = bag_uv(bag, np.array([sk]), np.array([tb]))
            dzb = bag_dz(bag, np.array([sk]), np.array([tb]), puff=False)[0] + 0.006
            pb = bag_map(bag, ub, vb, np.array([dzb]))[0]
            pa = bag_map(bag, ub, vb + 0.01, np.array([bag_dz(bag, np.array([sk]), np.array([tb + 0.02]), puff=False)[0] + 0.006]))[0]
            Tdn = (pb - pa) / np.linalg.norm(pb - pa)
            S = bag_side(bag, ub)[0]
            S = S - Tdn * np.dot(S, Tdn)
            S /= np.linalg.norm(S)
            Nb = np.cross(Tdn, S)
            if np.dot(Nb, out) < 0:
                Nb = -Nb
            Mb = np.eye(4)
            Mb[:3, 0], Mb[:3, 1], Mb[:3, 2], Mb[:3, 3] = S, -Tdn, Nb, pb
            if np.linalg.det(Mb[:3, :3]) < 0:
                Mb[:3, 0] = -S
            outer = rounded_rect2d(0.054, 0.042, 0.008, (3, 2)[lod])
            hole = list(reversed(rounded_rect2d(0.042, 0.016, 0.003, (2, 1)[lod], cy=-0.006)))
            prism(m, outer, 0.0015, 0.0055, f"bagbuckle{k}{j}", "stainless", "buckle", M=Mb, holes=[hole], density=2.5)
            box(m, (0.050, 0.014, 0.007), f"bagcam{k}{j}", "stainless", "buckle",
                M=geom.chain(Mb, geom.mat_t(0, 0.009, 0.008), geom.mat_rx(math.radians(-14))), chamfer=0.002, density=2.5)
            tail = [pb + Tdn * (0.018 + 0.075 * q / 4) + Nb * (0.0075 + 0.006 * (q / 4) ** 2) for q in range(5)]
            ribbon(m, tail, [S] * 5, STRAP_W - 0.002, STRAP_T, f"bagtail{k}{j}", "paint_grey", "strap", 0.075, 1.2, Nb)


def stowage(m, lod):
    """Padded bags strapped to the side walls (as in the mood frame), aft lockers, cable runs, handholds, the hatch."""
    bags(m, lod)
    for k, th in enumerate((math.radians(250), math.radians(290))):
        M = cone_frame(th, 0.52, inset=0.09)
        box(m, (0.42, 0.34, 0.18), f"locker{k}", "paint_grey", "locker", M=M, chamfer=0.01, density=0.9)
    if lod < 2:
        # cable runs: bundles along the wall from the floor to the ceiling, and under the panel
        for k, th in enumerate((math.radians(170), math.radians(8), math.radians(235), math.radians(305))):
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
        # tunnel-rim handholds (the panel's handholds are beside the forward windows: window_frames)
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
    wings(m, lod)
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

    # one marker per window opening (CAPSULE_WINDOWS order): centre of the glass opening on the liner's inner surface,
    # direction into the cabin, up = the window's up, size = the glass opening (Unity puts a daylight fill light on each)
    for k, (wa, wz, ww, wh) in enumerate(CAPSULE_WINDOWS):
        hw = 0.82 * ww / 2 / r_ext(wz)
        z0, z1 = wz - 0.82 * wh / 2, wz + 0.82 * wh / 2
        zc = 0.5 * (z0 + z1)
        M = cone_frame(wa, zc)
        markers.append({"name": f"window_{k}", "pos": tuple(M[:3, 3]), "axis_z": tuple(M[:3, 2]),
                        "up": [round(float(x), 5) for x in M[:3, 1]],
                        "size": [round(2 * hw * r_in(zc), 4), round((z1 - z0) * 1.057, 4)]})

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
TITLE_INK = tuple(s2l((0.90, 0.90, 0.86)))
SCREEN = tuple(s2l((0.018, 0.020, 0.024)))


def facet_coords(s, fc):
    d = s.P - fc["o"][None, :]
    return d @ fc["a"], d @ fc["b"], d @ fc["c"]


def text_lines(s, a, b, lines, h, sel, colour, gap=1.45):
    n = len(lines)
    for i, ln in enumerate(lines):
        s.text(a, b - (i - (n - 1) / 2) * (-h * gap), ln, h, sel, colour)


FABRIC = tuple(s2l((0.80, 0.78, 0.71)))        # Beta-cloth / Nomex off-white
SOIL = tuple(s2l((0.58, 0.53, 0.45)))
WEBBING = tuple(s2l((0.40, 0.41, 0.40)))


def _ridged(s, freq, octaves, seed):
    return 1.0 - np.abs(2.0 * s.noise(freq, octaves, seed) - 1.0)


def stitched(s, sel, d, along, seed, puff_h=None, gather=1.0):
    """Sewn quilting on a selection, given d = distance (m) to the nearest stitch line and `along` = position along it:
    the pinched seam, a dashed stitch row each side, gathers radiating from the stitches, fine weave and folds."""
    if not sel.any():
        return
    if puff_h is not None:
        s.height = np.where(sel, s.height + puff_h, s.height).astype(np.float32)
    s.groove(d, 0.004, 0.0014, sel, darken=0.30)
    dash = sel & (np.abs(d - 0.0036) < 0.0009) & (periodic(along, 0.008) < 0.0026)
    s.cavity = np.where(dash, s.cavity * 0.62, s.cavity)
    s.height = np.where(dash, s.height - 0.00035, s.height).astype(np.float32)
    s.tint(dash.astype(np.float32) * 0.18, sel, (0.75, 0.73, 0.68))
    near = np.clip(1 - d / 0.028, 0, 1) ** 1.5
    wr = _ridged(s, 26.0, 2, seed) ** 5
    s.height = np.where(sel, s.height + gather * 0.0009 * wr * near, s.height).astype(np.float32)
    s.cavity = np.where(sel, s.cavity * (1 - 0.18 * gather * wr * near), s.cavity)
    fold = _ridged(s, 5.5, 2, seed + 1) ** 6
    s.height = np.where(sel, s.height + 0.0014 * fold, s.height).astype(np.float32)
    weave = s.noise(140.0, 1, seed + 2)
    s.rough = np.where(sel, np.clip(0.86 + 0.06 * (weave - 0.5), 0, 1), s.rough)
    s.base[sel] *= (0.97 + 0.05 * weave[sel])[:, None]


def soil(s, sel, amount, seed, blotch=0.16, specks=0.10):
    """Seeded, subtle grime: blotches plus whatever `amount` (per texel) adds (handled edges, low areas)."""
    if not sel.any():
        return
    n = s.noise(2.4, 4, seed)
    sm = np.clip((s.noise(9.0, 3, seed + 1) - 0.62) * 5.0, 0, 1) * specks
    a = np.clip(blotch * np.clip((n - 0.42) * 2.5, 0, 1) + sm + amount, 0, 0.45)
    s.tint(a, sel, np.array(SOIL) / np.array(FABRIC))
    s.rough = np.where(sel, s.rough - 0.05 * a, s.rough)


def quilt(s, sel, au, av, pitch, puff, seed):
    """Padded wall blankets: puffed square cells on a pitch, stitched, taped panel seams every third row/column."""
    if not sel.any():
        return
    s.base[sel] = FABRIC
    s.base[sel] *= (0.92 + 0.08 * s.noise(3.0, 2, seed + 7)[sel])[:, None]
    fa, fv = (au / pitch) % 1.0, (av / pitch) % 1.0
    pil = (np.sin(math.pi * fa) * np.sin(math.pi * fv)) ** 0.5
    da, dv = periodic(au, pitch), periodic(av, pitch)
    d = np.minimum(da, dv)
    along = np.where(da < dv, av, au)
    stitched(s, sel, d, along, seed, puff_h=puff * pil, gather=0.7)
    cell = cell_hash(np.floor(au / pitch).astype(np.int64), np.floor(av / pitch).astype(np.int64), s.seed + seed)
    s.base[sel] *= (0.97 + 0.05 * cell[sel])[:, None]
    tape = sel & (np.minimum(periodic(au, 3 * pitch), periodic(av, 3 * pitch)) < 0.007)
    s.base[tape] *= np.array([0.90, 0.90, 0.92], np.float32)
    s.rough = np.where(tape, 0.74, s.rough)
    soil(s, sel, 0.0, seed + 3)


def bagzone(s):
    out = np.zeros(len(s.P), bool)
    for bag in BAGS:
        u, v, dz = bag_unmap(bag, s.P)
        out |= (np.abs(u) < bag[2] / 2 + 0.12) & (np.abs(v) < bag[3] / 2 + 0.12) & (np.abs(dz) < 0.35)
    return out


def bag_surface(s):
    stow, strap, bind, buck = s.t("stow"), s.t("strap"), s.t("binding"), s.t("buckle")
    for k, bag in enumerate(BAGS):
        th, zc, w, h, depth, (cu, cv), straps, tb, seed = bag
        u, v, dz = bag_unmap(bag, s.P)
        zone = (np.abs(u) < w / 2 + 0.12) & (np.abs(v) < h / 2 + 0.12) & (np.abs(dz) < 0.35)
        st, tt = bag_st(bag, u, v)
        fab = stow & zone
        s.base[fab] = FABRIC
        s.rough[fab] = 0.88
        s.metal[fab] = 0.0
        # Beta cloth: an even off-white with a soft, broad variation and a fine weave (no blotches: up close they read as camouflage).
        s.base[fab] *= (0.96 + 0.05 * s.noise(1.6, 2, 50 + k)[fab])[:, None]
        weave = 0.5 + 0.5 * np.sin(2 * math.pi * (u + v) / 0.006) * np.sin(2 * math.pi * (u - v) / 0.006)
        s.base[fab] *= (0.985 + 0.03 * weave[fab])[:, None]
        s.rough[fab] = 0.86 + 0.04 * weave[fab]
        front = fab & (dz > depth * BAG_EDGE * 0.7)
        ds = periodic(st + 1, 2.0 / cu) * w / 2
        dt = periodic(tt + 1, 2.0 / cv) * h / 2
        d = np.minimum(ds, dt)
        along = np.where(ds < dt, v, u)
        stitched(s, front, d, along, 60 + k)
        # grime: low on the bag, where hands work the straps and buckles, the rim
        hands = sum(np.exp(-(((st - sk) * w / 2) / 0.05) ** 2) * np.exp(-(((tt - tb) * h / 2) / 0.07) ** 2) for sk in straps)
        low = np.clip((-tt - 0.45) / 0.55, 0, 1)
        rim = np.clip((np.maximum(np.abs(st), np.abs(tt)) - 0.88) / 0.12, 0, 1)
        soil(s, fab, 0.07 * low + 0.10 * hands + 0.05 * rim, 70 + k, blotch=0.05, specks=0.03)
        # stowage stencil, top-left cell
        uc, vc = bag_uv(bag, np.array([-1 + 1.0 / cu]), np.array([1 - 1.0 / cv]))
        s.text(u - uc[0], v - vc[0] + 0.006, f"B{k + 1}", 0.016, front, s2l((0.30, 0.30, 0.30)))
        s.text(u - uc[0], v - vc[0] - 0.016, "STOWAGE", 0.007, front, s2l((0.34, 0.34, 0.34)))
        # webbing: ribs along the strap, darker woven edges, a bar-tack box stitch at each end
        sz = (strap | buck) & zone
        if sz.any():
            acr = np.full(len(s.P), 1.0)
            for sk in straps:
                uk, _ = bag_uv(bag, np.full(len(s.P), sk), np.clip(tt, -1, 1))
                acr = np.minimum(acr, np.abs(u - uk))
            web = strap & zone
            s.base[web] = WEBBING
            s.rough[web] = 0.74
            s.metal[web] = 0.0
            s.base[web] *= (0.94 + 0.08 * s.noise(30.0, 2, 80 + k)[web])[:, None]
            s.groove(periodic(acr, 0.0042), 0.0016, 0.00025, web, darken=0.18)
            s.tint(np.clip((acr - (STRAP_W / 2 - 0.004)) / 0.003, 0, 1) * 0.25, web, 0.6)
            soil(s, web, 0.05 * low, 90 + k)
    # piping
    s.base[bind] = np.array(FABRIC, np.float32) * np.array([0.88, 0.88, 0.86], np.float32)
    s.rough[bind] = 0.84
    soil(s, bind, 0.05, 95)
    # buckles and anchors: worn stainless, a few teeth on the cam bar
    s.rough = np.where(buck, 0.30 + 0.10 * s.noise(40.0, 2, 97), s.rough)
    s.groove(periodic(s.x + s.y - s.z, 0.003), 0.0012, 0.0002, buck & s.m("stainless"), darken=0.1)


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
    quilt(s, up, arcw, z, pitch=0.16, puff=0.006, seed=40)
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
    for fc in FACETS + [PILOT, SIDE] + list(WINGS.values()):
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
        # the display's title, engraved into the bezel's top band and filled near white (legible in the cabin's dim light)
        band = bz & (b > DISPLAY_H / 2 + 0.003) & (np.abs(a) < DISPLAY_W / 2 - 0.02)
        title = {"left": "ORBIT", "centre": "ATTITUDE", "right": "TELEMETRY"}[name]
        s.text(a, b - (DISPLAY_H / 2 + 0.0095), title, 0.0082, band, TITLE_INK, rough=0.7)
    # switch wings: border, corner screws, legends, a yellow-black hazard frame round each guarded pair
    for side, wf in WINGS.items():
        a, b, c = facet_coords(s, wf)
        front = con & (np.abs(c) < 0.004) & (s.N @ wf["c"] > 0.8) & (np.abs(a) < WING_W / 2 + 0.01)
        e = np.minimum(WING_W / 2 - np.abs(a), WING_H / 2 - np.abs(b))
        s.groove(np.abs(e - 0.009), 0.002, 0.0004, front & (e < 0.016), darken=0.3)
        s.dots(np.hypot(np.abs(a) - (WING_W / 2 - 0.009), np.abs(b) - (WING_H / 2 - 0.009)), 0.0032, 0.0008, front)
        qa, qb = np.abs(a), np.abs(b - 0.052)
        rq = np.maximum(qa / 0.054, qb / 0.054)
        ring = front & (rq > 0.86) & (rq < 1.0)
        s.paint(ring.astype(np.float32), front, PALETTE["paint_yellow"][0], 0.55)
        s.paint((ring & (periodic(a + b, 0.014) < 0.0035)).astype(np.float32), front, PALETTE["paint_black"][0])
        for sa, sb, kind, lab, _ in WING_SW[side]:
            if kind == "guarded":
                s.text(a - sa, b - (sb - 0.050), lab, 0.0062, front, LIGHT_INK)
            else:
                s.text(a - sa, b - (sb + 0.030), lab, 0.0058, front, LIGHT_INK)
                if kind == "toggle":
                    s.text(a - sa, b - (sb - 0.026), "ON", 0.0048, front, DIM_INK)
        s.text(a, b - (WING_H / 2 - 0.016), "ABORT - SEP" if side < 0 else "JETTISON", 0.0068, front, DIM_INK)
        s.tint(0.10 * np.clip((-WING_H / 2 + 0.05 - b) / 0.05, 0, 1), front, s2l((0.75, 0.75, 0.75)))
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
    s.groove(periodic(s.x + s.y + s.z, 0.004), 0.0012, 0.0002, strap & ~bagzone(s), darken=0.15)
    # soft goods: quilted Beta-cloth bags (stitched cells, gathers at the stitches, folds, soiling), webbing, binding, buckles
    bag_surface(s)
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
