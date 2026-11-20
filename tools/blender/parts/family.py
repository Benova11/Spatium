"""Batch-1 family dimensions (3.7 m class). One home for every shared number so parts stack flush."""
import math

R = 3.7 / 2                    # outer mould line radius of the whole family
R_25 = 2.5 / 2
WALL = 0.05                    # flange / skirt wall thickness
SKIRT = 1.40                   # tank-section skirt height (dome rim station from each end)
DOME_H = 1.27                  # ellipsoidal dome height (~0.7 R)
RACEWAY_THETA = math.pi / 2    # raceway on the +Y (umbilical) side

# segments per LOD for the 3.7 m skins
SEG = (96, 48, 24)
FIL = (2, 1, 0)                # fillet segments per LOD

# first stage aft section
MOUNT_H = 2.6                  # aft skirt height
ENGINE_PLANE = 1.60            # engine gimbal interface plane inside the skirt
HEATSHIELD_Z = 0.36            # aft heat-shield blanket plane
ENGINE_RING_R = 1.28           # radius of the eight outer engines
N_RING = 8

# booster engine
BOOSTER_EXIT_R = 0.46
BOOSTER_LEN = 2.80
BOOSTER_THROAT_Z = -1.00

# upper stage
UPPER_L = 6.0
THRUST_CONE_DEPTH = 0.60       # node_engine_0 sits this far below the upper tank's bottom plane
VAC_EXIT_R = 1.30
VAC_LEN = 4.20

INTERSTAGE_H = 5.0
FAIRING_H = 9.0
FAIRING_BASE_H = 0.30
ADAPTER_H = 1.2

# pad
PAD_TABLE_TOP = 6.5            # top of the launch table above the apron
CLAMP_H = 0.55                 # hold-down clamp seat height above the table: vehicle bottom plane
VEHICLE_Z = PAD_TABLE_TOP + CLAMP_H
FLAME_HOLE_R = 2.6            # 5.2 m opening vs 3.5 m nine-engine cluster envelope
TOWER_Y = 12.5                 # tower centre on the +Y (umbilical) side
TOWER_W = 9.0
TOWER_H = 70.0


def booster_profile_r(zl):
    """Bell radius of the booster engine at local z (<= throat)."""
    t = min(1.0, max(0.0, (BOOSTER_THROAT_Z - zl) / (BOOSTER_LEN + BOOSTER_THROAT_Z)))
    rt = 0.122
    return rt + (BOOSTER_EXIT_R - rt) * (1 - (1 - t) ** 1.7)
