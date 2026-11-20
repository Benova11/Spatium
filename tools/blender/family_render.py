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


def place(reg, root, pid, loc):
    objs, _ = preview.import_part(reg[pid], root)
    for o in objs:
        if o.parent is None:
            o.location += Vector(loc)
    return objs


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
    for _ in range(2):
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
    preview.camera(s, (4.0, 4.0, 40.0), -32.0, 6.0, 175.0, 50.0, (1000, 1600))
    preview.render(s, out / "family_stack_on_pad.png")
    preview.camera(s, (0.0, 0.0, 8.0), -28.0, 4.0, 30.0, 35.0, (1600, 1000))
    preview.render(s, out / "family_base_on_pad.png")
    preview.camera(s, (0.0, 0.0, 47.0), -30.0, 4.0, 26.0, 50.0, (1600, 1000))
    preview.render(s, out / "family_upper_stage.png")
