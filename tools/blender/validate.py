"""Mechanical gate for generated parts. Fails loudly (exit code 1) on any violation.

  Blender --background --factory-startup --python-exit-code 1 --python tools/blender/validate.py -- --part <id> [...]

Checks, on the exported FBX re-imported into Blender (what Unity receives):
  sidecar completeness; texture presence, PNG format and sizes; LOD object naming; node/marker naming and
  presence; FBX axis (raw import: long axis is +Y, as Unity reads it); scale (bounding cylinder vs sidecar);
  pivot (node at origin); stack-node diameters measured on the geometry against the standard size table;
  triangle budgets; material slots; manifold / no loose or degenerate geometry; UVs inside 0-1; no UV overlap
  on LOD0.
"""
import argparse
import json
import math
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bmesh  # noqa: E402
import bpy  # noqa: E402
import numpy as np  # noqa: E402

from spatium_art import standards, pngio  # noqa: E402
import parts  # noqa: E402


class Report:
    def __init__(self, pid):
        self.pid, self.errors, self.notes = pid, [], []

    def check(self, ok, msg):
        if not ok:
            self.errors.append(msg)
        return ok

    def note(self, msg):
        self.notes.append(msg)


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_fbx(path, raw=False):
    clear()
    if raw:  # no axis conversion: coordinates exactly as stored in the file (Unity's view, Y up)
        bpy.ops.import_scene.fbx(filepath=str(path), use_manual_orientation=True, axis_forward="Y", axis_up="Z")
    else:
        bpy.ops.import_scene.fbx(filepath=str(path))
    return {o.name: o for o in bpy.data.objects}


def world_verts(o):
    M = np.array(o.matrix_world)
    v = np.empty(len(o.data.vertices) * 3)
    o.data.vertices.foreach_get("co", v)
    v = v.reshape(-1, 3)
    return v @ M[:3, :3].T + M[:3, 3]


def lod_objects(objs, side, k):
    names = [f"{side['id']}_LOD{k}"] + [f"{c['name']}_LOD{k}" for c in side["objects"]]
    return [objs[n] for n in names if n in objs]


def uv_overlap(tris_uv, res=1024):
    """Count texel centres covered by more than one triangle (UV0)."""
    cnt = np.zeros((res, res), np.uint16)
    for t in tris_uv:
        p = t * res
        x0, y0 = np.floor(p.min(axis=0)).astype(int)
        x1, y1 = np.ceil(p.max(axis=0)).astype(int)
        x0, y0 = max(x0, 0), max(y0, 0)
        x1, y1 = min(x1, res), min(y1, res)
        if x1 <= x0 or y1 <= y0:
            continue
        xs, ys = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
        a, b, c = p
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-12:
            continue
        l1 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / d
        l2 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / d
        l3 = 1 - l1 - l2
        eps = 1e-6
        inside = (l1 > eps) & (l2 > eps) & (l3 > eps)
        cnt[y0:y1, x0:x1] += inside.astype(np.uint16)
    return int((cnt > 1).sum()), int((cnt > 0).sum())


def validate(spec, root):
    rep = Report(spec.id)
    d = Path(root) / spec.out_dir / spec.id
    side_p = d / f"{spec.id}.part.json"
    if not rep.check(side_p.exists(), f"missing sidecar {side_p}"):
        return rep
    side = json.loads(side_p.read_text())
    for k in standards.SIDECAR_KEYS:
        rep.check(k in side and side[k] not in (None, ""), f"sidecar missing key '{k}'")
    rep.check(side.get("id") == spec.id, "sidecar id mismatch")
    for k in ("value_kg", "method", "com_hint"):
        rep.check(k in side.get("mass", {}), f"sidecar mass missing '{k}'")

    # ---- textures
    tex = side["textures"]
    T = tex["size"]
    rep.check(T in standards.TEXTURE_SIZES, f"texture size {T} not in {standards.TEXTURE_SIZES}")
    rep.check(T == spec.tex, f"texture size {T} != spec {spec.tex}")
    want = {"BaseColor": 3, "Normal": 3, "MaskMap": 4}
    if spec.emissive:
        want["Emissive"] = 3
    rep.check(bool(tex.get("Emissive")) == spec.emissive, "Emissive presence does not match the part spec")
    for name, ch in want.items():
        fn = tex.get(name)
        p = d / fn if fn else None
        if not rep.check(p is not None and p.exists(), f"missing texture {name}"):
            continue
        rep.check(fn == f"{spec.id}_{name}.png", f"texture name {fn}")
        w, h, depth, c = pngio.read_header(p)
        rep.check((w, h) == (T, T), f"{fn}: {w}x{h} != {T}")
        rep.check(depth == 8 and c == ch, f"{fn}: depth {depth} channels {c} (want 8-bit, {ch} ch)")
        mb = p.stat().st_size / 1e6
        rep.check(mb < 60, f"{fn}: {mb:.1f} MB exceeds the 60 MB LFS ceiling")
    fbx = d / f"{spec.id}.fbx"
    if not rep.check(fbx.exists(), "missing FBX"):
        return rep
    rep.check(fbx.stat().st_size / 1e6 < 60, "FBX exceeds 60 MB")

    # ---- raw axis: Unity reads the file Y-up; the part's long axis must be +Y there
    objs = import_fbx(fbx, raw=True)
    l0 = lod_objects(objs, side, 0)
    if l0:
        v = np.concatenate([world_verts(o) for o in l0])
        ext = v.max(axis=0) - v.min(axis=0)
        bc = side["bounding_cylinder"]
        rep.check(abs(ext[1] - bc["length"]) < 0.01, f"raw FBX: Y extent {ext[1]:.3f} != length {bc['length']}"
                  " (long axis must be FBX/Unity +Y)")
        rep.check(abs(v[:, 1].min() - bc["z_min"]) < 0.01, f"raw FBX: min Y {v[:, 1].min():.3f} != z_min {bc['z_min']}")
        rep.note(f"raw FBX extents (x,y,z) = {np.round(ext, 3).tolist()}")
    # node orientation as Unity reads it: local +Y of each empty = direction mapped Blender (x,y,z) -> FBX (x,z,-y)
    conv = lambda a: np.array([a[0], a[2], -a[1]], float)
    raw_e = {o.name.split(".")[0]: o for o in objs.values() if o.type == "EMPTY"}
    for n in side["nodes"] + side["markers"]:
        e = raw_e.get(n["name"])
        if e is None:
            continue
        yax = np.array(e.matrix_world.to_3x3().col[1].normalized())
        rep.check(np.allclose(yax, conv(n["direction"]), atol=2e-3),
                  f"{n['name']}: file-space local +Y {yax.round(3)} != direction {conv(n['direction'])}")
        pos = np.array(e.matrix_world.translation)
        rep.check(np.allclose(pos, conv(n["position"]), atol=2e-3), f"{n['name']}: file-space position mismatch")

    # ---- Blender-frame import
    objs = import_fbx(fbx)
    budgets = standards.BUDGETS[side["budget_class"]]
    prev = None
    for k in range(standards.LOD_COUNT):
        lo = lod_objects(objs, side, k)
        exp = 1 + len(side["objects"])
        if not rep.check(len(lo) == exp, f"LOD{k}: found {len(lo)} of {exp} objects"):
            continue
        tris = 0
        for o in lo:
            me = o.data
            rep.check(all(len(p.vertices) == 3 for p in me.polygons), f"{o.name}: not triangulated")
            tris += len(me.polygons)
            rep.check(len(me.materials) <= standards.MAX_MATERIAL_SLOTS, f"{o.name}: {len(me.materials)} material slots")
            names = sorted(m.name.split(".")[0] for m in me.materials if m)
            allowed = sorted(s["name"] for s in side["material_slots"])
            rep.check(set(names) <= set(allowed), f"{o.name}: material names {names} not in {allowed}")
            rep.check(len(me.uv_layers) >= 1, f"{o.name}: no UV0")
            # hygiene
            bm = bmesh.new()
            bm.from_mesh(me)
            nm = sum(1 for e in bm.edges if not e.is_manifold)
            nc = sum(1 for e in bm.edges if e.is_manifold and not e.is_contiguous)
            loose_v = sum(1 for vv in bm.verts if not vv.link_faces)
            loose_e = sum(1 for e in bm.edges if not e.link_faces)
            degen = sum(1 for f in bm.faces if f.calc_area() < 1e-10)
            bm.free()
            rep.check(nm == 0, f"{o.name}: {nm} non-manifold edges")
            rep.check(nc == 0, f"{o.name}: {nc} edges with inconsistent winding")
            rep.check(loose_v == 0 and loose_e == 0, f"{o.name}: loose geometry v={loose_v} e={loose_e}")
            rep.check(degen == 0, f"{o.name}: {degen} degenerate faces")
            uv = np.empty(len(me.loops) * 2)
            me.uv_layers[0].data.foreach_get("uv", uv)
            uv = uv.reshape(-1, 2)
            rep.check(uv.min() >= -1e-5 and uv.max() <= 1 + 1e-5, f"{o.name}: UVs outside 0-1 "
                      f"[{uv.min():.4f}, {uv.max():.4f}]")
        rep.check(tris <= budgets[k], f"LOD{k}: {tris} tris > budget {budgets[k]}")
        rep.check(tris == side["lods"][k]["tris"], f"LOD{k}: {tris} tris != sidecar {side['lods'][k]['tris']}")
        if prev is not None:
            rep.check(tris < prev, f"LOD{k} ({tris}) is not lighter than LOD{k - 1} ({prev})")
        prev = tris
    # UV overlap on LOD0 (all objects share one texture set)
    l0 = lod_objects(objs, side, 0)
    tri_uv = []
    for o in l0:
        me = o.data
        uv = np.empty(len(me.loops) * 2)
        me.uv_layers[0].data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
        for p in me.polygons:
            tri_uv.append(uv[list(p.loop_indices)])
    over, cov = uv_overlap(tri_uv)
    rep.check(over <= max(4, cov // 20000), f"LOD0 UV overlap: {over} texels of {cov} (1024 grid)")
    rep.note(f"UV coverage {cov / 1024 ** 2 * 100:.1f}% (1024 grid), overlap texels {over}")

    # ---- scale & pivot
    v = np.concatenate([world_verts(o) for o in l0])
    rad = float(np.max(np.hypot(v[:, 0], v[:, 1])))
    bc = side["bounding_cylinder"]
    rep.check(abs(rad - bc["radius"]) < 0.005, f"bounding radius {rad:.4f} != sidecar {bc['radius']}")
    rep.check(abs(v[:, 2].max() - v[:, 2].min() - bc["length"]) < 0.005, "bounding length mismatch")
    empties = {o.name.split(".")[0]: o for o in objs.values() if o.type == "EMPTY"}
    listed = [n["name"] for n in side["nodes"]] + [m["name"] for m in side["markers"]]
    rep.check(sorted(empties) == sorted(listed), f"FBX empties {sorted(empties)} != sidecar {sorted(listed)}")
    pat_node = re.compile(r"^(node_(stack|radial|engine|dock)_[a-z0-9_]+|node_vehicle|node_attach)$")
    pat_mark = re.compile(r"^(fx_(thrust|rcs|vent)_[0-9]+|com_hint|eye_[a-z]+|display_[a-z]+|window_[0-9]+|light_[a-z]+_[0-9]+|ground_[a-z]+)$")
    for n in side["nodes"]:
        rep.check(bool(pat_node.match(n["name"])), f"bad node name {n['name']}")
        d = n.get("diameter")
        rep.check(isinstance(d, (int, float)) and d > 0, f"{n['name']}: missing per-node 'diameter'")
    st = {n["name"]: n for n in side["nodes"] if n["name"].startswith("node_stack_")}
    zs = [n["position"][2] for n in st.values()]
    if "node_stack_top" in st:
        rep.check(st["node_stack_top"]["position"][2] >= max(zs) - 1e-6, "node_stack_top is not the +Z-most stack node")
        rep.check(st["node_stack_top"]["direction"][2] > 0.99, "node_stack_top must point +Z")
    if "node_stack_bottom" in st:
        rep.check(st["node_stack_bottom"]["position"][2] <= min(zs) + 1e-6, "node_stack_bottom is not the -Z-most stack node")
        rep.check(st["node_stack_bottom"]["direction"][2] < -0.99, "node_stack_bottom must point -Z")
    for m in side["markers"]:
        rep.check(bool(pat_mark.match(m["name"])), f"bad marker name {m['name']}")
    rep.check("com_hint" in empties, "missing com_hint")
    for n in side["nodes"] + side["markers"]:
        e = empties.get(n["name"])
        if e is None:
            continue
        pos = np.array(e.matrix_world.translation)
        rep.check(np.allclose(pos, n["position"], atol=2e-3), f"{n['name']}: FBX position {pos.round(4)} != sidecar")
    role = spec.stack_role
    nodes = {n["name"]: n for n in side["nodes"]}
    if role == "stack":
        rep.check("node_stack_bottom" in nodes and np.allclose(nodes["node_stack_bottom"]["position"], 0, atol=1e-4),
                  "stack part: node_stack_bottom must sit at the pivot (origin)")
    elif role == "radial":
        rep.check("node_attach" in nodes and np.allclose(nodes["node_attach"]["position"], 0, atol=1e-4),
                  "radial part: node_attach must sit at the pivot (host contact point)")
    elif role == "interior":
        # an interior shares its host part's frame: no attach node; it must carry its eye point and up vectors
        rep.check(not nodes, "interior: no attach nodes (it shares the host part's frame)")
        eyes = [m for m in side["markers"] if m["name"].startswith("eye_")]
        rep.check(bool(eyes), "interior: missing an eye_* marker")
        for m in side["markers"]:
            if m["name"].startswith(("eye_", "display_", "window_")):
                rep.check(len(m.get("up", [])) == 3, f"{m['name']}: missing 'up'")
            if m["name"].startswith(("display_", "window_")):
                rep.check(len(m.get("size", [])) == 2, f"{m['name']}: missing 'size'")
    elif role == "engine":
        rep.check("node_stack_top" in nodes and np.allclose(nodes["node_stack_top"]["position"], 0, atol=1e-4),
                  "engine: node_stack_top must sit at the pivot (origin)")
    for n in side["nodes"]:
        if not n["name"].startswith("node_stack_") or role == "engine":
            continue
        D = n.get("diameter")
        if not rep.check(D in standards.STACK_DIAMETERS, f"{n['name']}: diameter {D} not in standard table"):
            continue
        z = n["position"][2]
        near = v[np.abs(v[:, 2] - z) < 0.01]
        if rep.check(len(near) > 0, f"{n['name']}: no geometry at the node plane"):
            r = float(np.max(np.hypot(near[:, 0], near[:, 1])))
            rep.check(abs(r - D / 2) <= standards.DIAMETER_TOLERANCE,
                      f"{n['name']}: measured diameter {2 * r:.4f} != standard {D}")
    for n in side["markers"]:
        if n["name"].startswith("fx_thrust_"):
            ex = np.array(n.get("exhaust", [0, 0, 0]), float)
            rep.check(abs(np.linalg.norm(ex) - 1) < 1e-3, f"{n['name']}: exhaust direction missing/not unit")
    return rep


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--part", nargs="*")
    ap.add_argument("--root", default=str(standards.ASSETS_ART))
    a = ap.parse_args(argv)
    reg = parts.load_all()
    ids = a.part or sorted(reg)
    failed = 0
    for pid in ids:
        rep = validate(reg[pid], a.root)
        status = "PASS" if not rep.errors else "FAIL"
        print(f"[validate] {pid}: {status}")
        for n in rep.notes:
            print(f"    note: {n}")
        for e in rep.errors:
            print(f"    ERROR: {e}")
        failed += bool(rep.errors)
    if failed:
        print(f"[validate] {failed} part(s) FAILED")
        sys.exit(1)
    print("[validate] all parts passed")


if __name__ == "__main__":
    main()
