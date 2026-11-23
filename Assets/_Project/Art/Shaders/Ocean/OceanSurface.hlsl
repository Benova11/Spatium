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

// Globals (set by the sky adapter every frame): the centre of the sky's planet, scene position (m); the direction to the Sun.
float4 _SpatiumPlanetCentre;
float4 _SpatiumSunDirection;
// The latest splash's foam on the water (OceanSurfaceView.SetFoam): xyz its centre (scene), w the ring's radius (m); x its strength
// (0..1), y the ring's width (m).
float4 _SpatiumFoamRing;
float4 _SpatiumFoamParams;

// Foam that a splash left: a spreading ring and the patchy, streaky churn inside it, on the water and moving with the waves' pattern.
float OceanSplashFoam(float3 positionScene, float2 p)
{
    float strength = _SpatiumFoamParams.x;
    if (strength <= 0.0)
    {
        return 0.0;
    }

    float3 offset = positionScene - _SpatiumFoamRing.xyz;
    float d = length(offset - dot(offset, normalize(positionScene - _SpatiumPlanetCentre.xyz)) * normalize(positionScene - _SpatiumPlanetCentre.xyz));
    float radius = _SpatiumFoamRing.w, width = max(_SpatiumFoamParams.y, 0.2);
    float ring = exp(-(d - radius) * (d - radius) / (width * width));
    float inside = saturate(1.0 - d / max(radius, 0.5)) * 0.7;
    // Break it into streaks and patches: two value-noise octaves stretched along the swell's pattern.
    float2 q = p * float2(0.9, 2.3);
    float2 i = floor(q), f = frac(q);
    float2 u = f * f * (3.0 - 2.0 * f);
    float h = lerp(lerp(frac(sin(dot(i, float2(127.1, 311.7))) * 43758.5453), frac(sin(dot(i + float2(1, 0), float2(127.1, 311.7))) * 43758.5453), u.x),
                   lerp(frac(sin(dot(i + float2(0, 1), float2(127.1, 311.7))) * 43758.5453), frac(sin(dot(i + float2(1, 1), float2(127.1, 311.7))) * 43758.5453), u.x), u.y);
    float patches = smoothstep(0.35, 0.75, h);
    return strength * saturate(max(ring, inside) * patches * 1.6);
}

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
    foam = max(foam, OceanSplashFoam(positionScene, p));
    // The water's volume colour (upwelling light): stronger looking down into it than along it, brighter through the crests where
    // the Sun shines through them toward the viewer (forward scatter), never black.
    float ndv = saturate(dot(n, V));
    float3 L = normalize(_SpatiumSunDirection.xyz);
    float forward = pow(saturate(dot(-V, L) * 0.5 + 0.5), 4.0) * saturate(dot(L, up) * 4.0 + 0.2);
    float3 albedo = _OceanDeepColor.rgb * lerp(0.55, 1.35, ndv);
    albedo = lerp(albedo, _OceanShallowColor.rgb, saturate(s.crest * s.crest * (0.5 + 2.0 * forward)));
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
