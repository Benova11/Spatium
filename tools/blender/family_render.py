"""Family render: the stacked Sprint-1 vehicle on the pad, assembled from the exported FBXs via their nodes.

Called from preview.py --family. Stack (bottom up): mount_3m7_9 (+9 x engine_booster) - tank_3m7_l16 x 2 -
interstage_3m7 (encloses engine_vacuum) - tank_3m7_l6_upper - fairing_3m7 (adapter_payload_3m7 inside).
"""
import json
import math
from pathlib import Path

import bpy
from mathutils import Vector

import preview
from spatium_art import bpyutil


def sidecar(reg, root, pid):
    spec = reg[pid]
    return json.loads((Path(root) / spec.out_dir / pid / f"{pid}.part.json").read_text())


def node(side, name):
    return Vector(next(n for n in side["nodes"] if n["name"] == name)["position"])


def place(reg, root, pid, loc, yaw=0.0):
    """Import a part and place its frame at loc (Blender frame), rotated by yaw about +Z."""
    objs, _ = preview.import_part(reg[pid], root)
    from mathutils import Matrix
    Rz = Matrix.Rotation(yaw, 4, "Z")
    T = Matrix.Translation(Vector(loc))
    for o in objs:
        if o.parent is None:
            o.matrix_world = T @ Rz @ o.matrix_world
    return objs


def place_radial(reg, root, pid, host_loc, host_yaw, nd):
    """Radial part on a host node: part +X along the node direction, origin on the node."""
    from mathutils import Matrix
    p = Matrix.Rotation(host_yaw, 4, "Z") @ Vector(nd["position"])
    d = Matrix.Rotation(host_yaw, 3, "Z") @ Vector(nd["direction"])
    return place(reg, root, pid, Vector(host_loc) + p, math.atan2(d.y, d.x))


def lv9_assemble(reg, root, with_pad=True):
    from parts import family as F
    sc = {pid: sidecar(reg, root, pid) for pid in reg}
    if with_pad:
        for pid in ("pad9_apron", "pad9_mount", "pad9_tower"):
            place(reg, root, pid, (0, 0, 0))
    z = node(sc["pad9_mount"], "node_vehicle") if with_pad else Vector((0, 0, 0))
    eng = [n for n in sc["mount_9m_34"]["nodes"] if n["name"].startswith("node_engine_")]
    top_e = node(sc["engine_heavy"], "node_stack_top")
    place(reg, root, "mount_9m_34", z)
    for n in eng:
        place(reg, root, "engine_heavy", z + Vector(n["position"]) - top_e)
    z = z + node(sc["mount_9m_34"], "node_stack_top")
    twist = [0, 3, 6, 1, 4, 7, 2, 5, 0, 3, 6]   # 45-degree steps: no two neighbours share an orientation
    for k in range(11):
        place(reg, root, "tank_9m_l8", z, math.radians(45 * twist[k]))
        z = z + node(sc["tank_9m_l8"], "node_stack_top")
    place(reg, root, "interstage_9m", z)
    z = z + node(sc["interstage_9m"], "node_stack_top")
    place(reg, root, "mount_9m_34", z)
    for i in F.S2_ENGINE_NODES:
        place(reg, root, "engine_heavy", z + Vector(eng[i]["position"]) - top_e)
    z = z + node(sc["mount_9m_34"], "node_stack_top")
    for k in range(3):
        place(reg, root, "tank_9m_l8", z, math.radians(45 * twist[k + 4]))
        z = z + node(sc["tank_9m_l8"], "node_stack_top")
    place(reg, root, "adapter_9m_3m7", z)
    z = z + node(sc["adapter_9m_3m7"], "node_stack_top")
    place(reg, root, "tank_3m7_l6_upper", z)
    place(reg, root, "engine_vacuum", z + node(sc["tank_3m7_l6_upper"], "node_engine_0"))
    z = z + node(sc["tank_3m7_l6_upper"], "node_stack_top")
    place(reg, root, "tank_3m7_l16", z)
    z = z + node(sc["tank_3m7_l16"], "node_stack_top")
    place(reg, root, "adapter_payload_3m7", z)
    z = z + node(sc["adapter_payload_3m7"], "node_stack_top")
    place(reg, root, "fairing_lander_5m2", z)
    place(reg, root, "decoupler_3m7", z)
    z = z + node(sc["decoupler_3m7"], "node_stack_top")
    place(reg, root, "lander_descent_3m7", z)
    z = z + node(sc["lander_descent_3m7"], "node_stack_top")
    place(reg, root, "service_3m7", z)
    z = z + node(sc["service_3m7"], "node_stack_top")
    place(reg, root, "heatshield_2m5", z)
    z = z + node(sc["heatshield_2m5"], "node_stack_top")
    place(reg, root, "capsule_2m5", z)
    return z.z + sc["capsule_2m5"]["bounding_cylinder"]["z_max"]


def spacecraft_assemble(reg, root, z0):
    """Landed configuration: descent stage on deployed legs, return stage with appendages, heat shield, capsule."""
    sc = {pid: sidecar(reg, root, pid) for pid in reg}
    z = Vector((0, 0, z0))
    place(reg, root, "lander_descent_3m7", z)
    place(reg, root, "engine_lander", z + node(sc["lander_descent_3m7"], "node_engine_0"))
    for n in sc["lander_descent_3m7"]["nodes"]:
        if n["name"].startswith("node_radial_"):
            place_radial(reg, root, "leg_lander", z, 0.0, n)
    z = z + node(sc["lander_descent_3m7"], "node_stack_top")
    place(reg, root, "service_3m7", z)
    place(reg, root, "engine_lander", z + node(sc["service_3m7"], "node_engine_0"))
    radial = {n["name"]: n for n in sc["service_3m7"]["nodes"] if n["name"].startswith("node_radial_")}
    for nm, pid in (("node_radial_0", "solar_wing"), ("node_radial_1", "solar_wing"), ("node_radial_2", "antenna_hga"),
                    ("node_radial_3", "rcs_quad"), ("node_radial_4", "rcs_quad"), ("node_radial_5", "rcs_quad"),
                    ("node_radial_6", "rcs_quad")):
        place_radial(reg, root, pid, z, 0.0, radial[nm])
    z = z + node(sc["service_3m7"], "node_stack_top")
    place(reg, root, "heatshield_2m5", z)
    z = z + node(sc["heatshield_2m5"], "node_stack_top")
    place(reg, root, "capsule_2m5", z)
    return z.z + 2.4


def space_world(s, sun_el=12.0, sun_az=-60.0):
    preview.setup_world(s, sun_el=sun_el, sun_az=sun_az, strength=1.0)
    bg = s.world.node_tree.nodes["Background"]
    for l in list(bg.inputs[0].links):
        s.world.node_tree.links.remove(l)
    bg.inputs[0].default_value = (0, 0, 0, 1)
    bg.inputs[1].default_value = 0.0
    sun = bpy.data.objects["sun"].data
    sun.energy = 6.0
    sun.angle = math.radians(0.53)


def render_family2(reg, root, out):
    from parts import family as F
    # 1. LV-9 on its pad
    bpyutil.reset()
    s = bpy.context.scene
    preview.setup_world(s, sun_el=26.0, sun_az=-50.0)
    preview.ground(s, z=-0.03, hole=150.0)
    top = lv9_assemble(reg, root)
    print(f"[family2] LV-9 top z = {top:.2f} m (vehicle {top - F.VEHICLE9_Z:.2f} m)")
    s.cycles.samples = 128
    preview.camera(s, (0.0, 6.0, 108.0), -30.0, 5.0, 420.0, 50.0, (1000, 1600))
    preview.render(s, out / "family_lv9_on_pad.png")
    preview.camera(s, (0.0, 0.0, 24.0), -30.0, 4.0, 60.0, 35.0, (1600, 1000))
    preview.render(s, out / "family_lv9_base.png")
    preview.camera(s, (0.0, 0.0, F.CREW_ARM_Z - 10.0), -32.0, 6.0, 52.0, 50.0, (1600, 1000))
    preview.render(s, out / "family_lv9_top.png")
    # 2. spacecraft on neutral ground (daylight)
    bpyutil.reset()
    s = bpy.context.scene
    preview.setup_world(s, sun_el=30.0, sun_az=-40.0)
    preview.ground(s, z=0.0)
    z0 = 1.45 + 0.004
    spacecraft_assemble(reg, root, z0)
    s.cycles.samples = 128
    preview.camera(s, (0.0, 0.0, 6.0), 35.0, 10.0, 26.0, 50.0, (1600, 1000))
    preview.render(s, out / "family_spacecraft.png")
    # 3. landed, lunar light
    bpyutil.reset()
    s = bpy.context.scene
    space_world(s, sun_el=11.0, sun_az=-70.0)
    preview.ground(s, z=0.0, albedo=0.13)
    spacecraft_assemble(reg, root, z0)
    s.view_settings.exposure = -0.3
    preview.camera(s, (0.0, 0.0, 5.0), 20.0, 3.0, 24.0, 40.0, (1600, 1000))
    preview.render(s, out / "family_lander_landed.png")


def assemble(reg, root):
    sc = {pid: sidecar(reg, root, pid) for pid in reg}
    for pid in ("pad_apron", "pad_mount", "pad_tower"):
        place(reg, root, pid, (0, 0, 0))
    base = node(sc["pad_mount"], "node_vehicle")
    z = base.copy()
    place(reg, root, "mount_3m7_9", z)
    for n in sc["mount_3m7_9"]["nodes"]:
        if n["name"].startswith("node_engine_"):
            place(reg, root, "engine_booster", z + Vector(n["position"]) - node(sc["engine_booster"], "node_stack_top"))
    z = z + node(sc["mount_3m7_9"], "node_stack_top")
    for _ in range(3):  # stretched LV-1: three 16 m tanks (70.6 m)
        place(reg, root, "tank_3m7_l16", z)
        z = z + node(sc["tank_3m7_l16"], "node_stack_top")
    place(reg, root, "interstage_3m7", z)
    z = z + node(sc["interstage_3m7"], "node_stack_top")
    place(reg, root, "tank_3m7_l6_upper", z)
    place(reg, root, "engine_vacuum", z + node(sc["tank_3m7_l6_upper"], "node_engine_0"))
    z = z + node(sc["tank_3m7_l6_upper"], "node_stack_top")
    place(reg, root, "fairing_3m7", z)
    place(reg, root, "adapter_payload_3m7", z + node(sc["fairing_3m7"], "node_stack_top"))
    top = z.z + sc["fairing_3m7"]["bounding_cylinder"]["z_max"]
    return base.z, top


def render_family(reg, root, out):
    bpyutil.reset()
    s = bpy.context.scene
    preview.setup_world(s, sun_el=24.0, sun_az=-55.0)
    preview.ground(s, z=-0.03, hole=60.0)
    zb, top = assemble(reg, root)
    print(f"[family] vehicle bottom z = {zb:.2f} m, top z = {top:.2f} m, height {top - zb:.2f} m")
    s.cycles.samples = 160
    preview.camera(s, (4.0, 4.0, 48.0), -32.0, 6.0, 205.0, 50.0, (1000, 1600))
    preview.render(s, out / "family_stack_on_pad.png")
    preview.camera(s, (0.0, 0.0, 8.0), -28.0, 4.0, 30.0, 35.0, (1600, 1000))
    preview.render(s, out / "family_base_on_pad.png")
    preview.camera(s, (0.0, 0.0, 65.5), -30.0, 4.0, 26.0, 50.0, (1600, 1000))
    preview.render(s, out / "family_upper_stage.png")
