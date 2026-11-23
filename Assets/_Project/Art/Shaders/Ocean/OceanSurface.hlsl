// Spatium — the ocean surface (Sprint 5 T7). Called from OceanData.hlsl (our fork of HDRP's LitData.hlsl) once HDRP's own surface data
// exist, in the passes that light the surface: it replaces the normal, albedo, smoothness and alpha. HDRP lights it (the Sun with its
// atmospheric attenuation and shadows, the sky's reflection, the companion's light at night) and fogs it with the physically based
// sky's own aerial perspective, so it meets the sky planet's horizon in the same air.
//
//  * The normal: the Gerstner sum's analytic slopes (OceanWaves.hlsl), each wave faded below the pixel footprint, plus capillaries.
//  * What the footprint filters away becomes roughness (its slope variance: α² = α₀² + 2σ²) — the glitter path widens with distance
//    the way a real sea's does, instead of aliasing.
//  * Whitecaps where the crests fold (Jacobian below the threshold); a slightly brighter scatter albedo near the crests.
//  * Land: the sky planet's own day map decides where the sea is (the same heuristic as PlanetSky.shader), so the near sea ends at
//    the coast the far view draws; over land it is transparent and the sky planet's ground shows.
//  * Opacity: the view's fade-in with descent, and the rim.
#ifndef SPATIUM_OCEAN_SURFACE
#define SPATIUM_OCEAN_SURFACE

#include "Assets/_Project/Art/Shaders/Ocean/OceanWaves.hlsl"

TEXTURE2D(_OceanLandMap);
SAMPLER(sampler_OceanLandMap);

// Global (set by the sky adapter every frame): the centre of the sky's planet, scene position (m).
float4 _SpatiumPlanetCentre;

float OceanWaterFraction(float3 positionScene)
{
    float3 bodyN = mul((float3x3)_OceanBodyFromScene, normalize(positionScene - _SpatiumPlanetCentre.xyz));
    float2 uv = float2(atan2(bodyN.z, bodyN.x) * (0.5 * INV_PI) + 0.5, asin(clamp(bodyN.y, -1.0, 1.0)) * INV_PI + 0.5);
    float3 albedo = SAMPLE_TEXTURE2D_LOD(_OceanLandMap, sampler_OceanLandMap, uv, 0).rgb;
    float lum = dot(albedo, float3(0.3, 0.5, 0.2));
    return saturate((albedo.b - max(albedo.r, albedo.g)) * 12.0 + 0.2) * saturate(1.0 - lum * 4.0);
}

void OceanSurface(FragInputs input, float3 V, inout SurfaceData surfaceData, inout float alpha)
{
    float3 positionScene = GetAbsolutePositionWS(input.positionRWS);
    float3 east = _SpatiumOceanFrame0.xyz;
    float3 north = _SpatiumOceanFrame1.xyz;
    float3 up = normalize(positionScene - _SpatiumPlanetCentre.xyz);
    float2 p = OceanPattern(positionScene);
    float footprint = max(length(ddx(p)), length(ddy(p)));

    OceanSample s = OceanEvaluate(p, footprint);
    float2 slope = s.slope + OceanCapillary(p, footprint, _SpatiumOceanParams.w);
    float3 n = normalize(up - slope.x * east - slope.y * north);
    // Never let a filtered normal face away from the viewer (it would light the back of a wave from below the horizon).
    n = normalize(n + up * saturate(-dot(n, V)) * 1.05);

    float foam = _OceanFoamAmount * saturate((_OceanFoamThreshold - s.jacobian) / 0.25);
    float3 albedo = lerp(_OceanDeepColor.rgb, _OceanShallowColor.rgb, s.crest * s.crest);
    albedo = lerp(albedo, _OceanFoamColor.rgb, foam);

    float a0 = (1.0 - _OceanSmoothness) * (1.0 - _OceanSmoothness);
    float roughness = sqrt(a0 * a0 + 2.0 * s.variance);
    float perceptual = sqrt(saturate(roughness));
    surfaceData.perceptualSmoothness = lerp(1.0 - perceptual, 0.35, foam);
    surfaceData.normalWS = n;
    surfaceData.baseColor = albedo;
    surfaceData.metallic = 0.0;
    // Water's normal-incidence reflectance, n = 1.33 (the material is the specular-colour type).
    surfaceData.specularColor = lerp(float3(0.02, 0.02, 0.02), float3(0.04, 0.04, 0.04), foam);
    surfaceData.ambientOcclusion = 1.0;
    surfaceData.specularOcclusion = 1.0;

    // Distance from the mesh's centre (both camera-relative).
    float r = length(input.positionRWS - TransformObjectToWorld(float3(0.0, 0.0, 0.0)));
    float rim = saturate((_OceanMeshRadius - r) / (0.05 * _OceanMeshRadius));
    alpha = _OceanOpacity * rim * OceanWaterFraction(positionScene);
}

#endif
