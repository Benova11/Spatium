"""Review renders of an interior part (stack_role "interior") from the *exported* FBX + PNGs, seen from its eye point.

Called by preview.py for interiors. Renders, into the review folder:
  <id>_eye.png            the commander's default view: sun through the window onto the panel, Earth below
  <id>_eye_night.png      panel lighting NIGHT: no sun, floodlights low, displays dimmed (dark-adapted)
  <id>_look_left.png      head turned left and up: the commander's window
  <id>_windows_check.png  the eye view with the exterior capsule (capsule_2m5) loaded: every opening must show only the
                          exterior's painted window glass (alignment check)
  <id>_detail.png         close-up of the left and centre facets (lamps, switches, timer)
  <id>_overview.png       wide view from the pilot's couch towards the commander's side
Display quads are drawn with mock pages (the game draws them from RenderTextures).
"""
import json
import math
from pathlib import Path

import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Vector, Matrix  # noqa: E402

from spatium_art import bpyutil, pngio  # noqa: E402


def _tex_material(name, d, tex, emissive=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]

    def img(key, colour):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(str(d / tex[key]), check_existing=True)
        n.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"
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
    if tex.get("Emissive") and emissive > 0:
        em = img("Emissive", True)
        nt.links.new(em.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emissive
    return mat


def _glass():
    mat = bpy.data.materials.new("prev_glass")
    mat.use_nodes = True
    b = mat.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.9, 0.95, 1.0, 1)
    b.inputs["Roughness"].default_value = 0.02
    b.inputs["Transmission Weight"].default_value = 1.0
    b.inputs["IOR"].default_value = 1.0   # a thin pane: no refraction offset
    return mat


def _mock_page(kind, path, night):
    """A mock display page (640 x 480): enough to judge the panel, not the game's UI."""
    H, W = 480, 640
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    img = np.zeros((H, W, 3), np.float32)
    img[...] = (0.004, 0.006, 0.008)
    ink = np.array((0.75, 0.82, 0.86), np.float32)
    amber = np.array((0.95, 0.70, 0.25), np.float32)

    def rect(x0, y0, x1, y1, c):
        sel = (xx >= x0) & (xx < x1) & (yy >= y0) & (yy < y1)
        img[sel] = c
    for k in range(7):   # text rows as bars
        rect(30, 420 - k * 34, 30 + 90 + 40 * (k % 3), 434 - k * 34, ink * 0.8)
    if kind == "left":
        d = np.abs(np.hypot((xx - 430) / 160, (yy - 240) / 95) - 1)
        img[d < 0.012] = ink
        img[np.hypot(xx - 400, yy - 240) < 38] = (0.15, 0.35, 0.65)
        img[np.hypot(xx - 590, yy - 240) < 7] = amber
    elif kind == "centre":
        r = np.hypot(xx - 320, yy - 240)
        ball = r < 150
        img[ball & (yy >= 240)] = (0.10, 0.30, 0.60)
        img[ball & (yy < 240)] = (0.40, 0.25, 0.10)
        img[np.abs(r - 150) < 2] = ink
        img[ball & (np.abs(yy - 240) < 1.5)] = ink
        img[(np.abs(xx - 320) < 40) & (np.abs(yy - 240) < 2)] = amber
    elif kind == "right":
        for k in range(5):
            rect(260, 400 - k * 50, 600, 416 - k * 50, ink * 0.25)
            rect(260, 400 - k * 50, 260 + 60 * (k + 2), 416 - k * 50, amber if k == 2 else ink * 0.7)
    else:  # timer: 7-segment-ish digits
        img[...] = (0.01, 0.005, 0.0)
        for k in range(7):
            if k not in (2, 5):
                rect(40 + k * 82, 120, 40 + k * 82 + 50, 360, (1.0, 0.45, 0.08))
    img *= 0.25 if night else 1.0
    pngio.write_png(path, np.clip(np.rint((np.clip(img, 0, 1) ** (1 / 2.2)) * 255), 0, 255).astype(np.uint8))


def _display(name, marker, image, strength):
    pos, z, up = Vector(marker["position"]), Vector(marker["direction"]).normalized(), Vector(marker["up"]).normalized()
    w, h = marker["size"]
    x = up.cross(z).normalized()
    me = bpy.data.meshes.new(name)
    vs = [pos + x * (sx * w / 2) + up * (sy * h / 2) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    me.from_pydata([tuple(v) for v in vs], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new(name="UVMap")
    for i, c in enumerate(((0, 0), (1, 0), (1, 1), (0, 1))):
        uv.data[i].uv = c
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    tx = nt.nodes.new("ShaderNodeTexImage")
    tx.image = bpy.data.images.load(str(image))
    nt.links.new(tx.outputs["Color"], em.inputs["Color"])
    em.inputs["Strength"].default_value = strength
    nt.links.new(em.outputs[0], out.inputs[0])
    me.materials.append(mat)
    return o


def _camera(sc, pos, fwd, up, vfov_deg=70.0, res=(1600, 900)):
    cam = bpy.data.cameras.new("cam")
    cam.sensor_fit = "VERTICAL"
    cam.angle = math.radians(vfov_deg)
    cam.clip_start = 0.02
    cam.clip_end = 20000
    co = bpy.data.objects.new("cam", cam)
    sc.collection.objects.link(co)
    f, u = Vector(fwd).normalized(), Vector(up).normalized()
    x = f.cross(u).normalized()
    u = x.cross(f).normalized()
    co.matrix_world = Matrix(((x[0], u[0], -f[0], pos[0]), (x[1], u[1], -f[1], pos[1]), (x[2], u[2], -f[2], pos[2]), (0, 0, 0, 1)))
    sc.camera = co
    sc.render.resolution_x, sc.render.resolution_y = res
    return co


def _rot(v, axis, deg):
    return Matrix.Rotation(math.radians(deg), 3, Vector(axis)) @ Vector(v)


def render_interior(spec, root, outdir, scratch, only=None):
    d = Path(root) / spec.out_dir / spec.id
    side = json.loads((d / f"{spec.id}.part.json").read_text())
    markers = {m["name"]: m for m in side["markers"]}
    lamps_lit = {"lamp_master_caution", "lamp_stage"}
    eye = markers["eye_commander"]
    fwd, up = Vector(eye["direction"]), Vector(eye["up"])
    left = up.cross(fwd).normalized()
    pe = Vector(eye["position"]) * Vector((-1, 1, 1)) + Vector((0.05, -0.05, 0.10))
    p_detail = Vector(eye["position"]) + fwd * 0.12 + left * 0.06 - up * 0.10
    views = [
        ("eye", Vector(eye["position"]), fwd, up, 70, False, False),
        ("eye_night", Vector(eye["position"]), fwd, up, 70, True, False),
        ("look_left", Vector(eye["position"]), _rot(_rot(fwd, up, 40), left, -25), up, 70, False, False),
        ("windows_check", Vector(eye["position"]), fwd, up, 70, False, True),
        ("detail", p_detail, _rot(_rot(fwd, up, 14), left, 30), up, 45, False, False),
        ("overview", pe, _rot(_rot(fwd, up, 32), left, -12), up, 85, False, False),
    ]
    for name, pos, f, u, fov, night, exterior in views:
        if only and name not in only:
            continue
        _scene(spec, d, side, markers, scratch, night, exterior, lamps_lit)
        _camera(bpy.context.scene, pos, f, u, vfov_deg=fov)
        _render(outdir / f"{spec.id}_{name}.png")


def _render(path):
    sc = bpy.context.scene
    sc.render.filepath = str(path)
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGB"
    bpy.ops.render.render(write_still=True)
    print("wrote", path)


def _scene(spec, d, side, markers, scratch, night, exterior, lamps_lit):
    bpyutil.reset()
    sc = bpy.context.scene
    bpyutil.use_gpu(sc)
    sc.cycles.samples = 160
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 8
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.view_settings.exposure = 1.2 if night else 0.8
    w = bpy.data.worlds.new("space")
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.0, 0.0, 0.0, 1)
    tex = side["textures"]
    base = _tex_material("prev_main", d, tex)
    glass = _glass()
    lit = _tex_material("prev_lit", d, tex, emissive=6.0)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(d / f"{spec.id}.fbx"))
    for o in [o for o in bpy.data.objects if o not in before]:
        if o.type == "MESH" and not o.name.split(".")[0].endswith("_LOD0"):
            bpy.data.objects.remove(o, do_unlink=True)
            continue
        if o.type != "MESH":
            continue
        piece = o.name.split(".")[0][:-5]
        is_lit = (piece in lamps_lit) if not night else piece == "lamp_master_caution"
        for slot in o.material_slots:
            nm = slot.material.name if slot.material else ""
            slot.material = glass if nm.split(".")[0].endswith("_glass") else (lit if is_lit else base)
    if exterior:
        ed = Path(d).parents[1] / "Parts" / "capsule_2m5"
        eside = json.loads((ed / "capsule_2m5.part.json").read_text())
        emat = _tex_material("prev_ext", ed, eside["textures"])
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=str(ed / "capsule_2m5.fbx"))
        for o in [o for o in bpy.data.objects if o not in before]:
            if o.type == "MESH" and not o.name.split(".")[0].endswith("_LOD0"):
                bpy.data.objects.remove(o, do_unlink=True)
            elif o.type == "MESH":
                for slot in o.material_slots:
                    slot.material = emat
    # displays (mock pages)
    for k in ("left", "centre", "right", "timer"):
        img = Path(scratch) / f"mock_{k}{'_n' if night else ''}.png"
        _mock_page(k, img, night)
        _display(f"display_{k}", markers[f"display_{k}"], img, 0.55 if not night else 0.35)
    # floodlights
    for name, m in markers.items():
        if name.startswith("light_flood"):
            L = bpy.data.lights.new(name, "SPOT")
            L.energy = 1.2 if night else 6.0
            L.spot_size = math.radians(110)
            L.spot_blend = 0.6
            L.color = (1.0, 0.86, 0.66) if night else (1.0, 0.95, 0.88)
            L.shadow_soft_size = 0.01
            lo = bpy.data.objects.new(name, L)
            lo.location = m["position"]
            lo.rotation_euler = Vector(m["direction"]).to_track_quat("-Z", "Y").to_euler()
            sc.collection.objects.link(lo)
    if not night:
        # the Sun through the commander's window onto the panel, and the Earth below the windows
        sun = bpy.data.lights.new("sun", "SUN")
        sun.energy = 9.0
        sun.angle = math.radians(0.53)
        so = bpy.data.objects.new("sun", sun)
        travel = Vector((-0.75, -0.55, -0.35)).normalized()   # through the pilot's window, across onto the left facet
        so.rotation_euler = travel.to_track_quat("-Z", "Y").to_euler()
        sc.collection.objects.link(so)
        earth_dir = Vector((-0.5, 0.86, -0.25)).normalized()   # the limb across the commander's window
        bpy.ops.mesh.primitive_uv_sphere_add(radius=1000.0, location=tuple(earth_dir * 1600.0), segments=96,
                                             ring_count=48)
        e = bpy.context.active_object
        em = bpy.data.materials.new("earth")
        em.use_nodes = True
        b = em.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (0.06, 0.16, 0.40, 1)
        b.inputs["Roughness"].default_value = 0.6
        e.data.materials.append(em)
        w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.0005, 0.0007, 0.0012, 1)
