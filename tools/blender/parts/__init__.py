"""Part registry. A part is a PartSpec: geometry per LOD, a per-texel surface program and metadata.

To add a part: write a module here with `build(lod) -> Geo` and `surface(s)`, register a PartSpec in it, and
import the module in `_MODULES` below. `tools/blender/build_parts.sh <id>` then generates, bakes, exports,
validates and renders it.
"""
from dataclasses import dataclass, field
from typing import Callable
import importlib


@dataclass
class Geo:
    root: object                                   # geom.Mesh for <id>_LOD<k>
    children: list = field(default_factory=list)   # (name, geom.Mesh, pivot xyz[, parent child]) -> <name>_LOD<k>
    nodes: list = field(default_factory=list)      # dicts: name, pos, axis_z, kind, [diameter]
    markers: list = field(default_factory=list)    # dicts: name, pos, axis_z, [exhaust]
    mechanism: dict = None                         # moving-part data for the game (pivots, axes, states)


@dataclass
class PartSpec:
    id: str
    category: str            # tank | engine | structure | adapter | facility | interior
    budget_class: str        # key into standards.BUDGETS
    out_dir: str             # "Parts" | "Facilities"
    tex: int                 # texture size (px, square)
    build: Callable          # lod -> Geo
    surface: Callable        # Surf -> None
    tags: list
    slots: list = field(default_factory=lambda: ["main"])
    emissive: bool = False
    description: str = ""
    shell: dict = field(default_factory=dict)       # material -> (thickness m, density kg/m3) for the mass estimate
    mass_override: dict = None                      # {"value_kg":..., "method":...}
    extra_mass: list = field(default_factory=list)  # [(kg, (x, y, z), reason)]
    seed: int = 7
    normal_gain: float = 2.5     # relief exaggeration: true-scale welds/rivets are sub-texel
    preview: dict = field(default_factory=dict)
    stack_role: str = "stack"   # stack | engine | radial | facility | interior (pivot rule recorded in the sidecar)


REGISTRY = {}
_MODULES = ("tanks", "engines", "structures", "facility", "lv9", "spacecraft", "facility9", "cockpit", "site")


def register(spec):
    REGISTRY[spec.id] = spec
    return spec


def load_all():
    for m in _MODULES:
        importlib.import_module(f"parts.{m}")
    return REGISTRY
