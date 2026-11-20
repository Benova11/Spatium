"""Stowed-envelope check: poses each deployable appendage from its own mechanism data exactly as the game's import
does (PartMechanismImport: per piece, its logical parents' hinge turns then its own, about the pivot, right-handed,
Blender part space; aim-and-telescope braces), attaches it at its host node and measures the radius from the host's
stack axis. Fails (exit 1) if any stowed appendage exceeds the shroud allowance.

  Blender --background --factory-startup --python-exit-code 1 --python tools/blender/stow_check.py
"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import numpy as np  # noqa: E402
import parts  # noqa: E402

LIMIT_R = 2.5  # stowed appendages must lie within this radius of the host axis (shroud barrel 2.6 m)
CASES = (("solar_wing", "service_3m7", "node_radial_0"), ("solar_wing", "service_3m7", "node_radial_1"),
         ("antenna_hga", "service_3m7", "node_radial_2"), ("leg_lander", "lander_descent_3m7", "node_radial_0"))


def rot(axis, deg):
    a = np.asarray(axis, float)
    a = a / np.linalg.norm(a)
    t = math.radians(deg)
    K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + math.sin(t) * K + (1 - math.cos(t)) * K @ K


def turn(name, objs, default_axis, cache):
    """4x4 stowed turn of a piece (parent chain first, then its own hinge about its pivot)."""
    if name in cache:
        return cache[name]
    e = objs[name]
    parent = e.get("parent")
    M = turn(parent, objs, default_axis, cache) if parent in objs else np.eye(4)
    if e.get("type") == "aim_and_telescope":
        own = np.eye(4)  # handled per vertex (non-rigid)
    else:
        p = np.array(e["pivot"], float)
        R = rot(e.get("axis", default_axis), e.get("stowed_angle_deg", 0.0) - e.get("deployed_angle_deg", 0.0))
        own = np.eye(4)
        own[:3, :3] = R
        own[:3, 3] = p - R @ p
    cache[name] = M @ own
    return cache[name]


def stowed_points(spec):
    g = spec.build(0)
    mech = g.mechanism or {}
    objs = mech.get("objects", {})
    dax = mech.get("hinge_axis", [0, 0, 1])
    pts = [np.array(g.root.v)]
    cache = {}
    for ch in g.children:
        name, mesh = ch[0], ch[1]
        V = np.array(mesh.v)
        e = objs.get(name)
        if e is None:
            pts.append(V)
            continue
        if e.get("type") == "aim_and_telescope":
            p = np.array(e["pivot"], float)
            d = np.array(e["target_deployed"], float) - p
            st = np.array(e["target_stowed"], float) - p
            dh = d / np.linalg.norm(d)
            k = np.linalg.norm(st) / np.linalg.norm(d)
            v = V - p
            along = v @ dh
            v = v + np.outer(along * (k - 1), dh)
            a = np.cross(dh, st / np.linalg.norm(st))
            ang = math.degrees(math.atan2(np.linalg.norm(a), dh @ (st / np.linalg.norm(st))))
            R = rot(a, ang) if np.linalg.norm(a) > 1e-9 else np.eye(3)
            pts.append(p + v @ R.T)
            continue
        M = turn(name, objs, dax, cache)
        pts.append(V @ M[:3, :3].T + M[:3, 3])
    return np.concatenate(pts)


def host_frame(reg, host, node):
    nd = next(n for n in reg[host].build(0).nodes if n["name"] == node)
    p = np.array(nd["pos"], float)
    d = np.array(nd["axis_z"], float)
    yaw = math.atan2(d[1], d[0])
    return p, yaw


def envelope(reg, part, host, node, stowed=True):
    P = stowed_points(reg[part]) if stowed else np.concatenate(
        [np.array(reg[part].build(0).root.v)] + [np.array(c[1].v) for c in reg[part].build(0).children])
    p, yaw = host_frame(reg, host, node)
    c, s = math.cos(yaw), math.sin(yaw)
    W = np.stack([P[:, 0] * c - P[:, 1] * s, P[:, 0] * s + P[:, 1] * c, P[:, 2]], axis=1) + p
    r = np.hypot(W[:, 0], W[:, 1])
    return float(r.max()), float(W[:, 2].min()), float(W[:, 2].max())


def main():
    reg = parts.load_all()
    bad = 0
    for part, host, node in CASES:
        r, z0, z1 = envelope(reg, part, host, node)
        ok = r <= LIMIT_R
        bad += not ok
        print(f"[stow] {part} on {host}.{node}: stowed r_max {r:.3f} m, host z {z0:.2f}..{z1:.2f} m  "
              f"{'OK' if ok else 'EXCEEDS ' + str(LIMIT_R)}")
    if bad:
        print(f"[stow] {bad} appendage(s) exceed r = {LIMIT_R} m")
        sys.exit(1)
    print("[stow] all stowed appendages within the shroud allowance")


if __name__ == "__main__":
    main()
