"""Generate -> bake -> export one part (headless Blender).

  Blender --background --factory-startup --python-exit-code 1 --python tools/blender/build_part.py -- --part tank_3m7_l16

Writes Assets/_Project/Art/<Parts|Facilities>/<id>/{<id>.fbx, <id>_BaseColor.png, <id>_Normal.png,
<id>_MaskMap.png, [<id>_Emissive.png], <id>.part.json}. No .meta files, materials or prefabs.
"""
import argparse
import hashlib
import json
import math
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bpy  # noqa: E402
import numpy as np  # noqa: E402

from spatium_art import bpyutil, standards, uvpack, pngio  # noqa: E402
from spatium_art.surface import Surf, height_to_normal, l2s, dilate  # noqa: E402
import parts  # noqa: E402


def mesh_area_stats(meshes, spec):
    """Shell mass estimate + centre of mass from LOD0 face areas."""
    from parts import family  # noqa: F401
    tot_m, mom = 0.0, np.zeros(3)
    per = {}
    for mesh, piv in meshes:
        V = np.array(mesh.v)
        for f, mt in zip(mesh.f, mesh.fmat):
            th_rho = spec.shell.get(mt)
            if th_rho is None:
                continue
            p0 = V[f[0]]
            for k in range(1, len(f) - 1):
                a = 0.5 * np.linalg.norm(np.cross(V[f[k]] - p0, V[f[k + 1]] - p0))
                c = (p0 + V[f[k]] + V[f[k + 1]]) / 3
                mm = a * th_rho[0] * th_rho[1]
                tot_m += mm
                mom += mm * c
                per[mt] = per.get(mt, 0.0) + a
    for kg, pos, _ in spec.extra_mass:
        tot_m += kg
        mom += kg * np.array(pos)
    com = mom / tot_m if tot_m > 0 else np.zeros(3)
    return tot_m, com, per


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--part", required=True)
    ap.add_argument("--tex-scale", type=float, default=1.0, help="dev only: shrink textures")
    ap.add_argument("--ao-samples", type=int, default=64)
    ap.add_argument("--out-root", default=str(standards.ASSETS_ART))
    a = ap.parse_args(argv)
    t0 = time.time()
    reg = parts.load_all()
    spec = reg[a.part]
    T = int(spec.tex * a.tex_scale)
    pad = 8 if T <= 2048 else 12
    out = Path(a.out_root) / spec.out_dir / spec.id
    out.mkdir(parents=True, exist_ok=True)
    bpyutil.reset()

    slot_names = [f"{spec.id}_{s}" for s in spec.slots]
    from spatium_art import geom as _geom
    _geom.reset_sector_cache()
    geos = [spec.build(lod) for lod in range(standards.LOD_COUNT)]
    g0 = geos[0]
    islands = {}
    for m in [g0.root] + [c[1] for c in g0.children]:
        islands.update(m.islands)
    S, xf = uvpack.pack(islands, T, pad)
    print(f"[{spec.id}] islands={len(islands)} texel density {S:.1f} px/m ({1000 / S:.2f} mm/texel)")

    lod_objs, lod_tris, objects_meta = [], [], []
    for lod, g in enumerate(geos):
        root = bpyutil.make_object(g.root, xf, T, slot_names, f"{spec.id}_LOD{lod}", spec.tags, clamp=lod > 0)
        objs = [root]
        made, world = {}, {}
        for ch in g.children:
            cname, cm, piv = ch[:3]
            parent = ch[3] if len(ch) > 3 else None
            co = bpyutil.make_object(cm, xf, T, slot_names, f"{cname}_LOD{lod}", spec.tags, pivot=piv, clamp=lod > 0)
            world[cname] = np.array(piv, float)
            # FBX keeps a flat hierarchy: Blender's Apply Transform does not convert grandchildren, so every moving
            # part is a direct child of the LOD root; the logical parent (footpad on strut, panel on panel) is
            # recorded in the sidecar ("logical_parent") and in "mechanism" for the game to re-parent.
            co.parent = root
            made[cname] = co
            objs.append(co)
            if lod == 0:
                objects_meta.append({"name": cname, "lod_names": [f"{cname}_LOD{k}" for k in range(standards.LOD_COUNT)],
                                     "pivot": [round(x, 5) for x in piv],
                                     "parent": f"{spec.id}_LOD<k>",
                                     "logical_parent": parent})
        tris = sum(len(o.data.polygons) for o in objs)
        lod_tris.append(tris)
        lod_objs.append(objs)
        print(f"[{spec.id}] LOD{lod}: {tris} tris")

    # ---- bake (LOD0 only; LOD1/2 hidden so they do not occlude)
    for objs in lod_objs[1:]:
        for o in objs:
            o.hide_render = True
    maps = bpyutil.bake_maps(lod_objs[0], T, margin=pad + 4, ao_samples=a.ao_samples)
    print(f"[{spec.id}] baked in {time.time() - t0:.1f}s")
    ids = np.rint(maps["id"][..., :3] * 256).astype(np.int32)
    valid = ids[..., 0] > 0
    covered = maps["cov"][..., 0] > 0.5
    idx = np.nonzero(valid.reshape(-1))[0]
    P = maps["pos"][..., :3].reshape(-1, 3)[idx]
    N = (maps["nrm"][..., :3].reshape(-1, 3)[idx] * 2 - 1)
    ao = maps["ao"][..., 0].reshape(-1)[idx]
    s = Surf(P, N, ids[..., 0].reshape(-1)[idx], ids[..., 1].reshape(-1)[idx], ao, 1.0 / S, spec.tags, seed=spec.seed)
    spec.surface(s)
    print(f"[{spec.id}] surface program done {time.time() - t0:.1f}s")

    def full(arr, fill):
        img = np.empty((T * T,) + arr.shape[1:], np.float32)
        img[...] = fill
        img[idx] = arr
        return img.reshape((T, T) + arr.shape[1:])

    base = full(np.clip(s.base, 0, 1), np.array([0.5, 0.5, 0.5], np.float32))
    rough = full(np.clip(s.rough, 0.03, 1.0), 0.5)
    metal = full(np.clip(s.metal, 0, 1), 0.0)
    aoimg = full(np.clip(s.ao, 0, 1) * np.clip(s.cavity, 0, 1), 1.0)
    H = full(s.height, 0.0)
    Pimg = maps["pos"][..., :3]
    nrm = height_to_normal(H, Pimg, covered, gain=spec.normal_gain)
    nrm = dilate(nrm, covered, pad + 6)
    nrm[~(covered | valid)] = (0.0, 0.0, 1.0)
    nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    files = {}
    q = lambda x: np.clip(np.rint(x * 255.0), 0, 255).astype(np.uint8)
    files["BaseColor"] = f"{spec.id}_BaseColor.png"
    pngio.write_png(out / files["BaseColor"], q(l2s(base)))
    files["Normal"] = f"{spec.id}_Normal.png"
    pngio.write_png(out / files["Normal"], q(nrm * 0.5 + 0.5))
    files["MaskMap"] = f"{spec.id}_MaskMap.png"
    mask = np.stack([metal, aoimg, np.ones_like(metal), 1.0 - rough], axis=-1)
    pngio.write_png(out / files["MaskMap"], q(mask))
    if spec.emissive:
        files["Emissive"] = f"{spec.id}_Emissive.png"
        em = full(np.clip(s.emis, 0, 1), np.zeros(3, np.float32))
        pngio.write_png(out / files["Emissive"], q(l2s(em)))
    print(f"[{spec.id}] textures written {time.time() - t0:.1f}s; coverage {covered.mean() * 100:.1f}%")

    # ---- nodes & markers (part space, Blender frame)
    meshes0 = [(g0.root, (0, 0, 0))] + [(c[1], c[2]) for c in g0.children]
    shell_kg, com, areas = mesh_area_stats(meshes0, spec)
    empties = []
    for nd in g0.nodes + g0.markers:
        empties.append(bpyutil.add_empty(nd["name"], nd["pos"], nd["axis_z"], nd.get("axis_x")))
    empties.append(bpyutil.add_empty("com_hint", tuple(com), (0, 0, 1)))
    # final export materials: plain, named per slot (Unity import creates the real HDRP materials)
    for sn in slot_names:
        mat = bpy.data.materials[sn]
        mat.node_tree.nodes.clear() if mat.node_tree else None
    all_objs = [o for objs in lod_objs for o in objs]
    for o in all_objs:
        if "spt_id" in o.data.attributes:
            o.data.attributes.remove(o.data.attributes["spt_id"])
    fbx = out / f"{spec.id}.fbx"
    bpyutil.export_fbx(fbx, all_objs + empties)

    # ---- sidecar
    allv = np.array([v for m, _ in meshes0 for v in m.v])
    rad = float(np.max(np.hypot(allv[:, 0], allv[:, 1])))
    zmin, zmax = float(allv[:, 2].min()), float(allv[:, 2].max())
    if spec.mass_override:
        mass = dict(spec.mass_override)
    else:
        mass = {"value_kg": round(shell_kg, 1),
                "method": "shell estimate: LOD0 surface area per material x effective wall thickness x density"
                          + (" + listed extras" if spec.extra_mass else "")}
    mass["assumptions"] = {k: {"thickness_m": v[0], "density_kg_m3": v[1], "area_m2": round(areas.get(k, 0.0), 2)}
                           for k, v in spec.shell.items()}
    mass["extras"] = [{"kg": kg, "at": list(p), "reason": r} for kg, p, r in spec.extra_mass]
    mass["com_hint"] = [round(float(x), 4) for x in com]

    def ndict(nd, marker=False):
        d = {"name": nd["name"], "kind": nd.get("kind", "marker" if marker else "stack"),
             "position": [round(float(x), 5) for x in nd["pos"]],
             "direction": [round(float(x), 5) for x in nd["axis_z"]]}
        for k in ("diameter", "exhaust", "note", "thrust_n", "up", "size"):
            if k in nd:
                d[k] = nd[k]
        return d

    src = [HERE / "parts" / f"{m}.py" for m in parts._MODULES] + [HERE / "parts" / "family.py"]
    sha = hashlib.sha256(b"".join(p.read_bytes() for p in sorted(src))).hexdigest()
    lib_sha = hashlib.sha256(b"".join(p.read_bytes() for p in sorted((HERE / "spatium_art").glob("*.py")))).hexdigest()
    budgets = standards.BUDGETS[spec.budget_class]
    sidecar = {
        "id": spec.id,
        "category": spec.category,
        "budget_class": spec.budget_class,
        "description": spec.description,
        "units": "metres",
        "frame": {
            "authoring": "Blender, Z up = stack/thrust axis, +Y = crew/hatch/umbilical side; values below are "
                         "Blender part space",
            "pivot": {"stack": "centre of the bottom attach plane",
                      "engine": "centre of the top (gimbal) attach plane; the engine hangs along -Z",
                      "radial": "host contact point (node_attach); the part extends along +X (outward), +Z = host up",
                      "facility": "ground/apron reference point (see description)",
                      "interior": "the host part's frame (see description): parented to the host's visual at identity"}[spec.stack_role],
            "fbx_export": {"axis_forward": standards.FBX_AXIS_FORWARD, "axis_up": standards.FBX_AXIS_UP,
                           "apply_unit_scale": True, "bake_space_transform": True, "triangulated": True},
            "unity_mapping": "Blender (x, y, z) -> Unity (-x, z, -y): long axis +Y, umbilical side -Z; import "
                             "with bakeAxisConversion off",
            "node_axes": "each empty's local +Z (Blender) = 'direction' = Unity local +Y",
        },
        "bounding_cylinder": {"radius": round(rad, 4), "length": round(zmax - zmin, 4),
                              "z_min": round(zmin, 4), "z_max": round(zmax, 4)},
        "lods": [{"name": f"{spec.id}_LOD{k}", "tris": lod_tris[k], "budget": budgets[k]}
                 for k in range(standards.LOD_COUNT)],
        "objects": objects_meta,
        "material_slots": [{"index": i, "name": n} for i, n in enumerate(slot_names)],
        "textures": {"size": T, **files,
                     "BaseColor_space": "sRGB, unlit albedo (no baked lighting)",
                     "Normal_convention": standards.NORMAL_CONVENTION,
                     "MaskMap_channels": "R metallic, G ambient occlusion, B detail mask (1), A smoothness",
                     "Emissive_note": "linear-intensity mask encoded sRGB; drive strength from code" if spec.emissive else None},
        "texel_density_px_per_m": round(S, 2),
        "nodes": [ndict(n) for n in g0.nodes],
        "markers": [ndict(n, True) for n in g0.markers] + [
            {"name": "com_hint", "kind": "marker", "position": mass["com_hint"], "direction": [0, 0, 1]}],
        "mass": mass,
        "mechanism": g0.mechanism,
        "generator": {"script": "tools/blender/build_part.py", "parts_sha256": sha, "library_sha256": lib_sha,
                      "seed": spec.seed, "blender": bpy.app.version_string},
    }
    (out / f"{spec.id}.part.json").write_text(json.dumps(sidecar, indent=2) + "\n")
    print(f"[{spec.id}] done in {time.time() - t0:.1f}s -> {out}")


if __name__ == "__main__":
    main()
