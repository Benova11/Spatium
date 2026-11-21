#!/usr/bin/env python3
"""Forks HDRP's Lit shader into Spatium/Terrain/Regolith (Sprint 4 T7).

The fork is HDRP's Lit.shader and LitData.hlsl with three changes: the shader's name and extra properties, every pass including
our RegolithData.hlsl instead of HDRP's LitData.hlsl, and a call to RegolithSurface() (Art/Shaders/Regolith/RegolithSurface.hlsl)
once HDRP's own surface data exist, in the passes that light the surface. Everything else (lighting, shadows, GBuffer, motion
vectors) is HDRP's own. LitProperties.hlsl is forked too, the regolith's floats inside HDRP's UnityPerMaterial buffer, so the
shader stays SRP-batcher compatible. Re-run after an HDRP upgrade:  python3 -I tools/art/fork-regolith-shader.py

The HDRP it forks is the one Packages/packages-lock.json installs (its version matched against each cached copy's
package.json, never the cache folder that sorts last). The generated files' header names that version and this script's;
GeneratedShaderGuardTests compares it with the lock file, so an HDRP update fails the gauntlet until the shader is regenerated.
"""
import glob
import json
import os
import sys

GENERATOR_VERSION = 2
PACKAGE = "com.unity.render-pipelines.high-definition"

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
with open(os.path.join(ROOT, "Packages/packages-lock.json")) as f:
    HDRP_VERSION = json.load(f)["dependencies"][PACKAGE]["version"]
HDRP = []
for folder in glob.glob(os.path.join(ROOT, "Library/PackageCache/" + PACKAGE + "@*")):
    with open(os.path.join(folder, "package.json")) as f:
        if json.load(f).get("version") == HDRP_VERSION:
            HDRP.append(folder)
if len(HDRP) != 1:
    sys.exit(f"fork-regolith-shader: expected one cached {PACKAGE} {HDRP_VERSION} in Library/PackageCache, found {len(HDRP)} "
             "(open or import the project once).")
LIT = os.path.join(HDRP[0], "Runtime/Material/Lit")
HDRP_PROPS = '#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitProperties.hlsl"'
OUR_PROPS = '#include "Assets/_Project/Art/Shaders/Regolith/RegolithProperties.hlsl"'
CBUFFER_FIELDS = """    // Spatium regolith (RegolithSurface.hlsl): inside UnityPerMaterial, so the shader stays SRP-batcher compatible.
    float _AlbedoScale;
    float _AlbedoContrast;
    float _LunarWeight;
    float _OppositionAmplitude;
    float _OppositionWidth;
    float _CraterDensity;
    float _CraterDepth;
    float _UndulationSlope;
    float _GrainSlope;
    float _ShadowFill;
    float _HorizonSoftness;
    float _RegolithSmoothness;
"""
OUT = os.path.join(ROOT, "Assets/_Project/Art/Shaders/Regolith")
HDRP_DATA = '#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitData.hlsl"'
OUR_DATA = '#include "Assets/_Project/Art/Shaders/Regolith/RegolithData.hlsl"'

PROPERTIES = """        // Spatium regolith (RegolithSurface.hlsl): the map, the photometry and the procedural detail.
        [NoScaleOffset] _MoonAlbedo("Albedo map (equirect, UV1)", 2D) = "grey" {}
        _AlbedoContrast("Albedo contrast (power on the map)", Float) = 1
        _AlbedoScale("Albedo scale (map to normal albedo)", Float) = 0.5
        _LunarWeight("Lunar-Lambert weight", Range(0, 1)) = 1
        _OppositionAmplitude("Opposition surge B0", Float) = 0.4
        _OppositionWidth("Opposition surge width h", Float) = 0.07
        _CraterDensity("Crater density", Range(0, 1)) = 0.32
        _CraterDepth("Crater depth / diameter", Float) = 0.12
        _UndulationSlope("Undulation slope", Float) = 0.05
        _GrainSlope("Grain slope", Float) = 0.12
        _ShadowFill("Shadow fill (n.L in shadow, of the flat ground's)", Range(0, 1)) = 0.08
        _HorizonSoftness("Horizon softness (sine; the Sun's half-width and more)", Float) = 0.006
        _RegolithSmoothness("Smoothness", Range(0, 1)) = 0.08

"""

HOOK_AFTER = """    // Use bent normal to sample GI if available"""
HOOK = """    // Spatium: the regolith's own albedo, normal and photometry (RegolithSurface.hlsl), where the surface is lit.
#if (SHADERPASS == SHADERPASS_GBUFFER) || (SHADERPASS == SHADERPASS_FORWARD) || (SHADERPASS == SHADERPASS_LIGHT_TRANSPORT)
    RegolithSurface(input, V, surfaceData);
#endif
    // Spatium: terrain skirts (vertex colour b) cast no shadow.
#if (SHADERPASS == SHADERPASS_SHADOWS)
    clip(0.001 - input.color.b);
#endif

"""


def main():
    with open(os.path.join(LIT, "Lit.shader")) as f:
        shader = f.read()
    shader = shader.replace('Shader "HDRP/Lit"', 'Shader "Spatium/Terrain/Regolith"', 1)
    shader = shader.replace("    Properties\n    {\n", "    Properties\n    {\n" + PROPERTIES, 1)
    count = shader.count(HDRP_DATA)
    shader = shader.replace(HDRP_DATA, OUR_DATA)
    shader = shader.replace('    CustomEditor "Rendering.HighDefinition.LitGUI"\n', "")
    # The shadow pass interpolates the vertex colour, which flags the skirts (HDRP's depth pass passes it only for displacement).
    shadow = "            #define SHADERPASS SHADERPASS_SHADOWS\n"
    if shader.count(shadow) != 1:
        sys.exit("Lit.shader changed: the shadow pass define is not found once; update the script.")
    shader = shader.replace(shadow, shadow + "            #define ATTRIBUTES_NEED_COLOR\n            #define VARYINGS_NEED_COLOR\n")
    if count == 0 or PROPERTIES not in shader:
        sys.exit("Lit.shader changed: the LitData includes or the Properties block were not found; update the script.")
    props = shader.count(HDRP_PROPS)
    if props != 1:
        sys.exit("Lit.shader changed: the LitProperties include is not found once; update the script.")
    shader = shader.replace(HDRP_PROPS, OUR_PROPS)
    header = (f"// GENERATED by tools/art/fork-regolith-shader.py (generator {GENERATOR_VERSION}) from {PACKAGE} {HDRP_VERSION}. "
              "Do not edit: change RegolithSurface.hlsl or the script.\n")
    with open(os.path.join(OUT, "Regolith.shader"), "w") as f:
        f.write(header + shader)

    with open(os.path.join(LIT, "LitData.hlsl")) as f:
        data = f.read()
    if HOOK_AFTER not in data:
        sys.exit("LitData.hlsl changed: the hook point is gone; update the script.")
    data = data.replace(HOOK_AFTER, HOOK + HOOK_AFTER, 1)
    # HDRP zeroes UV1 unless one of its own maps uses it; the regolith's albedo map always does.
    uv1 = "    input.texCoord1 = (_UVMappingMask.y + _UVDetailsMappingMask.y + _UVMappingMaskEmissive.y) > 0 ? input.texCoord1 : 0;"
    if uv1 not in data:
        sys.exit("LitData.hlsl changed: the UV1 zeroing line is gone; update the script.")
    data = data.replace(uv1, "    // Spatium: UV1 is the regolith's map coordinate (RegolithSurface.hlsl) — kept.", 1)
    data = data.replace("void GetSurfaceAndBuiltinData(",
                        '#include "Assets/_Project/Art/Shaders/Regolith/RegolithSurface.hlsl"\n\nvoid GetSurfaceAndBuiltinData(', 1)
    with open(os.path.join(OUT, "RegolithData.hlsl"), "w") as f:
        f.write(header + data)
    with open(os.path.join(LIT, "LitProperties.hlsl")) as f:
        properties = f.read()
    if properties.count("CBUFFER_END") != 1:
        sys.exit("LitProperties.hlsl changed: UnityPerMaterial's end is not found once; update the script.")
    properties = properties.replace("CBUFFER_END", CBUFFER_FIELDS + "CBUFFER_END", 1)
    with open(os.path.join(OUT, "RegolithProperties.hlsl"), "w") as f:
        f.write(header + properties)
    print(f"fork-regolith-shader: {count} passes now include RegolithData.hlsl; HDRP {HDRP_VERSION}")


main()
