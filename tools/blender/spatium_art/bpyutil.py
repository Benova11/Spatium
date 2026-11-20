"""Blender-side helpers: mesh objects from geom.Mesh, hard-surface normals, nodes, Cycles bakes, FBX export."""
import math
import bmesh
import bpy
import numpy as np
from mathutils import Matrix

from . import geom, standards, uvpack
from .surface import MAT_INDEX


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.unit_settings.scale_length = 1.0


def use_gpu(scene):
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    try:
        prefs.compute_device_type = "METAL"
        prefs.get_devices()
        for d in prefs.devices:
            d.use = d.type == "METAL"
        scene.cycles.device = "GPU"
    except Exception:  # CPU fallback keeps the pipeline runnable anywhere
        scene.cycles.device = "CPU"
    scene.cycles.seed = 0


def make_object(mesh, xf, T, slots, name, tag_names, pivot=(0.0, 0.0, 0.0), sharp_deg=35.0, clamp=False):
    """Create a triangulated, hard-surface-shaded object from a geom.Mesh using the shared UV transform."""
    me = bpy.data.meshes.new(name)
    piv = np.array(pivot, float)
    verts = [tuple(np.array(v) - piv) for v in mesh.v]
    me.from_pydata(verts, [], [list(f) for f in mesh.f])
    uvl = me.uv_layers.new(name="UVMap")
    flat = []
    for isl, uvs in zip(mesh.fisl, mesh.fuv):
        if isl not in xf:
            if not clamp:
                raise KeyError(f"island {isl} has no LOD0 packing")
            # LOD1/2 only: a resampled profile grouped into a different run/sector; borrow the nearest LOD0 island
            # of the same primitive (UVs are clamped into it)
            head = isl.rsplit(".", 2)[0]
            cands = sorted(k for k in xf if k.startswith(head + "."))
            if not cands:
                raise KeyError(f"island {isl} has no LOD0 packing")
            isl = min(cands, key=lambda k: abs(hash(k) % 1) + abs(len(k) - len(isl)) + (0 if k.split(".")[-2:-1] == isl.split(".")[-2:-1] else 1))
        for u, v in uvs:
            flat.extend(uvpack.apply_uv(xf, isl, u, v, T, clamp))
    uvl.data.foreach_set("uv", flat)
    att = me.attributes.new("spt_id", "FLOAT_VECTOR", "FACE")
    tid = {t: i + 1 for i, t in enumerate(tag_names)}
    ids = []
    for mt, tg in zip(mesh.fmat, mesh.ftag):
        ids.extend((MAT_INDEX[mt] / 256.0, tid[tg] / 256.0, 0.0))
    att.data.foreach_set("vector", ids)
    me.polygons.foreach_set("material_index", list(mesh.fslot))
    for s in slots:
        me.materials.append(bpy.data.materials.get(s) or bpy.data.materials.new(s))
    me.validate(clean_customdata=False)
    obj = bpy.data.objects.new(name, me)
    obj.location = tuple(piv)
    bpy.context.scene.collection.objects.link(obj)
    # triangulate deterministically, then hard-surface normals: sharp by angle + face-area weighted normals
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="SHORT_EDGE", ngon_method="BEAUTY")
    bm.to_mesh(me)
    bm.free()
    me.shade_smooth()
    me.set_sharp_from_angle(angle=math.radians(sharp_deg))
    mod = obj.modifiers.new("wn", "WEIGHTED_NORMAL")
    mod.keep_sharp = True
    mod.mode = "FACE_AREA"
    mod.weight = 50
    with bpy.context.temp_override(object=obj, active_object=obj):
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return obj


def add_empty(name, pos, axis_z, axis_x=None, size=0.3):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = "ARROWS"
    e.empty_display_size = size
    R = geom.mat_align_z(axis_z)
    if axis_x is not None:
        z = np.array(axis_z, float) / np.linalg.norm(axis_z)
        x = np.array(axis_x, float)
        x = x - z * np.dot(x, z)
        x /= np.linalg.norm(x)
        y = np.cross(z, x)
        R = np.eye(4)
        R[:3, 0], R[:3, 1], R[:3, 2] = x, y, z
    R[:3, 3] = pos
    e.matrix_world = Matrix(R.tolist())
    bpy.context.scene.collection.objects.link(e)
    return e


# ----------------------------------------------------------------------------------------------- bake
def _bake_material(mat, img):
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    attr = nt.nodes.new("ShaderNodeAttribute")
    attr.attribute_name = "spt_id"
    attr.attribute_type = "GEOMETRY"
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    nt.nodes.active = tex
    return em, attr, tex


def bake_maps(objs, T, margin=16, ao_samples=64, ao_distance=0.6):
    """Returns dict of (T, T, 4) float arrays: pos, nrm, id, cov, ao."""
    sc = bpy.context.scene
    use_gpu(sc)
    sc.cycles.use_denoising = False
    sc.render.bake.target = "IMAGE_TEXTURES"
    if sc.world is None:
        sc.world = bpy.data.worlds.new("bake_world")
    sc.world.light_settings.distance = ao_distance
    imgs = {k: bpy.data.images.new(f"bake_{k}", T, T, alpha=True, float_buffer=True) for k in ("pos", "nrm", "id", "cov", "ao")}
    for im in imgs.values():
        im.colorspace_settings.name = "Non-Color"
    mats = []
    for o in objs:
        for slot in o.material_slots:
            if slot.material not in mats:
                mats.append(slot.material)
    hooks = [_bake_material(m, imgs["pos"]) for m in mats]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]

    def run(kind, btype, samples, mgn, mtype, emit=None):
        sc.cycles.samples = samples
        sc.cycles.filter_width = 0.01 if samples == 1 else 1.0
        for em, attr, tex in hooks:
            tex.image = imgs[kind]
            for l in list(em.inputs["Color"].links):
                em.id_data.links.remove(l)
            if emit == "id":
                em.id_data.links.new(attr.outputs["Vector"], em.inputs["Color"])
            else:
                em.inputs["Color"].default_value = (1, 1, 1, 1)
        bpy.ops.object.bake(type=btype, margin=mgn, margin_type=mtype, use_clear=True, normal_space="OBJECT",
                            normal_r="POS_X", normal_g="POS_Y", normal_b="POS_Z", target="IMAGE_TEXTURES")
        buf = np.empty(T * T * 4, np.float32)
        imgs[kind].pixels.foreach_get(buf)
        return buf.reshape(T, T, 4)

    out = {
        "cov": run("cov", "EMIT", 1, 0, "EXTEND"),
        "id": run("id", "EMIT", 1, margin, "EXTEND", emit="id"),
        "pos": run("pos", "POSITION", 1, margin, "EXTEND"),
        "nrm": run("nrm", "NORMAL", 1, margin, "EXTEND"),
        "ao": run("ao", "AO", ao_samples, margin, "ADJACENT_FACES"),
    }
    return out


# ----------------------------------------------------------------------------------------------- export
def export_fbx(path, objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=str(path), use_selection=True, object_types={"MESH", "EMPTY"},
        axis_forward=standards.FBX_AXIS_FORWARD, axis_up=standards.FBX_AXIS_UP,
        apply_unit_scale=True, bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="OFF",
        use_tspace=True, use_triangles=True, use_custom_props=False, add_leaf_bones=False, bake_anim=False,
        path_mode="STRIP", embed_textures=False, use_metadata=False)
