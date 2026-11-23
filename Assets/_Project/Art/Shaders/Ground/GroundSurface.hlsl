// Spatium — the launch site's ground (Sprint 6 T2). Called from GroundData.hlsl (our fork of HDRP's LitData.hlsl) once HDRP's own
// surface data exist, in the passes that light the surface: it replaces the albedo, normal, smoothness and occlusion. HDRP lights it (the
// Sun through the air with its shadows, the floodlights, the plume's light) and fogs it with the physically based sky's own aerial
// perspective, as it does the sky planet's ground the patch sits on.
//
//  * Zones from the coast (SiteCoast.hlsl) and the height above sea level: wet and dry sand, the foredune's grass, scrub inland, ponds
//    and marsh in the plain's swales, the shallows tinted toward the sea; road shoulders and edge lines; roads, the crawlerway and mown clearings from the generated site map (distances, so its edges stay
//    sharp between texels); the apron's blast zone, wet after a launch's deluge (_SpatiumPadWetness).
//  * Detail without tiles: value noise with analytic slopes at several scales (scrub clumps, sand ripples, grain), each octave faded as
//    its wavelength nears the pixel footprint (no shimmer), into the albedo and the normal.
//  * Toward its rim the patch turns into the sky planet's own ground colour (PlanetGroundAlbedo.hlsl, the same function the sky runs),
//    so where the patch ends the sky's ground goes on in the same colour.
#ifndef SPATIUM_GROUND_SURFACE
#define SPATIUM_GROUND_SURFACE

#include "Assets/_Project/Art/Shaders/Ground/GroundShape.hlsl"

TEXTURE2D(_GroundSiteMap);
SAMPLER(sampler_GroundSiteMap);

// The sky planet's ground (globals the sky adapter publishes from the planet's sky material, HdrpSkyRenderer.SetPlanet / SetPlanetPose).
TEXTURE2D(_SurfaceDay);     SAMPLER(sampler_SurfaceDay);
TEXTURE2D(_DetailNear);     SAMPLER(sampler_DetailNear);
TEXTURE2D(_DetailFar);      SAMPLER(sampler_DetailFar);
float4 _SurfaceTint;
float _SurfaceContrast;
float _SurfaceScale;
float4 _DetailNearMean;
float4 _DetailFarMean;
float _DetailRange;
float _DetailLocalRange;
float4 _DetailGroundTint;
float4 _ShoreSand;
float4 _SeaColor;
float _LandGain;
float4x4 _SpatiumBodyFromScene;
float4 _SpatiumPlanetCentre;
// The site's detail anchor (as the sky's): the scene origin's offset east/north, wrapped to the far tile.
float4 _SpatiumDetailOffset;
// The deluge's water on the ground after an ignition (LaunchCloudPresenter): x strength 0..1.
float4 _SpatiumPadWetness;
// 1 while the sky planet has air (the sky adapter; 0 on an airless body, whose sky tables are empty).
float _SpatiumGroundAerial;

#include "Assets/_Project/Art/Shaders/PlanetGroundAlbedo.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/AtmosphericScattering/AtmosphericScattering.hlsl"

// The air between the camera and the ground (S6 T10): the physically based sky's own in-scatter and transmittance along the view ray —
// the same evaluation the sky planet's ground gets. HDRP applies it to geometry only through its opaque fog pass, which did not reach
// this patch (from altitude it stood out as an unhazed square in the hazy sky-planet land round it: the seam's measured cause); here the
// patch takes it itself (measured: with HDRP's PBR fog flags on, the patch's colour did not change at all). Transmittance darkens the
// albedo, the in-scatter is emitted.
void GroundAerial(float3 positionRWS, float3 V, out float3 inscatter, out float3 opacity)
{
    inscatter = 0.0;
    opacity = 0.0;
    [branch] if (_SpatiumGroundAerial > 0.5)
    {
        float3 origin = GetCameraPositionWS() - _PlanetCenterPosition;
        // Measured against the sky's own ground round the patch: the plain segment matches it within a few sRGB levels from 5 to 25 km
        // up; flagged as a ground hit (as the sky passes its own ground) it over-hazed the patch below 25 km.
        EvaluatePbrAtmosphere(origin, V, length(positionRWS), false, inscatter, opacity);
        inscatter *= _IntensityMultiplier;
    }
}

uint GroundHashU(int2 c)
{
    uint h = (uint)c.x * 1597334677u ^ (uint)c.y * 3812015801u;
    h ^= h >> 16;
    h *= 0x7feb352du;
    h ^= h >> 15;
    h *= 0x846ca68bu;
    h ^= h >> 16;
    return h;
}

float GroundHash(int2 c)
{
    return (GroundHashU(c) & 0xffffffu) * (1.0 / 16777216.0);
}

// Value noise in [0, 1] with its gradient (per unit of x).
float3 GroundNoise(float2 x)
{
    float2 fl = floor(x);
    int2 i = int2(fl);
    float2 f = x - fl;
    float2 u = f * f * (3.0 - 2.0 * f);
    float2 du = 6.0 * f * (1.0 - f);
    float a = GroundHash(i), b = GroundHash(i + int2(1, 0)), c = GroundHash(i + int2(0, 1)), d = GroundHash(i + int2(1, 1));
    float k1 = b - a, k2 = c - a, k4 = a - b - c + d;
    return float3(a + k1 * u.x + k2 * u.y + k4 * u.x * u.y, du * (float2(k1, k2) + k4 * u.yx));
}

// Octaves of value noise from `wavelength` (m) down, each halving, faded out as it nears the pixel footprint: centred value (about
// ±0.5) and its gradient per metre.
float3 GroundFbm(float2 p, float wavelength, float footprint, float seed)
{
    float3 sum = 0.0;
    float amplitude = 1.0, norm = 0.0;
    [unroll] for (int o = 0; o < 4; o++)
    {
        float fade = saturate(wavelength / (footprint * 4.0) - 1.0);
        float3 n = GroundNoise(p / wavelength + seed + o * 17.31);
        sum += amplitude * fade * float3(n.x - 0.5, n.yz / wavelength);
        norm += amplitude;
        amplitude *= 0.5;
        wavelength *= 0.5;
    }

    return sum / norm;
}

void GroundSurface(FragInputs input, float3 V, inout SurfaceData surfaceData, inout float alpha)
{
    float3 o = TransformWorldToObject(input.positionRWS);
    float2 p = o.xz;
    float height = o.y + dot(p, p) / (2.0 * _GroundPlanetRadius);
    float footprint = max(max(length(ddx(p)), length(ddy(p))), 1e-3);
    float3 east = normalize(TransformObjectToWorldDir(float3(1.0, 0.0, 0.0)));
    float3 north = normalize(TransformObjectToWorldDir(float3(0.0, 0.0, 1.0)));
    float3 n = surfaceData.normalWS;

    // The site map: distances to the asphalt roads' and the crawlerway's centre lines, scrub density, mown clearings.
    float2 mapUv = p / (2.0 * _GroundMapExtent) + 0.5;
    float inMap = step(max(abs(p.x), abs(p.y)), _GroundMapExtent * 0.98);
    float4 map = SAMPLE_TEXTURE2D(_GroundSiteMap, sampler_GroundSiteMap, mapUv);
    float roadDistance = lerp(1e4, map.r * 32.0, inMap);
    float crawlerDistance = lerp(1e4, map.g * 64.0, inMap);

    // Noise fields (the slopes become the normal; the values break the colours up).
    float3 broad = GroundFbm(p, 90.0, footprint, 3.1);
    float3 patch = GroundFbm(p, 11.0, footprint, 7.7);
    float3 clump = GroundFbm(p, 2.6, footprint, 13.3);
    float3 grain = GroundFbm(p, 0.35, footprint, 21.9);
    // Scrub density from the shader's own noise everywhere (the same inside and outside the map: no seam where it ends); sandy
    // openings are the exception, not the rule.
    float scrub = saturate(0.86 + broad.x * 0.6) * saturate(0.92 + patch.x * 0.4);
    float clearing = map.a * inMap;

    float seaward = p.x - SpatiumCoastLine(p.y);
    float natural;
    GroundPadShape(p, natural);
    float beyondApron = max(abs(p.x), abs(p.y)) - _GroundApron.x;

    // Natural ground: scrub with sandy openings inland, the foredune's grass, the beach.
    float3 albedo = lerp(_GroundSand.rgb * 0.8, _GroundScrub.rgb, saturate(scrub * 1.3));
    float dune = saturate((seaward + 260.0) / 80.0) * saturate((-60.0 - seaward) / 40.0);
    albedo = lerp(albedo, lerp(_GroundSand.rgb, _GroundDune.rgb, saturate(0.45 + patch.x * 2.0)), dune);
    float beach = saturate((seaward + 75.0) / 20.0);
    float wet = beach * saturate((0.45 - height) / 0.35);
    albedo = lerp(albedo, _GroundSand.rgb * (0.92 + grain.x * 0.3), beach);
    albedo = lerp(albedo, _GroundSand.rgb * 0.42, wet);
    // Wetlands (S6 T9): the plain's swales hold water — ponds and sloughs where the ground dips below about a metre above the sea,
    // ringed by marsh grass (sawgrass, rush: pale, yellow-green, taller than the scrub's dark crowns); never on the beach, the dune or
    // the pad's graded ground.
    float wetland = natural * (1.0 - beach) * saturate((-160.0 - seaward) / 80.0);
    float pondEdge = 0.95 + 0.25 * patch.x;
    float pond = wetland * smoothstep(pondEdge, pondEdge - 0.18, height);
    float marsh = wetland * smoothstep(pondEdge + 0.75, pondEdge + 0.2, height) * (1.0 - pond);
    albedo = lerp(albedo, float3(0.105, 0.115, 0.050) * (0.85 + 0.6 * clump.x + 0.3 * patch.x), marsh);
    scrub *= 1.0 - max(marsh, pond);

    // Mown grass: clearings round the facilities, the roads' shoulders, the crawlerway's median and verges.
    float mown = max(clearing, saturate(1.0 - (roadDistance - 4.0) / 10.0));
    float verge = saturate(1.0 - abs(crawlerDistance - 23.0) / 4.0) + saturate(1.0 - crawlerDistance / 7.0);
    mown = saturate(max(mown, verge)) * (1.0 - beach);
    albedo = lerp(albedo, _GroundGrass.rgb * (0.85 + patch.x * 0.5), mown);
    // Asphalt (a 7.2 m carriageway) and the crawlerway's two river-rock lanes (12 m each either side of a 15 m median).
    float asphalt = smoothstep(3.9, 3.5, roadDistance);
    float lanes = smoothstep(19.6, 19.2, crawlerDistance) * smoothstep(7.3, 7.7, crawlerDistance);
    // The roads' gravel shoulders and painted edge lines (S6 T9; the lines fade out before they would alias).
    float shoulder = smoothstep(5.4, 5.0, roadDistance) * (1.0 - asphalt);
    albedo = lerp(albedo, _GroundRock.rgb * (0.8 + grain.x * 0.5), shoulder * 0.8);
    albedo = lerp(albedo, _GroundRoad.rgb * (0.9 + grain.x * 0.4), asphalt);
    float edgeLine = smoothstep(0.12, 0.04, abs(roadDistance - 3.3)) * saturate(0.25 / footprint - 0.3);
    albedo = lerp(albedo, float3(0.62, 0.62, 0.58), edgeLine * asphalt);
    albedo = lerp(albedo, _GroundRock.rgb * (0.85 + grain.x * 0.6 + patch.x * 0.2), lanes);
    // The blast zone round the apron: scorched and stripped, most along the trench's run-out (+x).
    float blast = saturate(1.0 - beyondApron / 45.0) + saturate(1.0 - abs(p.y) / (25.0 + max(p.x - _GroundApron.x, 0.0) * 0.4)) * step(0.0, p.x)
                  * saturate(1.0 - (p.x - _GroundApron.x) / 260.0);
    blast = saturate(blast * (0.75 + patch.x));
    albedo = lerp(albedo, lerp(_GroundSand.rgb * 0.7, _GroundBurn.rgb, saturate(0.5 + clump.x * 2.0)), blast * (1.0 - asphalt));

    // Variation without tiles: broad patches, clumps (dark hollows, lit tops), grain.
    float vegetation = saturate(scrub * 1.3) * (1.0 - beach) * (1.0 - asphalt) * (1.0 - lanes) * (1.0 - blast);
    albedo *= (0.85 + broad.x * 0.5) * lerp(1.0, 0.55 + 1.1 * saturate(clump.x + 0.5), vegetation);
    albedo *= 0.94 + grain.x * 0.25;

    // Relief the mesh is too coarse for: scrub clumps (~0.6 m), dune ripples, grain; flattened on the hard surfaces.
    float soft = 1.0 - max(asphalt, lanes * 0.6);
    float2 slope = vegetation * 0.55 * clump.yz + 0.08 * patch.yz * soft + 0.015 * grain.yz * soft;
    float ripple = beach * (1.0 - wet) + dune * 0.5;
    float3 rip = GroundNoise(float2(p.x * 2.1 + p.y * 0.6, p.y * 0.35) + broad.x * 3.0);
    slope += ripple * 0.06 * float2(rip.y * 2.1, rip.y * 0.6 + rip.z * 0.35);
    n = normalize(n - slope.x * east - slope.y * north);

    float smoothness = lerp(0.18, 0.08, vegetation);
    smoothness = lerp(smoothness, 0.62, wet);
    smoothness = lerp(smoothness, 0.3, asphalt);
    float occlusion = lerp(1.0, 0.55 + 0.45 * saturate(clump.x + 0.6), vegetation);

    // Open water in the ponds: dark, flat, a mirror for the sky (HDRP reflects it); a lighter, muddy rim where it shoals.
    albedo = lerp(albedo, lerp(float3(0.030, 0.034, 0.024), float3(0.012, 0.020, 0.020), saturate(pond * 1.6 - 0.4)), pond);
    smoothness = lerp(smoothness, 0.94, saturate(pond * 1.4 - 0.2));
    n = normalize(lerp(n, surfaceData.normalWS, pond));
    occlusion = lerp(occlusion, 1.0, pond);

    // The deluge's water after an ignition: the blast zone and the run-out darken and shine.
    float deluge = _SpatiumPadWetness.x * saturate(max(1.0 - beyondApron / 70.0, blast)) * (1.0 - natural * 0.5);
    albedo *= 1.0 - 0.45 * deluge;
    smoothness = lerp(smoothness, 0.72, deluge);

    // The shallows: under the sea the ground turns to the sea's colour (the near ocean surface covers it; from high up the patch's
    // shallows meet the sky planet's sea).
    float under = saturate(-height / 2.5) * smoothstep(-60.0, -15.0, seaward);
    albedo = lerp(albedo, _GroundSea.rgb, under);
    smoothness = lerp(smoothness, 0.9, under);

    // Toward the rim: the sky planet's own ground colour (PlanetGroundAlbedo.hlsl) — the map's albedo with its local detail and the
    // site's coast, computed exactly as the sky computes it, by distance from the site.
    // ...and away from the camera (S6 T10): the patch's own ground colours are for close up; from a few kilometres on it is the planet's
    // colour, so seen from altitude the patch is the same land as the sky planet round it (it stood out as an olive square in a blue land).
    float far = max(smoothstep(_GroundFar.x, _GroundFar.y, length(p)), smoothstep(_GroundFar.z, max(_GroundFar.w, _GroundFar.z + 1.0), length(input.positionRWS)));
    // Coordinates and their derivatives outside the branch (implicit gradients are not allowed in it).
    float3 positionScene = GetAbsolutePositionWS(input.positionRWS);
    float3 bodyN = mul((float3x3)_SpatiumBodyFromScene, normalize(positionScene - _SpatiumPlanetCentre.xyz));
    float2 uv = float2(atan2(bodyN.z, bodyN.x) * (0.5 * INV_PI) + 0.5, asin(clamp(bodyN.y, -1.0, 1.0)) * INV_PI + 0.5);
    float2 uvDx = ddx(uv), uvDy = ddy(uv);
    float2 local = _SpatiumDetailOffset.xy + float2(dot(positionScene, _SpatiumSiteEast.xyz), dot(positionScene, _SpatiumSiteNorth.xyz));
    float2 localDx = ddx(local), localDy = ddy(local);
    [branch] if (far > 0.0)
    {
        float3 mapAlbedo = pow(max(SAMPLE_TEXTURE2D_GRAD(_SurfaceDay, sampler_SurfaceDay, uv, uvDx, uvDy).rgb, 1e-4), _SurfaceContrast) * _SurfaceTint.rgb * _SurfaceScale;
        float water = SpatiumMapWater(mapAlbedo);
        mapAlbedo = SpatiumLandAlbedo(mapAlbedo, water, _LandGain);
        float tGround = length(input.positionRWS);
        float3 nearTexel = SAMPLE_TEXTURE2D_GRAD(_DetailNear, sampler_DetailNear, local / 16.0, localDx / 16.0, localDy / 16.0).rgb;
        float3 farTexel = SAMPLE_TEXTURE2D_GRAD(_DetailFar, sampler_DetailFar, local / 1024.0, localDx / 1024.0, localDy / 1024.0).rgb;
        float3 midTexel = SAMPLE_TEXTURE2D_GRAD(_DetailFar, sampler_DetailFar, local / 173.0 + 0.37, localDx / 173.0, localDy / 173.0).rgb;
        float detailFade = saturate(1.0 - tGround / _DetailRange);
        float3 sky = PlanetLocalGround(mapAlbedo, water, tGround, detailFade, nearTexel, farTexel, midTexel,
            SpatiumSiteMetres(positionScene), max(_SpatiumSiteOrigin.w, 1.0), _Time.y);
        albedo = lerp(albedo, sky, far);
        n = normalize(lerp(n, surfaceData.normalWS, far));
        smoothness = lerp(smoothness, lerp(0.15, 0.9, water), far);
        occlusion = lerp(occlusion, 1.0, far);
    }

    float3 inscatter, opacity;
    GroundAerial(input.positionRWS, V, inscatter, opacity);
    surfaceData.baseColor = saturate(albedo) * (1.0 - opacity);
    surfaceData.normalWS = n;
    surfaceData.metallic = 0.0;
    surfaceData.perceptualSmoothness = smoothness;
    surfaceData.ambientOcclusion = occlusion;
    surfaceData.specularOcclusion = 1.0;
}

// The in-scatter in front of the ground (GroundAerial), emitted (pre-exposure nits, as the sky's).
void GroundBuiltin(FragInputs input, float3 V, SurfaceData surfaceData, inout BuiltinData builtinData)
{
    float3 inscatter, opacity;
    GroundAerial(input.positionRWS, V, inscatter, opacity);
    builtinData.emissiveColor += inscatter;
}

#endif
