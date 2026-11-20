"""Engine-free mesh construction with analytic, LOD-stable UV islands.

Every primitive writes faces into a `Mesh` together with per-corner UVs in *island-local metres* and an island
key. Islands carry analytic bounds that do not depend on tessellation, so LOD1/LOD2 (built with fewer segments)
reuse the LOD0 packing transform and sample the same baked textures.

Frame: Blender, Z up (stack/thrust axis), +Y = crew/hatch/umbilical side. Units: metres.
Winding: counter-clockwise seen from outside (outward normals).
"""
import math
import numpy as np
from mathutils.geometry import tessellate_polygon
from mathutils import Vector

TAU = 2.0 * math.pi


# ----------------------------------------------------------------------------------------------- transforms
def mat_t(x=0.0, y=0.0, z=0.0):
    m = np.eye(4)
    m[:3, 3] = (x, y, z)
    return m


def mat_rz(a):
    c, s = math.cos(a), math.sin(a)
    m = np.eye(4)
    m[0, 0], m[0, 1], m[1, 0], m[1, 1] = c, -s, s, c
    return m


def mat_rx(a):
    c, s = math.cos(a), math.sin(a)
    m = np.eye(4)
    m[1, 1], m[1, 2], m[2, 1], m[2, 2] = c, -s, s, c
    return m


def mat_ry(a):
    c, s = math.cos(a), math.sin(a)
    m = np.eye(4)
    m[0, 0], m[0, 2], m[2, 0], m[2, 2] = c, s, -s, c
    return m


def mat_align_z(direction):
    """Rotation taking local +Z onto `direction` (unit)."""
    d = np.asarray(direction, float)
    d = d / np.linalg.norm(d)
    z = np.array([0.0, 0.0, 1.0])
    v = np.cross(z, d)
    c = float(np.dot(z, d))
    m = np.eye(4)
    if np.linalg.norm(v) < 1e-9:
        if c < 0:
            m[:3, :3] = np.diag([1.0, -1.0, -1.0])
        return m
    vx = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    m[:3, :3] = np.eye(3) + vx + vx @ vx * (1.0 / (1.0 + c))
    return m


def chain(*ms):
    out = np.eye(4)
    for m in ms:
        out = out @ m
    return out


def apply(M, pts):
    if M is None:
        return [tuple(map(float, p)) for p in pts]
    a = np.asarray(pts, float)
    r = a @ M[:3, :3].T + M[:3, 3]
    return [tuple(map(float, p)) for p in r]


# ----------------------------------------------------------------------------------------------- mesh store
class Mesh:
    """Faces + per-corner island-local UVs + per-face material/tag/slot."""

    def __init__(self, name):
        self.name = name
        self.v = []
        self.f = []
        self.fuv = []
        self.fisl = []
        self.fmat = []
        self.ftag = []
        self.fslot = []
        self.islands = {}

    def island(self, key, umin, vmin, umax, vmax, density=1.0):
        key = f"{self.name}:{key}"
        if key not in self.islands:
            self.islands[key] = [umin, vmin, umax, vmax, density]
        return key

    def verts(self, pts, M=None):
        i0 = len(self.v)
        self.v.extend(apply(M, pts))
        return i0

    def face(self, idx, uvs, isl, mat, tag, slot=0):
        self.f.append(tuple(idx))
        self.fuv.append(tuple(uvs))
        self.fisl.append(isl)
        self.fmat.append(mat)
        self.ftag.append(tag)
        self.fslot.append(slot)

    def tri_count(self):
        return sum(len(f) - 2 for f in self.f)


# ----------------------------------------------------------------------------------------------- 2D profiles
def fillet(points, radii, segs, closed=False):
    """Round the corners of a 2D polyline. radii[i] applies at points[i]; 0 keeps the corner sharp."""
    pts = [np.array(p, float) for p in points]
    n = len(pts)
    out = []
    for i in range(n):
        p = pts[i]
        r = radii[i] if isinstance(radii, (list, tuple)) else radii
        interior = closed or (0 < i < n - 1)
        if not interior or r <= 0 or segs <= 0:
            out.append(tuple(p))
            continue
        a, b = pts[(i - 1) % n], pts[(i + 1) % n]
        d1, d2 = p - a, b - p
        l1, l2 = np.linalg.norm(d1), np.linalg.norm(d2)
        d1, d2 = d1 / l1, d2 / l2
        cosang = float(np.clip(np.dot(d1, d2), -1, 1))
        phi = math.acos(cosang)
        if phi < 1e-4:
            out.append(tuple(p))
            continue
        t = r * math.tan(phi / 2)
        t = min(t, 0.49 * l1, 0.49 * l2)
        rr = t / math.tan(phi / 2)
        s, e = p - d1 * t, p + d2 * t
        turn = d1[0] * d2[1] - d1[1] * d2[0]
        nrm = np.array([-d1[1], d1[0]]) if turn > 0 else np.array([d1[1], -d1[0]])
        c = s + nrm * rr
        a0 = math.atan2(s[1] - c[1], s[0] - c[0])
        a1 = math.atan2(e[1] - c[1], e[0] - c[0])
        da = a1 - a0
        while da > math.pi:
            da -= TAU
        while da < -math.pi:
            da += TAU
        for k in range(segs + 1):
            ang = a0 + da * k / segs
            out.append((c[0] + rr * math.cos(ang), c[1] + rr * math.sin(ang)))
    return out


def arc_profile(r0, z0, r1, z1, n, bulge):
    """Points from (r0,z0) to (r1,z1) along a circular-ish arc; bulge>0 bows outward (+r)."""
    out = []
    for k in range(n + 1):
        t = k / n
        r = r0 + (r1 - r0) * t + bulge * math.sin(math.pi * t)
        z = z0 + (z1 - z0) * t
        out.append((r, z))
    return out


def dome_profile(R, h, z_base, n, up=True, r_end=0.0):
    """Ellipsoidal dome from (R, z_base) to the pole (r_end, z_base +/- h). Profile ordered rim -> pole."""
    out = []
    t_end = math.acos(min(1.0, r_end / R)) if r_end > 0 else math.pi / 2
    for k in range(n + 1):
        t = t_end * k / n
        r = R * math.cos(t)
        z = h * math.sin(t)
        out.append((max(r, 0.0) if k < n or r_end > 0 else 0.0, z_base + (z if up else -z)))
    return out


# ----------------------------------------------------------------------------------------------- lathe
_SECTORS = {}  # (mesh, key, run) -> sectors chosen at LOD0; LOD1/2 reuse it so island keys stay identical


def reset_sector_cache():
    _SECTORS.clear()


def _divisors(n):
    return [d for d in range(1, n + 1) if n % d == 0]


def lathe(m, prof, seg, key, mat, tag, slot=0, M=None, theta0=-math.pi / 2, max_w=3.2, density=1.0,
          closed=False, sectors=None, arc=None, label=None):
    """Revolve a 2D (r, z) profile about Z.

    Profile order defines the outward side: walk the solid's cross-section counter-clockwise in the (r, z)
    plane (up the outside, inward over the top, down the inside). Points with r == 0 become poles.
    UVs: axial runs unroll (u = (theta - theta_c) * r, v = arc length), radial runs project planar per sector.
    arc=(a0, a1) revolves only that angular range and caps both cut faces (needs a closed profile or poles).
    label=f(r_mid, z_mid, dr, dz) groups segments into UV runs explicitly, so the run structure (and therefore
    the island keys) stays identical when LOD1/LOD2 resample the profile.
    """
    pts = [(float(r), float(z)) for r, z in prof]
    n = len(pts)
    seg_ids = list(range(n - 1)) + ([n - 1] if closed else [])
    nxt = lambda i: (i + 1) % n
    cls = []
    for i in seg_ids:
        a, b = pts[i], pts[nxt(i)]
        cls.append("A" if abs(b[1] - a[1]) >= abs(b[0] - a[0]) else "R")
    runs = []
    if label is None:
        for k, i in enumerate(seg_ids):
            if runs and runs[-1][0] == cls[k]:
                runs[-1][1].append(i)
            else:
                runs.append((cls[k], [i]))
    else:
        labs = []
        for i in seg_ids:
            a, b = pts[i], pts[nxt(i)]
            labs.append(label(0.5 * (a[0] + b[0]), 0.5 * (a[1] + b[1]), b[0] - a[0], b[1] - a[1]))
        groups = []
        for k, i in enumerate(seg_ids):
            if groups and groups[-1][0] == labs[k]:
                groups[-1][1].append(i)
            else:
                groups.append((labs[k], [i]))
        for lab, sids in groups:  # labelled runs unroll axially unless the label ends in "R"
            runs.append(("R" if isinstance(lab, tuple) and lab[-1] == "R" else "A", sids))
    pole = [p[0] < 1e-7 for p in pts]
    sg = [0.0]
    for i in range(1, n):
        sg.append(sg[-1] + math.hypot(pts[i][0] - pts[i - 1][0], pts[i][1] - pts[i - 1][1]))
    span = TAU if arc is None else (arc[1] - arc[0])
    if arc is not None:
        theta0 = arc[0]
    dth = span / seg
    ncol = seg if arc is None else seg + 1
    # vertices
    vid = {}
    for i, (r, z) in enumerate(pts):
        if pole[i]:
            vid[(i, 0)] = m.verts([(0.0, 0.0, z)], M)
        else:
            base = m.verts([(r * math.cos(theta0 + j * dth), r * math.sin(theta0 + j * dth), z) for j in range(ncol)], M)
            for j in range(ncol):
                vid[(i, j)] = base + j

    def V(i, j):
        return vid[(i, 0)] if pole[i] else vid[(i, j % ncol)]

    if arc is not None:  # cap both cut faces with the (r, z) cross-section
        rs_all, zs_all = [p[0] for p in pts], [p[1] for p in pts]
        tris = tessellate_polygon([[Vector((r, z, 0.0)) for r, z in pts]])
        for end, j in ((0, 0), (1, seg)):
            ic = m.island(f"{key}.cap{end}", min(rs_all), min(zs_all), max(rs_all), max(zs_all), density if not callable(density) else 1.0)
            for t in tris:
                a, b, c = (pts[q] for q in t)
                cr = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
                if abs(cr) < 1e-12:
                    continue
                tt = list(t) if (cr > 0) == (end == 0) else [t[0], t[2], t[1]]
                m.face([V(q, j) for q in tt], [pts[q] for q in tt], ic, mat, tag, slot)

    for ri, (kind, sids) in enumerate(runs):
        ivs = sids + [nxt(sids[-1])]
        rs = [pts[i][0] for i in ivs]
        rmax, rmin = max(rs), min(rs)
        # arc length from the profile start (stable when LODs resample a run), by position in the run so a run
        # that wraps round a closed profile does not overwrite its start value
        s_pos = [sg[ivs[0]]]
        for i in sids:
            a, b = pts[i], pts[nxt(i)]
            s_pos.append(s_pos[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
        s0, L = s_pos[0], s_pos[-1]
        if kind == "R" and rmin < 0.35 * rmax:
            mode, nsec = "D", 1
        else:
            mode = "A" if kind == "A" else "R"
            if sectors:
                nsec = sectors
            else:
                nsec = seg
                for d in _divisors(seg):
                    if span * rmax / d <= max_w:
                        nsec = d
                        break
        ck = (m.name, key, ri)
        if ck in _SECTORS and mode != "D":
            want = _SECTORS[ck]
            nsec = max(d for d in _divisors(seg) if d <= want)
        else:
            _SECTORS[ck] = nsec
        per = seg // nsec
        hw = span / (2 * nsec)
        isl = []
        for k in range(nsec):
            if mode == "A":
                b = (-hw * rmax, s0, hw * rmax, L)
            elif mode == "R":
                if hw <= math.pi / 2:
                    su, vlo = rmax * math.sin(hw), rmin * math.cos(hw)
                else:
                    su, vlo = rmax, rmax * math.cos(hw)
                b = (-su, vlo, su, rmax)
            else:
                b = (-rmax, -rmax, rmax, rmax)
            dens = density(rmin, rmax, kind) if callable(density) else density
            isl.append(m.island(f"{key}.{ri}.{k}", *b, density=dens))

        def uv(i, theta, k, sv):
            r = pts[i][0]
            if mode == "A":
                tc = theta0 + (k + 0.5) * per * dth
                return ((theta - tc) * r, sv)
            if mode == "R":
                tc = theta0 + (k + 0.5) * per * dth
                ph = theta - tc
                return (r * math.sin(ph), r * math.cos(ph))
            return (r * math.cos(theta), r * math.sin(theta))

        for q, i in enumerate(sids):
            i2 = nxt(i)
            sa, sb = s_pos[q], s_pos[q + 1]
            for j in range(seg):
                k = j // per
                ta, tb = theta0 + j * dth, theta0 + (j + 1) * dth
                a0, a1, b0, b1 = V(i, j), V(i, j + 1), V(i2, j), V(i2, j + 1)
                ua0, ua1, ub0, ub1 = uv(i, ta, k, sa), uv(i, tb, k, sa), uv(i2, ta, k, sb), uv(i2, tb, k, sb)
                if pole[i] and pole[i2]:
                    continue
                if pole[i]:
                    m.face((a0, b1, b0), (uv(i, 0.5 * (ta + tb), k, sa), ub1, ub0), isl[k], mat, tag, slot)
                elif pole[i2]:
                    m.face((a0, a1, b1), (ua0, ua1, uv(i2, 0.5 * (ta + tb), k, sb)), isl[k], mat, tag, slot)
                else:
                    m.face((a0, a1, b1, b0), (ua0, ua1, ub1, ub0), isl[k], mat, tag, slot)


# ----------------------------------------------------------------------------------------------- box
def box(m, size, key, mat, tag, slot=0, M=None, chamfer=0.01, density=1.0):
    """Chamfered box centred at the origin (then transformed by M). Six analytic islands."""
    a, b, c = size[0] / 2, size[1] / 2, size[2] / 2
    e = min(chamfer, 0.45 * min(a, b, c) * 2)
    e = max(e, 1e-4)
    half = (a, b, c)
    V = {}
    pts = []
    for ax in range(3):
        o1, o2 = [x for x in range(3) if x != ax]
        for s in (-1, 1):
            for s1 in (-1, 1):
                for s2 in (-1, 1):
                    p = [0.0, 0.0, 0.0]
                    p[ax] = s * half[ax]
                    p[o1] = s1 * (half[o1] - e)
                    p[o2] = s2 * (half[o2] - e)
                    V[(ax, s, s1, s2)] = len(pts)
                    pts.append(tuple(p))
    base = m.verts(pts, M)
    P = np.array(pts)
    isl = {
        2: m.island(f"{key}.zp", -a, -b, a, b, density), -2: m.island(f"{key}.zn", -a, -b, a, b, density),
        0: m.island(f"{key}.xp", -b, -(c - e), b, c - e, density),
        -10: m.island(f"{key}.xn", -b, -(c - e), b, c - e, density),
        1: m.island(f"{key}.yp", -(a - e), -(c - e), a - e, c - e, density),
        -1: m.island(f"{key}.yn", -(a - e), -(c - e), a - e, c - e, density),
    }

    def proj(island_axis, p):
        if island_axis == 2:
            return (p[0], p[1])
        if island_axis == 0:
            return (p[1], p[2])
        return (p[0], p[2])

    def emit(loc, island_axis, sign):
        cen = P[list(loc)].mean(axis=0)
        n = np.cross(P[loc[1]] - P[loc[0]], P[loc[2]] - P[loc[1]])
        if np.dot(n, cen) < 0:
            loc = list(reversed(loc))
        k = {(2, 1): 2, (2, -1): -2, (0, 1): 0, (0, -1): -10, (1, 1): 1, (1, -1): -1}[(island_axis, sign)]
        m.face([base + i for i in loc], [proj(island_axis, P[i]) for i in loc], isl[k], mat, tag, slot)

    for ax in range(3):
        for s in (-1, 1):
            emit([V[(ax, s, -1, -1)], V[(ax, s, 1, -1)], V[(ax, s, 1, 1)], V[(ax, s, -1, 1)]], ax, s)
    # edge strips
    for i, j in ((0, 1), (0, 2), (1, 2)):
        k3 = 3 - i - j
        for si in (-1, 1):
            for sj in (-1, 1):
                def vi(ax, s, other_ax, other_s, third_s):
                    o1, o2 = [x for x in range(3) if x != ax]
                    sig = {other_ax: other_s, k3: third_s}
                    return V[(ax, s, sig[o1], sig[o2])]
                q = [vi(i, si, j, sj, -1), vi(i, si, j, sj, 1), vi(j, sj, i, si, 1), vi(j, sj, i, si, -1)]
                if 2 in (i, j):  # strips touching a Z face belong to that Z island
                    emit(q, 2, si if i == 2 else sj)
                else:  # vertical X-Y strip belongs to the X island
                    emit(q, 0, si)
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                emit([V[(0, sx, sy, sz)], V[(1, sy, sx, sz)], V[(2, sz, sx, sy)]], 2, sz)


# ----------------------------------------------------------------------------------------------- prism / plate
def prism(m, outer, z0, z1, key, mat, tag, slot=0, M=None, holes=(), density=1.0, max_w=6.0, caps=True,
          side_density=None, bot_density=None):
    """Extrude a CCW 2D polygon (with optional CW holes) along local Z from z0 to z1."""
    loops = [list(outer)] + [list(h) for h in holes]
    # orient: outer CCW, holes CW
    def area(lp):
        return 0.5 * sum(lp[i][0] * lp[(i + 1) % len(lp)][1] - lp[(i + 1) % len(lp)][0] * lp[i][1] for i in range(len(lp)))
    if area(loops[0]) < 0:
        loops[0].reverse()
    for h in loops[1:]:
        if area(h) > 0:
            h.reverse()
    allp = [p for lp in loops for p in lp]
    xs, ys = [p[0] for p in allp], [p[1] for p in allp]
    bot = m.verts([(x, y, z0) for x, y in allp], M)
    top = m.verts([(x, y, z1) for x, y in allp], M)
    sd = side_density if side_density is not None else density
    if caps:
        ib = m.island(f"{key}.bot", min(xs), min(ys), max(xs), max(ys), density if bot_density is None else bot_density)
        it = m.island(f"{key}.top", min(xs), min(ys), max(xs), max(ys), density)
        tris = tessellate_polygon([[Vector((x, y, 0.0)) for x, y in lp] for lp in loops])
        for t in tris:
            a, b, c = (allp[i] for i in t)
            cr = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
            if abs(cr) < 1e-12:
                continue
            tt = t if cr > 0 else (t[0], t[2], t[1])
            m.face([top + i for i in tt], [allp[i] for i in tt], it, mat, tag, slot)
            tb = (tt[0], tt[2], tt[1])
            m.face([bot + i for i in tb], [allp[i] for i in tb], ib, mat, tag, slot)
    off = 0
    for li, lp in enumerate(loops):
        n = len(lp)
        per = [math.dist(lp[i], lp[(i + 1) % n]) for i in range(n)]
        total = sum(per)
        nsplit = max(1, math.ceil(total / max_w))
        acc = 0.0
        chunk_len = total / nsplit
        bounds = {}
        faces = []
        for i in range(n):
            ck = min(nsplit - 1, int((acc + per[i] * 0.5) / chunk_len))
            u0 = acc - ck * chunk_len
            faces.append((i, ck, u0, u0 + per[i]))
            lo, hi = bounds.get(ck, (1e9, -1e9))
            bounds[ck] = (min(lo, u0), max(hi, u0 + per[i]))
            acc += per[i]
        isl = {ck: m.island(f"{key}.side{li}.{ck}", lo, 0.0, hi, z1 - z0, sd) for ck, (lo, hi) in bounds.items()}
        for i, ck, ua, ub in faces:
            j = (i + 1) % n
            m.face((bot + off + i, bot + off + j, top + off + j, top + off + i),
                   ((ua, 0.0), (ub, 0.0), (ub, z1 - z0), (ua, z1 - z0)), isl[ck], mat, tag, slot)
        off += n


def circle2d(r, n, cx=0.0, cy=0.0, a0=0.0):
    return [(cx + r * math.cos(a0 + TAU * k / n), cy + r * math.sin(a0 + TAU * k / n)) for k in range(n)]


def rounded_rect2d(w, h, r, segs, cx=0.0, cy=0.0):
    pts = [(cx - w / 2, cy - h / 2), (cx + w / 2, cy - h / 2), (cx + w / 2, cy + h / 2), (cx - w / 2, cy + h / 2)]
    return fillet(pts, [r] * 4, segs, closed=True)


# ----------------------------------------------------------------------------------------------- tube sweep
def fillet3d(points, radius, segs):
    pts = [np.array(p, float) for p in points]
    out = [pts[0]]
    for i in range(1, len(pts) - 1):
        p, a, b = pts[i], pts[i - 1], pts[i + 1]
        d1, d2 = p - a, b - p
        l1, l2 = np.linalg.norm(d1), np.linalg.norm(d2)
        d1, d2 = d1 / l1, d2 / l2
        phi = math.acos(float(np.clip(np.dot(d1, d2), -1, 1)))
        if phi < 1e-3 or segs <= 0:
            out.append(p)
            continue
        t = min(radius * math.tan(phi / 2), 0.49 * l1, 0.49 * l2)
        s, e = p - d1 * t, p + d2 * t
        for k in range(segs + 1):
            u = k / segs
            # quadratic Bezier through the corner approximates the arc well for pipe bends
            q = (1 - u) ** 2 * s + 2 * (1 - u) * u * p + u ** 2 * e
            out.append(q)
    out.append(pts[-1])
    return out


def tube(m, path, radius, sides, key, mat, tag, slot=0, density=1.0, caps=(True, True), max_len=4.0, radii=None):
    """Sweep a circle along a polyline path (already in part space)."""
    P = [np.array(p, float) for p in path]
    n = len(P)
    T = []
    for i in range(n):
        if i == 0:
            t = P[1] - P[0]
        elif i == n - 1:
            t = P[-1] - P[-2]
        else:
            t = (P[i] - P[i - 1]) / np.linalg.norm(P[i] - P[i - 1]) + (P[i + 1] - P[i]) / np.linalg.norm(P[i + 1] - P[i])
        T.append(t / np.linalg.norm(t))
    ref = np.array([0.0, 0.0, 1.0]) if abs(T[0][2]) < 0.9 else np.array([1.0, 0.0, 0.0])
    n1 = np.cross(T[0], ref)
    n1 /= np.linalg.norm(n1)
    frames = [n1]
    for i in range(1, n):
        a, b = T[i - 1], T[i]
        v = np.cross(a, b)
        s = np.linalg.norm(v)
        c = float(np.dot(a, b))
        f = frames[-1]
        if s > 1e-9:
            k = v / s
            ang = math.atan2(s, c)
            f = f * math.cos(ang) + np.cross(k, f) * math.sin(ang) + k * np.dot(k, f) * (1 - math.cos(ang))
        f = f - T[i] * np.dot(f, T[i])
        frames.append(f / np.linalg.norm(f))
    rad = radii if radii is not None else [radius] * n
    ring = []
    for i in range(n):
        n2 = np.cross(T[i], frames[i])
        ring.append(m.verts([tuple(P[i] + rad[i] * (math.cos(TAU * k / sides) * frames[i] + math.sin(TAU * k / sides) * n2))
                             for k in range(sides)]))
    s_acc = [0.0]
    for i in range(1, n):
        s_acc.append(s_acc[-1] + float(np.linalg.norm(P[i] - P[i - 1])))
    total = s_acc[-1]
    nchunk = max(1, math.ceil(total / max_len))
    cl = total / nchunk
    rmax = max(rad)
    circ = TAU * rmax
    chunk_of = [min(nchunk - 1, int((0.5 * (s_acc[i] + s_acc[i + 1])) / cl)) for i in range(n - 1)]
    bounds = {}
    for i in range(n - 1):
        ck = chunk_of[i]
        lo, hi = bounds.get(ck, (1e9, -1e9))
        bounds[ck] = (min(lo, s_acc[i]), max(hi, s_acc[i + 1]))
    isl = {ck: m.island(f"{key}.side{ck}", 0.0, lo, circ, hi, density) for ck, (lo, hi) in bounds.items()}
    for i in range(n - 1):
        for k in range(sides):
            k2 = (k + 1) % sides
            ua, ub = circ * k / sides, circ * (k + 1) / sides
            m.face((ring[i] + k, ring[i] + k2, ring[i + 1] + k2, ring[i + 1] + k),
                   ((ua, s_acc[i]), (ub, s_acc[i]), (ub, s_acc[i + 1]), (ua, s_acc[i + 1])), isl[chunk_of[i]], mat, tag, slot)
    for end, idx in ((0, 0), (1, n - 1)):
        if not caps[end]:
            continue
        r = rad[idx]
        ic = m.island(f"{key}.cap{end}", -r, -r, r, r, density)
        c = m.verts([tuple(P[idx])])
        uvr = [(r * math.cos(TAU * k / sides), r * math.sin(TAU * k / sides)) for k in range(sides)]
        for k in range(sides):
            k2 = (k + 1) % sides
            if end == 1:
                m.face((c, ring[idx] + k, ring[idx] + k2), ((0, 0), uvr[k], uvr[k2]), ic, mat, tag, slot)
            else:
                m.face((c, ring[idx] + k2, ring[idx] + k), ((0, 0), uvr[k2], uvr[k]), ic, mat, tag, slot)


def beam(m, p0, p1, w, h, key, mat, tag, slot=0, chamfer=0.006, density=1.0, up=(0, 0, 1)):
    """Box member from p0 to p1 with cross-section w x h."""
    p0, p1 = np.array(p0, float), np.array(p1, float)
    d = p1 - p0
    L = float(np.linalg.norm(d))
    z = d / L
    u = np.array(up, float)
    if abs(np.dot(u, z)) > 0.95:
        u = np.array([1.0, 0.0, 0.0]) if abs(z[0]) < 0.9 else np.array([0.0, 1.0, 0.0])
    x = np.cross(u, z)
    x /= np.linalg.norm(x)
    y = np.cross(z, x)
    M = np.eye(4)
    M[:3, 0], M[:3, 1], M[:3, 2] = x, y, z
    M[:3, 3] = (p0 + p1) / 2
    box(m, (w, h, L), key, mat, tag, slot, M, chamfer, density)
