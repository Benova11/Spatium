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
#include "Assets/_Project/Art/Shaders/SurfaceWater.hlsl"

TEXTURE2D(_OceanLandMap);
SAMPLER(sampler_OceanLandMap);
TEXTURE2D(_OceanDetail);
SAMPLER(sampler_OceanDetail);

// Globals (set by the sky adapter every frame): the centre of the sky's planet, scene position (m); the direction to the Sun.
float4 _SpatiumPlanetCentre;
float4 _SpatiumSunDirection;
// The latest splash's foam on the water (OceanSurfaceView.SetFoam): xyz its centre (scene), w the ring's radius (m); x its strength
// (0..1), y the ring's width (m).
float4 _SpatiumFoamRing;
float4 _SpatiumFoamParams;
// The sky's diffuse light at the focus (rgb lux; AirLightPresenter): the sky the sea mirrors.
float4 _SpatiumAirSky;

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
    float inside = saturate(1.0 - d / max(radius, 0.5)) * 0.75;
    // Foam is lace, not blotches: the short waves' slope field at two odd scales (their convergence zones gather it into veins and
    // streaks), torn into patches by the whitecap field; densest at the ring, thinning inside.
    float2 v1 = SAMPLE_TEXTURE2D(_OceanDetail, sampler_OceanDetail, p / 5.3 + float2(0.21, 0.63)).rg;
    float2 v2 = SAMPLE_TEXTURE2D(_OceanDetail, sampler_OceanDetail, p.yx / 1.7 + float2(0.55, 0.08)).rg;
    float lace = smoothstep(0.55, 1.35, length(v1) + 0.6 * length(v2));
    float patches = SAMPLE_TEXTURE2D(_OceanDetail, sampler_OceanDetail, p / 23.0).a;
    float body = max(ring, inside);
    // Torn round the ring too: the patch field at a smaller scale breaks it into arcs and islands.
    float torn = SAMPLE_TEXTURE2D(_OceanDetail, sampler_OceanDetail, p / 9.0 + float2(0.4, 0.8)).a;
    return strength * saturate(body * (0.15 + 1.6 * lace) * smoothstep(0.3, 0.6, patches * 0.6 + torn * 0.6));
}

float OceanWaterFraction(float3 positionScene)
{
    float3 bodyN = mul((float3x3)_OceanBodyFromScene, normalize(positionScene - _SpatiumPlanetCentre.xyz));
    float2 uv = float2(atan2(bodyN.z, bodyN.x) * (0.5 * INV_PI) + 0.5, asin(clamp(bodyN.y, -1.0, 1.0)) * INV_PI + 0.5);
    float3 albedo = SAMPLE_TEXTURE2D_LOD(_OceanLandMap, sampler_OceanLandMap, uv, 0).rgb;
    // The one coast (SurfaceWater.hlsl, S6 T10: this test had its own, looser threshold, so the near sea and the sky planet's ground
    // disagreed about where the land began); sharpened so open water is fully opaque (a partly transparent sea let the sky planet's
    // ground grey it) and land fully clear. Near the launch site its own coast decides: the sea starts a few metres past the line,
    // where the site's ground patch has dipped under it, so the shore is where the two meet.
    float water = smoothstep(0.35, 0.65, SpatiumMapWater(albedo));
    float2 site = SpatiumSiteMetres(positionScene);
    return SpatiumSurfaceWater(water, site, _SpatiumSiteOrigin.w, -25.0, 15.0);
}

// The short waves the Gerstner sum leaves out (OceanDetailContent: a generated LEAN slope field) at two scales drifting with the wind:
// their slope, the slope variance their mips filtered away (it becomes roughness: ripples turn into sheen with distance, never
// shimmer), and the whitecap patch field (crest-aligned, across the wind).
void OceanShortWaves(float2 p, out float2 slope, out float variance, out float patches)
{
    float2 wind = normalize(float2(_SpatiumOceanWaveA[1].x, _SpatiumOceanWaveA[1].y) + float2(1e-4, 0.0));
    float t = _Time.y;
    float2 uv1 = p / _OceanDetailTiles.x + wind * frac(t * _OceanDetailDrift.x / _OceanDetailTiles.x);
    float2 uv2 = p.yx / _OceanDetailTiles.y + wind.yx * frac(t * _OceanDetailDrift.y / _OceanDetailTiles.y) + float2(0.37, 0.71);
    float4 d1 = SAMPLE_TEXTURE2D(_OceanDetail, sampler_OceanDetail, uv1);
    float4 d2 = SAMPLE_TEXTURE2D(_OceanDetail, sampler_OceanDetail, uv2);
    // A third, longer scale turned 37° to the others (S6 T10): two scales an exact 4:1 apart repeated as one even chop with a visible
    // 8 m tile; with a third, incommensurate one the short sea is uneven, as a real wind sea over swell is.
    float2 r3 = float2(dot(p, float2(0.7986, 0.6018)), dot(p, float2(-0.6018, 0.7986)));
    float4 d3 = SAMPLE_TEXTURE2D(_OceanDetail, sampler_OceanDetail, r3 / max(_OceanDetailTiles.w, 1.0) + wind * frac(t * 0.8 / max(_OceanDetailTiles.w, 1.0)) + float2(0.11, 0.53));
    float2 s3 = d3.rg * _OceanDetailRms.z;
    s3 = float2(s3.x * 0.7986 - s3.y * 0.6018, s3.x * 0.6018 + s3.y * 0.7986);
    slope = d1.rg * _OceanDetailRms.x + d2.gr * _OceanDetailRms.y + s3;
    variance = max(0.0, d1.b - dot(d1.rg, d1.rg)) * _OceanDetailRms.x * _OceanDetailRms.x
             + max(0.0, d2.b - dot(d2.rg, d2.rg)) * _OceanDetailRms.y * _OceanDetailRms.y
             + max(0.0, d3.b - dot(d3.rg, d3.rg)) * _OceanDetailRms.z * _OceanDetailRms.z;
    float2 across = float2(-wind.y, wind.x);
    // Two incommensurate scales multiplied: a cap needs both (rare, and no visible tile of rows).
    float2 pw = float2(dot(p, wind), dot(p, across));
    float a1 = SAMPLE_TEXTURE2D(_OceanDetail, sampler_OceanDetail, pw / _OceanDetailTiles.z + float2(0.13, 0.29)).a;
    float a2 = SAMPLE_TEXTURE2D(_OceanDetail, sampler_OceanDetail, float2(pw.y, -pw.x) / (_OceanDetailTiles.z * 2.37) + float2(0.61, 0.07)).a;
    patches = a1 * a2;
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
    float2 shortSlope;
    float shortVariance, patches;
    OceanShortWaves(p, shortSlope, shortVariance, patches);
    float2 slope = s.slope + shortSlope + OceanCapillary(p, footprint, _SpatiumOceanParams.w);
    s.variance += shortVariance;
    float3 n = normalize(up - slope.x * east - slope.y * north);
    // Never let a filtered normal face away from the viewer (it would light the back of a wave from below the horizon).
    n = normalize(n + up * saturate(-dot(n, V)) * 1.05);

    // Whitecaps: where crests fold (the Jacobian), and where the patch field meets a crest — a sea-state-4 sea breaks on a few per
    // cent of its surface, each cap trailing a fading streak of foam downwind; lumpy, broken up by the short waves.
    float fold = saturate((_OceanFoamThreshold - s.jacobian) / 0.25);
    float breaking = patches * 1.0 + s.crest * 0.45;
    float cap = smoothstep(_OceanWhitecaps.x, _OceanWhitecaps.x + _OceanWhitecaps.y, breaking);
    float streak = _OceanWhitecaps.z * smoothstep(_OceanWhitecaps.x - 0.14, _OceanWhitecaps.x, breaking) * saturate(patches * 2.0 - 0.6);
    float lumps = saturate(0.55 + 0.6 * dot(shortSlope, float2(0.7, 1.0)) / max(_OceanDetailRms.x, 1e-3));
    float foam = _OceanFoamAmount * saturate(max(fold, cap * lumps) + streak * lumps);
    foam = max(foam, OceanSplashFoam(positionScene, p));
    // The surf along the site's beach (S6 T9): lines of breakers parallel to the shore rolling in, white water spreading behind each,
    // the swash's lace at the water's edge; torn by the short waves' foam field.
    float2 site = SpatiumSiteMetres(positionScene);
    float coast = SpatiumCoastWeight(site);
    [branch] if (coast > 0.0)
    {
        float seaward = SpatiumSeaward(site);
        float zone = saturate(1.0 - seaward / 140.0) * smoothstep(-25.0, -5.0, seaward);
        float phase = seaward / 28.0 + _Time.y * 0.11 + 0.15 * sin(site.y / 90.0);
        float breaker = pow(saturate(1.0 - abs(frac(phase) - 0.2) / 0.2), 3.0) * saturate(1.0 - seaward / 110.0);
        float swash = smoothstep(14.0, 2.0, seaward);
        float lace = smoothstep(0.25, 0.75, patches * 1.4 + 0.35 * dot(shortSlope, shortSlope) / max(_OceanDetailRms.x * _OceanDetailRms.x, 1e-4));
        foam = max(foam, coast * zone * saturate(max(breaker, swash * 0.85) * (0.35 + 0.9 * lace)));
    }
    // The water's volume colour (upwelling light): stronger looking down into it than along it, brighter through the crests where
    // the Sun shines through them toward the viewer (forward scatter), never black.
    float ndv = saturate(dot(n, V));
    float3 L = normalize(_SpatiumSunDirection.xyz);
    float forward = pow(saturate(dot(-V, L) * 0.5 + 0.5), 4.0) * saturate(dot(L, up) * 4.0 + 0.2);
    float3 albedo = _OceanDeepColor.rgb * lerp(_OceanScatter.y, _OceanScatter.x, ndv);
    albedo = lerp(albedo, _OceanShallowColor.rgb, saturate(s.crest * s.crest * (0.35 + 2.0 * forward) * _OceanScatter.z));
    // The swell's faces turned to the viewer are thinner water lit from behind and above: a deep blue-green glow through them
    // (S6 T9: the near sea had one grey body colour).
    float face = saturate(dot(n - up, V) * 6.0);
    albedo += float3(0.0, 0.018, 0.016) * face * (0.4 + 1.6 * forward) * saturate(dot(L, up) * 3.0 + 0.1);
    albedo = lerp(albedo, _OceanFoamColor.rgb, foam);

    float a0 = (1.0 - _OceanSmoothness) * (1.0 - _OceanSmoothness);
    // Capped (S6 T2): a lobe wider than this samples the sky's prefiltered reflection half below the horizon (black there), and the
    // grazing sea toward the horizon turned a dead navy instead of mirroring the pale sky above it.
    float roughness = min(sqrt(a0 * a0 + 2.0 * s.variance), 0.18);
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

// The sky the sea mirrors (S6 T2): the reflection HDRP gives a grazing, filtered sea came out a dead navy toward the horizon. Its
// Fresnel share of the sky's radiance — pale near the horizon, deeper overhead; below the horizon only the sea's own dark — added as
// emission, the foam excepted. Pre-exposure nits; none at night (the sky's light is then nil).
void OceanBuiltin(FragInputs input, float3 V, SurfaceData surfaceData, inout BuiltinData builtinData)
{
    float3 positionScene = GetAbsolutePositionWS(input.positionRWS);
    float3 up = normalize(positionScene - _SpatiumPlanetCentre.xyz);
    float3 n = surfaceData.normalWS;
    float ndv = saturate(dot(n, V));
    float fresnel = 0.02 + 0.98 * pow(1.0 - ndv, 5.0);
    float3 r = reflect(-V, n);
    float elevation = dot(r, up);
    float3 skyLux = _SpatiumAirSky.rgb;
    // The horizon sky over open sea is about twice the mean the diffuse illuminance implies (S6 T9: the grazing sea read grey and flat
    // where real water at a low angle is a bright mirror of the pale horizon).
    // Bluer than before (S6 T10): a clear sky's horizon is a pale blue, not grey, and the troughs turned toward the viewer mirror the
    // deep blue high up — the sea's blue comes from that contrast as much as from its own colour.
    float3 horizon = skyLux * INV_PI * float3(1.45, 1.72, 2.1);
    float3 zenith = skyLux * INV_PI * float3(0.38, 0.62, 1.25);
    float3 sky = elevation > 0.0 ? lerp(horizon, zenith, sqrt(saturate(elevation))) : horizon * 0.15;
    float foam = saturate(dot(surfaceData.baseColor, float3(0.3, 0.5, 0.2)) * 3.0 - 0.15);
    builtinData.emissiveColor += fresnel * sky * (1.0 - foam) * 0.9;
}

#endif
