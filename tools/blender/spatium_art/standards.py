"""Binding conventions shared by the generator and the validator.

One home per number: the standard size table, triangle budgets and texture rules live here and nowhere else.
The style bible (art-source/style/README.md) quotes this table; if they ever disagree, this file wins and the
validator enforces it.
"""
from pathlib import Path

REPO = Path(__file__).resolve().parents[3]
ASSETS_ART = REPO / "Assets" / "_Project" / "Art"
REVIEW_DIR = REPO / "art-source" / "review" / "parts" / "2026-11-20"
REVIEW_DIR_BATCH2 = REPO / "art-source" / "review" / "parts" / "2026-11-21-batch2"
REVIEW_DIR_INTERIORS = REPO / "art-source" / "review" / "parts" / "2026-11-22-cockpit"
BLENDER = "/Applications/Blender.app/Contents/MacOS/Blender"

# Standard stack diameters (metres). Every node_stack_* must sit on one of these, measured on the geometry.
STACK_DIAMETERS = (1.25, 2.5, 3.7, 5.2, 9.0)
DIAMETER_TOLERANCE = 0.002  # metres, on the radius measured at the node plane

# Triangle budgets per LOD (spec section 4.3). LOD3 is not produced for batch 1.
BUDGETS = {
    "engine": (40000, 14000, 4000),
    "tank": (8000, 3000, 800),
    "structure": (8000, 3000, 800),
    "adapter": (8000, 3000, 800),
    "facility": (80000, 25000, 6000),
    "small": (4000, 1200, 300),
    "capsule": (60000, 20000, 6000),   # hero spacecraft (capsule, service stage, lander stage)
    "gear": (20000, 7000, 2000),       # landing gear / mechanisms
}
LOD_COUNT = 3

# Texture rules.
TEXTURE_SIZES = (2048, 4096)
MAX_MATERIAL_SLOTS = 2
MAP_SUFFIXES = ("BaseColor", "Normal", "MaskMap")  # plus Emissive where a part declares it
NORMAL_CONVENTION = "OpenGL (+Y green up), tangent space, MikkTSpace on the exported triangulation"

# FBX export axis settings (spec 4.1). Blender (x, y, z) arrives in Unity as (-x, z, -y).
FBX_AXIS_FORWARD = "-Z"
FBX_AXIS_UP = "Y"

# Node naming.
NODE_PREFIXES = ("node_stack_", "node_radial_", "node_engine_", "node_vehicle", "node_dock", "node_attach")
MARKER_PREFIXES = ("fx_thrust_", "fx_rcs_", "fx_vent_", "com_hint")

SIDECAR_KEYS = ("id", "category", "budget_class", "units", "frame", "bounding_cylinder", "lods", "material_slots",
                "textures", "texel_density_px_per_m", "nodes", "markers", "objects", "mass", "generator")
