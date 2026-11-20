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
TOWER_H = 85.0                 # roof; LV-1 (70.6 m, three 16 m tanks) nose is at 77.7 m
ARM_UPPER_Z = 65.0             # upper-stage umbilical arm (upper tank at 62.65-68.65 m)
ARM_LOWER_Z = 35.0             # first-stage umbilical arm


def booster_profile_r(zl):
    """Bell radius of the booster engine at local z (<= throat)."""
    t = min(1.0, max(0.0, (BOOSTER_THROAT_Z - zl) / (BOOSTER_LEN + BOOSTER_THROAT_Z)))
    rt = 0.122
    return rt + (BOOSTER_EXIT_R - rt) * (1 - (1 - t) ** 1.7)


# ================================================================ batch 2: LV-9 (9.0 m family) and the lunar stack
R9 = 9.0 / 2
WALL9 = 0.08
TANK9_L = 8.0
SKIRT9 = 2.2                   # tank-section skirt height (dome rim from each end)
DOME9_H = 2.0
MOUNT9_H = 4.5
ENGINE9_PLANE = 2.4            # engine gimbal plane inside the 9 m aft skirt
HEATSHIELD9_Z = 0.55
HEAVY_LEN = 3.1
HEAVY_EXIT_R = 0.65
RING9 = ((4, 0.95, math.pi / 4), (12, 2.55, math.pi / 12), (18, 3.84, 0.0))  # (count, radius, phase): 4+12+18
S2_ENGINE_NODES = (0, 1, 2, 3, 4, 8, 12)   # inner 4 + every 4th of the 12-ring (3-fold): the S2 pattern of 7
INTERSTAGE9_H = 7.0
ADAPTER9_H = 7.0
FAIRING_L_H = 9.5
FAIRING_L_R = 5.2 / 2
DECOUPLER_H = 1.0

# lunar spacecraft
LANDER_H = 4.9
LANDER_FLATS = 4.2
LANDER_RC = LANDER_FLATS / 2 / math.cos(math.pi / 8)   # corner radius (4.55 m across corners)
LANDER_WELL = 1.0
LANDER_ENGINE_Z = 0.95          # lander node_engine_0 (engine hangs into decoupler_3m7)
LEG_HINGE_Z = 1.93              # leg upper hinge height on the lander corners
LEG_CHAMFER = 0.45              # the four leg corners of the octagon are chamfered (cut 0.45 m along each edge)
LEG_HINGE_R = 2.23              # leg hinge axis radius: the stowed strut nests in the chamfer within r 2.5 m
WING_NODE_Z = 1.70              # service_3m7 wing hard-points (the stowed stack folds down to z 0.09)
HGA_FOLD_X = 0.55               # antenna_hga boom fold hinge, outboard of the host contact point
LEG_LEN = 4.5
LEG_PAD_R = 5.5
SERVICE_H = 3.4
SERVICE_ENGINE_Z = 0.90         # service node_engine_0 (engine recessed into the lander's well)
LANDER_ENGINE_LEN = 1.9
LANDER_ENGINE_EXIT_R = 0.55
CAPSULE_H = 2.4
SHIELD_TOP = 0.06               # heat shield: rim plane z = 0 (node_stack_bottom), top z = 0.06, dish to -0.24

# LV-9 pad (pad frame as batch 1)
PAD9_TABLE_TOP = 18.0
PAD9_CLAMP_H = 1.0
VEHICLE9_Z = PAD9_TABLE_TOP + PAD9_CLAMP_H
FLAME9_HOLE_R = 6.2
TOWER9_Y = 22.0
TOWER9_W = 14.0
LUG9_R = 4.95                   # hold-down lug outer radius on mount_9m_34


def lv9_stack_heights():
    """Interface heights above the vehicle bottom plane (one home for the family render and the tower arm)."""
    z = {"mount1": 0.0}
    z["tanks1"] = MOUNT9_H
    z["interstage"] = z["tanks1"] + 11 * TANK9_L
    z["mount2"] = z["interstage"] + INTERSTAGE9_H
    z["tanks2"] = z["mount2"] + MOUNT9_H
    z["adapter9"] = z["tanks2"] + 3 * TANK9_L
    z["s3_upper"] = z["adapter9"] + ADAPTER9_H
    z["s3_l16"] = z["s3_upper"] + UPPER_L
    z["payload_adapter"] = z["s3_l16"] + 16.0
    z["decoupler"] = z["payload_adapter"] + ADAPTER_H
    z["lander"] = z["decoupler"] + DECOUPLER_H
    z["service"] = z["lander"] + LANDER_H
    z["shield"] = z["service"] + SERVICE_H
    z["capsule"] = z["shield"] + SHIELD_TOP
    z["top"] = z["capsule"] + CAPSULE_H
    return z


CREW_ARM_Z = VEHICLE9_Z + lv9_stack_heights()["capsule"] + 0.9   # hatch sill height above the apron
TOWER9_H = math.ceil((CREW_ARM_Z + 8.0) / 6.0) * 6.0
