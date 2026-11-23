#!/usr/bin/env python3
"""Forks HDRP's Lit shader into Spatium's own lit surfaces (Sprint 5 T7): Spatium/Water/Ocean and Spatium/FX/Canopy.

The same method as tools/art/fork-regolith-shader.py (which stays as it is for the regolith): HDRP's Lit.shader, LitData.hlsl and
LitProperties.hlsl with these changes only —
  * the shader's name and extra properties; our floats inside HDRP's UnityPerMaterial buffer (SRP-batcher compatible);
  * every pass includes our <Name>Data.hlsl instead of LitData.hlsl, which calls <Name>Surface(input, V, surfaceData, alpha) once
    HDRP's own surface data exist (in the passes that light the surface) and, if the fork has one, <Name>Builtin(...) after the
    built-in data (emission added there);
  * the vertex stage's ApplyVertexModification (HDRP's LitDataMeshModification.hlsl) is replaced by the fork's own
    <Name>Vertex.hlsl: the ocean's Gerstner swell and the Earth's curvature, the canopy's inflation and breathing.
Lighting, shadows, GBuffer, motion vectors and fog are HDRP's own. Re-run after an HDRP upgrade:
    python3 -I tools/art/fork-lit-shader.py
The HDRP it forks is the one Packages/packages-lock.json installs (matched against each cached copy's package.json); set
SPATIUM_HDRP_CACHE to a Library/PackageCache folder to fork from another checkout's cache (same version only). The generated files'
first line names the HDRP version; GeneratedShaderGuardTests compares it with the lock file.
"""
import glob
import json
import os
import sys

GENERATOR_VERSION = 1
PACKAGE = "com.unity.render-pipelines.high-definition"
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

FORKS = [
    {
        "name": "Ocean",
        "shader": "Spatium/Water/Ocean",
        "folder": "Assets/_Project/Art/Shaders/Ocean",
        "builtin": False,
        "properties": """        // Spatium ocean (OceanSurface.hlsl, OceanVertex.hlsl): the waves are globals (OceanWaves.hlsl); these are the look.
        [NoScaleOffset] _OceanLandMap("Land/sea from the planet's day map (equirect)", 2D) = "black" {}
        _OceanOpacity("Opacity (fade in with descent)", Range(0, 1)) = 1
        _OceanDeepColor("Deep water albedo", Color) = (0.010, 0.030, 0.045, 1)
        _OceanShallowColor("Crest scatter albedo", Color) = (0.020, 0.075, 0.075, 1)
        _OceanFoamColor("Foam albedo", Color) = (0.80, 0.82, 0.82, 1)
        _OceanFoamThreshold("Whitecap threshold (Jacobian)", Float) = 0.45
        _OceanFoamAmount("Whitecap amount", Range(0, 1)) = 0.6
        _OceanSmoothness("Smoothness (resolved waves)", Range(0, 1)) = 0.96
        _OceanDetailSlope("Capillary detail slope", Float) = 0.06
        _OceanRadius("Sea level radius (m)", Float) = 6371000
        _OceanMeshRadius("Mesh radius (m)", Float) = 400000
        _OceanArcPerRadius("Grid spacing per metre of radius (2 pi / segments)", Float) = 0.049
        _OceanInnerSpacing("Innermost grid spacing (m)", Float) = 0.35
        [NoScaleOffset] _OceanDetail("Short waves (LEAN: slope, slope², patches), generated", 2D) = "black" {}
        _OceanDetailTiles("Short-wave tiles, m (near, fine, patches)", Vector) = (8, 2, 64, 0)
        _OceanDetailRms("Short-wave RMS slope (near, fine)", Vector) = (0.12, 0.08, 0, 0)
        _OceanDetailDrift("Short-wave drift, m/s (near, fine)", Vector) = (0.9, 0.45, 0, 0)
        _OceanWhitecaps("Whitecaps: coverage threshold, softness, streak amount", Vector) = (0.8, 0.08, 0.25, 0)
        _OceanScatter("Upwelling: strength looking down, along, crest boost", Vector) = (1.0, 0.45, 1.0, 0)

""",
        "cbuffer": """    // Spatium ocean: inside UnityPerMaterial, so the shader stays SRP-batcher compatible.
    float _OceanOpacity;
    float4 _OceanDeepColor;
    float4 _OceanShallowColor;
    float4 _OceanFoamColor;
    float _OceanFoamThreshold;
    float _OceanFoamAmount;
    float _OceanSmoothness;
    float _OceanDetailSlope;
    float _OceanRadius;
    float _OceanMeshRadius;
    float _OceanArcPerRadius;
    float _OceanInnerSpacing;
    float4 _OceanDetailTiles;
    float4 _OceanDetailRms;
    float4 _OceanDetailDrift;
    float4 _OceanWhitecaps;
    float4 _OceanScatter;
    float4x4 _OceanBodyFromScene;   // scene direction -> body-fixed (the land map's frame); set by the view every frame
""",
    },
    {
        "name": "Canopy",
        "shader": "Spatium/FX/Canopy",
        "folder": "Assets/_Project/Art/Shaders/Canopy",
        "builtin": True,
        "properties": """        // Spatium canopy (CanopySurface.hlsl, CanopyVertex.hlsl): fabric panels, inflation, breathing, transmission.
        _CanopyInflation("Inflation (0 streamer, 1 full)", Range(0, 1)) = 1
        _CanopyReef("Reef (mouth held to this fraction of full)", Range(0, 1)) = 1
        _CanopyTorn("Torn (0 whole, 1 torn)", Range(0, 1)) = 0
        _CanopyBreath("Breathing amplitude", Float) = 0.035
        _CanopyBreathRate("Breathing rate (Hz)", Float) = 0.45
        _CanopyGores("Gores", Float) = 32
        _CanopyColorA("Panel colour A (orange)", Color) = (0.80, 0.25, 0.05, 1)
        _CanopyColorB("Panel colour B (white)", Color) = (0.85, 0.84, 0.80, 1)
        _CanopyTransmission("Transmission (fraction of sunlight through the cloth)", Range(0, 1)) = 0.22
        _CanopyWeave("Weave slope", Float) = 0.08
        _CanopyPhase("Phase (per canopy)", Float) = 0
        _CanopySkirtY("Skirt height above the confluence (m)", Float) = 30
        _CanopyApexY("Apex height above the confluence (m)", Float) = 40
        _CanopySunlight("Sunlight on the cloth (rgb lux)", Vector) = (100000, 100000, 100000, 0)

""",
        "cbuffer": """    // Spatium canopy: inside UnityPerMaterial, so the shader stays SRP-batcher compatible.
    float _CanopyInflation;
    float _CanopyReef;
    float _CanopyTorn;
    float _CanopyBreath;
    float _CanopyBreathRate;
    float _CanopyGores;
    float4 _CanopyColorA;
    float4 _CanopyColorB;
    float _CanopyTransmission;
    float _CanopyWeave;
    float _CanopyPhase;
    float _CanopySkirtY;
    float _CanopyApexY;
    float4 _CanopySunlight;
""",
    },
]

FORKS.append({
    "name": "Ground",
    "shader": "Spatium/Terrain/Ground",
    "folder": "Assets/_Project/Art/Shaders/Ground",
    "builtin": False,
    "properties": """        // Spatium launch-site ground (GroundSurface.hlsl, GroundVertex.hlsl): a coastal patch around the pad, in the site frame
        // (x east, y up from sea level, z north); its far ring turns into the sky planet's own ground colour (PlanetGroundAlbedo.hlsl).
        [NoScaleOffset] _GroundSiteMap("Site map: road and crawlerway distances, scrub, clearings (generated)", 2D) = "black" {}
        _GroundMapExtent("Site map half-extent (m)", Float) = 6000
        _GroundPlanetRadius("Planet radius (m)", Float) = 6378100
        _GroundApron("Apron: half size, trench half-width, trench depth (m), apron altitude (m)", Vector) = (150, 9, 12, 0)
        _GroundPadBlend("Pad blend: start, end beyond the apron (m)", Vector) = (15, 600, 0, 0)
        _GroundFar("Far: site distance where the planet's colour starts, ends (m)", Vector) = (5000, 18000, 0, 0)
        _GroundSand("Dry sand albedo", Color) = (0.50, 0.46, 0.37, 1)
        _GroundDune("Dune grass albedo", Color) = (0.24, 0.23, 0.13, 1)
        _GroundScrub("Scrub albedo", Color) = (0.055, 0.075, 0.033, 1)
        _GroundGrass("Mown grass albedo", Color) = (0.085, 0.12, 0.045, 1)
        _GroundRoad("Asphalt albedo", Color) = (0.075, 0.075, 0.072, 1)
        _GroundRock("Crawlerway river rock albedo", Color) = (0.34, 0.31, 0.26, 1)
        _GroundBurn("Scorched ground albedo", Color) = (0.045, 0.040, 0.035, 1)
        _GroundSea("Shallow sea albedo", Color) = (0.03, 0.08, 0.09, 1)

""",
    "cbuffer": """    // Spatium ground: inside UnityPerMaterial, so the shader stays SRP-batcher compatible.
    float _GroundMapExtent;
    float _GroundPlanetRadius;
    float4 _GroundApron;
    float4 _GroundPadBlend;
    float4 _GroundFar;
    float4 _GroundSand;
    float4 _GroundDune;
    float4 _GroundScrub;
    float4 _GroundGrass;
    float4 _GroundRoad;
    float4 _GroundRock;
    float4 _GroundBurn;
    float4 _GroundSea;
""",
})

HDRP_PROPS = '#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitProperties.hlsl"'
HDRP_DATA = '#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitData.hlsl"'
HDRP_MESH = '    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitDataMeshModification.hlsl"'
HOOK_AFTER = """    // Use bent normal to sample GI if available"""
BUILTIN_CALL = "    GetBuiltinData(input, V, posInput, surfaceData, alpha, bentNormalWS, depthOffset, layerTexCoord.base, builtinData);\n"
UV1 = "    input.texCoord1 = (_UVMappingMask.y + _UVDetailsMappingMask.y + _UVMappingMaskEmissive.y) > 0 ? input.texCoord1 : 0;"


def hdrp_folder(version):
    roots = [os.environ["SPATIUM_HDRP_CACHE"]] if os.environ.get("SPATIUM_HDRP_CACHE") else [os.path.join(ROOT, "Library/PackageCache")]
    found = []
    for root in roots:
        for folder in glob.glob(os.path.join(root, PACKAGE + "@*")):
            with open(os.path.join(folder, "package.json")) as f:
                if json.load(f).get("version") == version:
                    found.append(folder)
    if len(found) != 1:
        sys.exit(f"fork-lit-shader: expected one cached {PACKAGE} {version}, found {len(found)} (import the project once, or set SPATIUM_HDRP_CACHE).")
    return found[0]


def fork(spec, lit, version):
    name, folder = spec["name"], spec["folder"]
    out = os.path.join(ROOT, folder)
    os.makedirs(out, exist_ok=True)
    header = (f"// GENERATED by tools/art/fork-lit-shader.py (generator {GENERATOR_VERSION}) from {PACKAGE} {version}. "
              f"Do not edit: change {name}Surface.hlsl / {name}Vertex.hlsl or the script.\n")
    our_data = f'#include "{folder}/{name}Data.hlsl"'
    our_props = f'#include "{folder}/{name}Properties.hlsl"'

    with open(os.path.join(lit, "Lit.shader")) as f:
        shader = f.read()
    shader = shader.replace('Shader "HDRP/Lit"', f'Shader "{spec["shader"]}"', 1)
    shader = shader.replace("    Properties\n    {\n", "    Properties\n    {\n" + spec["properties"], 1)
    if spec["properties"] not in shader:
        sys.exit("Lit.shader changed: the Properties block was not found; update the script.")
    count = shader.count(HDRP_DATA)
    if count == 0 or shader.count(HDRP_PROPS) != 1:
        sys.exit("Lit.shader changed: the LitData / LitProperties includes were not found; update the script.")
    shader = shader.replace(HDRP_DATA, our_data).replace(HDRP_PROPS, our_props)
    shader = shader.replace('    CustomEditor "Rendering.HighDefinition.LitGUI"\n', "")
    with open(os.path.join(out, f"{name}.shader"), "w") as f:
        f.write(header + shader)

    with open(os.path.join(lit, "LitData.hlsl")) as f:
        data = f.read()
    for needle, what in ((HOOK_AFTER, "the surface hook point"), (HDRP_MESH, "the mesh-modification include"), (UV1, "the UV1 zeroing line")):
        if data.count(needle) != 1:
            sys.exit(f"LitData.hlsl changed: {what} is not found once; update the script.")
    hook = (f"    // Spatium: the {name.lower()}'s own surface ({name}Surface.hlsl), where the surface is lit.\n"
            "#if (SHADERPASS == SHADERPASS_GBUFFER) || (SHADERPASS == SHADERPASS_FORWARD) || (SHADERPASS == SHADERPASS_LIGHT_TRANSPORT)\n"
            f"    {name}Surface(input, V, surfaceData, alpha);\n"
            "#endif\n\n")
    data = data.replace(HOOK_AFTER, hook + HOOK_AFTER, 1)
    if spec["builtin"]:
        if data.count(BUILTIN_CALL) != 1:
            sys.exit("LitData.hlsl changed: the GetBuiltinData call is not found once; update the script.")
        data = data.replace(BUILTIN_CALL, BUILTIN_CALL + (
            "#if (SHADERPASS == SHADERPASS_GBUFFER) || (SHADERPASS == SHADERPASS_FORWARD)\n"
            f"    {name}Builtin(input, V, surfaceData, builtinData);\n"
            "#endif\n"), 1)
    data = data.replace(HDRP_MESH, f'    #include "{folder}/{name}Vertex.hlsl"', 1)
    data = data.replace(UV1, f"    // Spatium: UV1 is the {name.lower()}'s own coordinate — kept.", 1)
    data = data.replace("void GetSurfaceAndBuiltinData(", f'#include "{folder}/{name}Surface.hlsl"\n\nvoid GetSurfaceAndBuiltinData(', 1)
    with open(os.path.join(out, f"{name}Data.hlsl"), "w") as f:
        f.write(header + data)

    with open(os.path.join(lit, "LitProperties.hlsl")) as f:
        properties = f.read()
    if properties.count("CBUFFER_END") != 1:
        sys.exit("LitProperties.hlsl changed: UnityPerMaterial's end is not found once; update the script.")
    properties = properties.replace("CBUFFER_END", spec["cbuffer"] + "CBUFFER_END", 1)
    with open(os.path.join(out, f"{name}Properties.hlsl"), "w") as f:
        f.write(header + properties)
    print(f"fork-lit-shader: {spec['shader']}: {count} passes include {name}Data.hlsl; HDRP {version}")


def main():
    with open(os.path.join(ROOT, "Packages/packages-lock.json")) as f:
        version = json.load(f)["dependencies"][PACKAGE]["version"]
    lit = os.path.join(hdrp_folder(version), "Runtime/Material/Lit")
    for spec in FORKS:
        fork(spec, lit, version)


main()
