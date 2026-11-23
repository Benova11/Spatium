"""Review renders from the *exported* FBX + PNGs (what Unity will get), neutral sun + sky, no HDRI.

  Blender --background --factory-startup --python tools/blender/preview.py -- --part tank_3m7_l16
  Blender --background --factory-startup --python tools/blender/preview.py -- --family

Writes art-source/review/parts/2026-11-20/<id>.png (three-quarter) and <id>_detail.png (close-up).
"""
import argparse
import json
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Vector, Matrix  # noqa: E402

from spatium_art import bpyutil, standards  # noqa: E402
import parts  # noqa: E402
from parts import family as F  # noqa: E402


def part_dir(spec, root):
    return Path(root) / spec.out_dir / spec.id


def material_for(spec, root, emissive_strength=0.0):
    d = part_dir(spec, root)
    side = json.loads((d / f"{spec.id}.part.json").read_text())
    tex = side["textures"]
    mat = bpy.data.materials.new(f"prev_{spec.id}")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]

    def img(name, color):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(str(d / tex[name]))
        n.image.colorspace_settings.name = "sRGB" if color else "Non-Color"
        n.interpolation = "Smart"
        return n
    bc = img("BaseColor", True)
    nt.links.new(bc.outputs["Color"], bsdf.inputs["Base Color"])
    mm = img("MaskMap", False)
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(mm.outputs["Color"], sep.inputs[0])
    nt.links.new(sep.outputs[0], bsdf.inputs["Metallic"])
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(mm.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
    nm = img("Normal", False)
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.uv_map = "UVMap"
    nt.links.new(nm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    if tex.get("Emissive") and emissive_strength > 0:
        em = img("Emissive", True)
        nt.links.new(em.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emissive_strength
    return mat, side


def import_part(spec, root, emissive_strength=0.0):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(part_dir(spec, root) / f"{spec.id}.fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    mat, side = material_for(spec, root, emissive_strength)
    keep = []
    for o in new:
        if o.type == "MESH" and not o.name.split(".")[0].endswith("_LOD0"):
            bpy.data.objects.remove(o, do_unlink=True)
            continue
        if o.type == "MESH":
            for i in range(len(o.material_slots)):
                o.material_slots[i].material = mat
            o.data.update()
        keep.append(o)
    return [o for o in keep if o.name in bpy.data.objects], side


def setup_world(sc, sun_el=32.0, sun_az=-35.0, strength=1.0):
    bpyutil.use_gpu(sc)
    sc.cycles.samples = 128
    sc.cycles.use_denoising = True
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    w = bpy.data.worlds.new("sky")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    sky = nt.nodes.new("ShaderNodeTexSky")
    sky.sky_type = "MULTIPLE_SCATTERING"
    sky.sun_disc = False
    sky.sun_elevation = math.radians(sun_el)
    sky.sun_rotation = math.atan2(-math.cos(math.radians(sun_az)), math.sin(math.radians(sun_az))) - math.pi / 2
    bg = nt.nodes["Background"]
    bg.inputs["Strength"].default_value = 0.09 * strength
    nt.links.new(sky.outputs[0], bg.inputs[0])
    sun = bpy.data.lights.new("sun", "SUN")
    sun.energy = 4.2 * strength
    sun.angle = math.radians(0.6)
    sun.color = (1.0, 0.97, 0.92)
    so = bpy.data.objects.new("sun", sun)
    # light travels along the lamp's -Z: point it from the sun direction
    # same azimuth convention as camera(): az 0 = from -Y, positive towards +X
    el, az = math.radians(sun_el), math.radians(sun_az)
    d = Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el)))
    so.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    sc.collection.objects.link(so)
    sc.view_settings.exposure = -0.6


def ground(sc, size=6000.0, z=0.0, albedo=0.22, hole=0.0):
    """Ground plane; with hole > 0 it leaves a square opening (for the pad apron, which is its own ground)."""
    me = bpy.data.meshes.new("ground")
    h = size / 2
    if hole > 0:
        o, i = h, hole
        v = [(-o, -o, z), (o, -o, z), (o, o, z), (-o, o, z), (-i, -i, z), (i, -i, z), (i, i, z), (-i, i, z)]
        me.from_pydata(v, [], [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)])
    else:
        me.from_pydata([(-h, -h, z), (h, -h, z), (h, h, z), (-h, h, z)], [], [(0, 1, 2, 3)])
    o = bpy.data.objects.new("ground", me)
    m = bpy.data.materials.new("ground")
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (albedo, albedo, albedo * 0.95, 1)
    b.inputs["Roughness"].default_value = 0.85
    me.materials.append(m)
    sc.collection.objects.link(o)
    return o


def bounds(objs):
    pts = []
    for o in objs:
        if o.type != "MESH":
            continue
        pts.extend(o.matrix_world @ Vector(c) for c in o.bound_box)
    a = np.array(pts)
    return a.min(axis=0), a.max(axis=0)


def camera(sc, target, az, el, dist, lens=50.0, res=(1600, 1000)):
    cam = bpy.data.cameras.new("cam")
    cam.lens = lens
    cam.clip_start = 0.05
    cam.clip_end = 5000
    co = bpy.data.objects.new("cam", cam)
    sc.collection.objects.link(co)
    a, e = math.radians(az), math.radians(el)
    pos = Vector(tuple(map(float, target))) + float(dist) * Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
    co.location = pos
    co.rotation_euler = (Vector(tuple(map(float, target))) - pos).to_track_quat("-Z", "Y").to_euler()
    sc.camera = co
    sc.render.resolution_x, sc.render.resolution_y = res
    return co


def fit_distance(lo, hi, lens, res, el):
    size = hi - lo
    sensor = 36.0
    fov_x = 2 * math.atan(sensor / 2 / lens)
    fov_y = 2 * math.atan(sensor * res[1] / res[0] / 2 / lens) if res[0] >= res[1] else fov_x
    if res[1] > res[0]:
        fov_x = 2 * math.atan(sensor * res[0] / res[1] / 2 / lens)
        fov_y = 2 * math.atan(sensor / 2 / lens)
    horiz = math.hypot(size[0], size[1])
    vert = size[2] * math.cos(math.radians(el)) + horiz * math.sin(math.radians(el)) * 0.5
    return 1.12 * max(horiz / 2 / math.tan(fov_x / 2), vert / 2 / math.tan(fov_y / 2)) + horiz / 2


def render(sc, path):
    sc.render.filepath = str(path)
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGB"
    bpy.ops.render.render(write_still=True)
    print("wrote", path)


def preview_part(spec, root, outdir):
    bpyutil.reset()
    sc = bpy.context.scene
    pv = spec.preview
    setup_world(sc, sun_el=pv.get("sun_el", 30.0), sun_az=pv.get("sun_az", -40.0))
    objs, side = import_part(spec, root, emissive_strength=pv.get("emissive", 0.0))
    lo, hi = bounds(objs)
    zoff = 0.0
    if spec.category != "facility":
        # stand stack parts on the ground plane at their lowest point
        zoff = -lo[2] + pv.get("lift", 0.0)
        for o in objs:
            if o.parent is None:
                o.location.z += zoff
        lo[2] += zoff
        hi[2] += zoff
    if spec.id in ("pad_apron", "pad9_apron"):
        ground(sc, z=-0.03, hole=150.0 if spec.id == "pad9_apron" else 60.0)
    else:
        ground(sc, z=-0.02 if spec.category == "facility" else 0.0)
    portrait = pv.get("portrait", (hi[2] - lo[2]) > 1.6 * max(hi[0] - lo[0], hi[1] - lo[1]))
    res = (1000, 1600) if portrait else (1600, 1000)
    el = pv.get("el", 14.0)
    lens = pv.get("lens", 50.0)
    tgt = (lo + hi) / 2
    dist = fit_distance(lo, hi, lens, res, el) * pv.get("zoom", 1.0)
    camera(sc, tgt, pv.get("az", 35.0), el, dist, lens, res)
    render(sc, outdir / f"{spec.id}.png")
    # detail close-up
    dt = pv.get("detail")
    if dt:
        p, az2, el2, d2 = dt
        p = (p[0], p[1], p[2] + zoff)
        camera(sc, p, az2, el2, d2, 50.0, (1600, 1000))
        render(sc, outdir / f"{spec.id}_detail.png")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--part")
    ap.add_argument("--family", action="store_true", help="batch-1 family (LV-1 on its pad)")
    ap.add_argument("--family2", action="store_true", help="batch-2 families (LV-9 on its pad, spacecraft, landed)")
    ap.add_argument("--root", default=str(standards.ASSETS_ART))
    ap.add_argument("--out", default=None)
    ap.add_argument("--only", nargs="*", default=None, help="interiors: render only these views (eye, detail, ...)")
    a = ap.parse_args(argv)
    reg = parts.load_all()
    batch2 = ("parts.lv9", "parts.spacecraft", "parts.facility9")
    if a.out:
        out = Path(a.out)
    elif a.part and reg[a.part].stack_role == "interior":
        out = standards.REVIEW_DIR_INTERIORS
    elif a.family2 or (a.part and reg[a.part].build.__module__ in batch2):
        out = standards.REVIEW_DIR_BATCH2
    else:
        out = standards.REVIEW_DIR
    out.mkdir(parents=True, exist_ok=True)
    import family_render
    if a.family:
        family_render.render_family(reg, a.root, out)
    elif a.family2:
        family_render.render_family2(reg, a.root, out)
    elif reg[a.part].stack_role == "interior":
        import interior_preview
        import tempfile
        scratch = Path(tempfile.mkdtemp(prefix="spatium_interior_mock_"))
        interior_preview.render_interior(reg[a.part], a.root, out, scratch, only=a.only)
    else:
        preview_part(reg[a.part], a.root, out)


if __name__ == "__main__":
    main()
