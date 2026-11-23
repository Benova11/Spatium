// Spatium — the regolith's surface (Sprint 4 T7). Called from RegolithData.hlsl (our fork of HDRP's LitData.hlsl) once HDRP's
// own surface data exist, in the passes that light the surface; it replaces the albedo, normal and smoothness.
//
// Inputs from the terrain patch mesh (Gameplay/Terrain): UV0 the detail coordinate (metres on the cube face, less whole
// detail periods, so it is continuous across patches and precise in a float), the vertex colour as data (r the height data's
// sample spacing there, m; g the detail period, m — HDRP Lit passes two components of a UV),
// UV1 the equirectangular map coordinate; the tangent runs along UV0.x. The Sun's direction is a global set by the sky adapter.
//
// What the height data cannot give is drawn here and only here — it moves no vertex, so the ground the legs stand on is the
// Core height field exactly (visual-only detail; see docs/adr/0024):
//  * seeded craters, nine octaves from 8 km to 0.03 m cells, each octave fading out where the height data already resolve it
//    and where the pixel footprint can no longer hold it; a bowl (depth/diameter by freshness) with a raised rim, brighter
//    ejecta round fresh ones, and the bowl's own shadow from its rim when the Sun is low (an analytic test along the Sun's
//    azimuth: the rim hides the Sun where it rises above the Sun's elevation);
//  * band-limited undulation (value noise, 64 m to 1 m) and grain (25 cm to 6 cm) as slopes;
//  * the terrain's self-shadow from the horizon the patch baked toward the Sun (vertex colour a);
//  * the airless photometry of LunarPhotometry.hlsl.
#ifndef SPATIUM_REGOLITH_SURFACE
#define SPATIUM_REGOLITH_SURFACE

#include "Assets/_Project/Art/Shaders/LunarPhotometry.hlsl"

TEXTURE2D(_MoonAlbedo);
SAMPLER(sampler_MoonAlbedo);

// Globals (set by the sky adapter every frame): the direction to the Sun in the scene, and the centre of the body under the
// floating origin (scene position, m) — the ground's up for the horizon test.
float4 _SpatiumSunDirection;
float4 _SpatiumPlanetCentre;
// The body's relief heights (the sky adapter publishes the far sphere's; ReliefMap.hlsl): texels (w, h, 1/w, 1/h), floor, span and the
// body's radius (m), whether there are any; and the body's frame (scene direction → body-fixed).
TEXTURE2D(_SpatiumReliefHeight);
SAMPLER(sampler_SpatiumReliefHeight);
float4 _SpatiumReliefSize;
float4 _SpatiumReliefRange;
float _SpatiumHasRelief;
float4x4 _SpatiumBodyFromScene;

#include "Assets/_Project/Art/Shaders/ReliefMap.hlsl"

// Material floats: declared inside UnityPerMaterial by RegolithProperties.hlsl (the generated fork of LitProperties.hlsl),
// so the shader stays SRP-batcher compatible.

// The detail period, m (vertex colour g: TerrainSettings is its home); set per fragment before the detail is evaluated.
static float _DetailPeriod = 8192.0;

struct RegolithDetail
{
    float2 slope;   // dh/du, dh/dv
    float albedo;   // multiplier
    float shade;    // 1 lit, 0 in a crater's own shadow
};

uint2 RegolithPcg2(uint2 v)
{
    v = v * 1664525u + 1013904223u;
    v.x += v.y * 1664525u;
    v.y += v.x * 1664525u;
    v ^= v >> 16u;
    v.x += v.y * 1664525u;
    v.y += v.x * 1664525u;
    v ^= v >> 16u;
    return v;
}

// Four uniform numbers in [0, 1) for a lattice cell, periodic in the detail period.
float4 RegolithHash4(int2 cell, int period, uint salt)
{
    uint2 c = (uint2)(((cell % period) + period) % period);
    uint2 a = RegolithPcg2(c + salt * uint2(7919u, 104729u));
    uint2 b = RegolithPcg2(a ^ 0x9E3779B9u);
    return float4(a, b) * (1.0 / 4294967296.0);
}

// Value noise and its gradient (lattice units), quintic, periodic in `period` cells.
float3 RegolithNoise(float2 p, int period, uint salt)
{
    float2 i = floor(p);
    float2 f = p - i;
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
    int2 c = (int2)i;
    float a = RegolithHash4(c, period, salt).x;
    float b = RegolithHash4(c + int2(1, 0), period, salt).x;
    float d = RegolithHash4(c + int2(0, 1), period, salt).x;
    float e = RegolithHash4(c + int2(1, 1), period, salt).x;
    float k1 = b - a, k2 = d - a, k4 = a - b - d + e;
    return float3(a + k1 * u.x + k2 * u.y + k4 * u.x * u.y, du * float2(k1 + k4 * u.y, k2 + k4 * u.x));
}

// How much of a feature of size `size` (m) to draw: not where the height data resolve it, not below the pixel footprint.
float RegolithOctaveFade(float size, float footprint, float dataSpacing)
{
    float resolvable = 1.0 - smoothstep(0.08 * size, 0.35 * size, footprint);
    float unresolvedByData = 1.0 - smoothstep(0.3 * dataSpacing, 0.9 * dataSpacing, size);
    return resolvable * unresolvedByData;
}

void RegolithCraters(float2 p, float cell, float fade, float density, float depthScale, float2 sunAzimuth, float tanElevation, uint salt,
    inout RegolithDetail detail)
{
    int period = max(1, (int)round(_DetailPeriod / cell));
    float2 q = p / cell;
    float2 base = floor(q);
    [unroll]
    for (int oy = -1; oy <= 1; oy++)
    {
        [unroll]
        for (int ox = -1; ox <= 1; ox++)
        {
            int2 c = (int2)base + int2(ox, oy);
            float4 h = RegolithHash4(c, period, salt);
            if (h.x > density)
            {
                continue;
            }

            float r = cell * lerp(0.1, 0.48, h.w * h.w);
            float2 centre = ((float2)c + 0.25 + 0.5 * h.yz) * cell;
            float2 v = p - centre;
            // Slightly elliptical (oblique impacts, slumping): up to 1.2 : 1 along a seeded axis.
            float axisAngle = 6.2832 * frac(h.z * 5.71 + h.w * 3.13);
            float2 axis = float2(cos(axisAngle), sin(axisAngle));
            float stretch = 1.0 + 0.2 * frac(h.y * 11.3);
            float along = dot(v, axis);
            v += axis * along * (1.0 / stretch - 1.0);
            float dist = length(v);
            // Rims are not circles: a few lobes, seeded.
            float2 lobe = dist > 1e-5 ? v / dist : float2(1.0, 0.0);
            float phaseA = 6.2832 * frac(h.y * 31.1), phaseB = 6.2832 * frac(h.z * 17.3);
            float wobble = 1.0 + 0.07 * (lobe.x * cos(phaseA) + lobe.y * sin(phaseA)) * (lobe.x * lobe.x - lobe.y * lobe.y)
                + 0.05 * (lobe.x * sin(phaseB) - lobe.y * cos(phaseB));
            float x = dist / (r * wobble);
            if (x > 1.9)
            {
                continue;
            }

            // Degradation: most craters are old (d/D a few hundredths, rims worn away); a few are fresh (d/D ≈ 0.2, sharp rim,
            // bright ejecta). The depth fraction of _CraterDepth runs 0.2 … 1.6.
            float fresh = pow(frac(h.w * 13.7 + h.y * 7.3), 4.0);
            float depth = 2.0 * r * _CraterDepth * depthScale * lerp(0.2, 1.6, fresh);
            float rim = lerp(0.03, 0.35, fresh) * depth;
            float inside = x < 1.0 ? 1.0 : 0.0;
            float bowl = inside * depth * (x * x - 1.0);
            // The wall's slope eases into the rim instead of stopping dead at it (no hard-edged lit or dark disc at grazing light).
            float bowlSlope = inside * 2.0 * depth * x * (1.0 - smoothstep(0.88, 1.0, x));
            float rimWidth = lerp(0.12, 0.04, fresh);
            float rimShape = exp(-(x - 1.0) * (x - 1.0) / rimWidth);
            float rimSlope = rim * rimShape * (-2.0 * (x - 1.0) / rimWidth);
            // Worn bowls are soft: their walls flatten toward the rim.
            bowlSlope *= lerp(1.0 - 0.6 * smoothstep(0.55, 1.0, x), 1.0, fresh);
            float2 radial = dist > 1e-5 ? v / dist : float2(0.0, 0.0);
            detail.slope += fade * (bowlSlope + rimSlope) / r * radial;
            // Fresh craters expose brighter, less weathered regolith: their walls and an ejecta blanket; old ones are the ground's tone.
            // The bowl's brightening fades out over the inner rim: a step at x = 1 drew a hard-edged lighter disc on a big, barely
            // visible crater (S5 review: the "seam" near the lander was one).
            float insideSoft = 1.0 - smoothstep(0.75, 1.0, x);
            detail.albedo *= 1.0 + fade * fresh * (0.5 * exp(-(x - 1.2) * (x - 1.2) / 0.25) + 0.3 * insideSoft);

            // The bowl's own shadow: from this point toward the Sun's azimuth the rim is tRim away and rises (rim − bowl) above it.
            if (inside > 0.0)
            {
                float b = dot(v, sunAzimuth);
                float tRim = -b + sqrt(max(r * r - dist * dist + b * b, 0.0));
                float rise = rim - bowl;
                // A worn bowl's rim is a soft swell: its shadow edge is soft, and the shallow bowl is lit by its own walls
                // round it — a grey crescent, not a black stroke over barely visible relief.
                float hidden = saturate((rise - tRim * tanElevation) / (lerp(0.4, 0.08, fresh) * depth + 1e-4));
                detail.shade = min(detail.shade, 1.0 - hidden * fade * lerp(0.55, 1.0, fresh));
            }
        }
    }
}

void RegolithUndulation(float2 p, float scale, float slope, float fade, uint salt, inout RegolithDetail detail)
{
    // Two lattices at a right angle and offset by half a cell, averaged: the value-noise grid does not show.
    int period = max(1, (int)round(_DetailPeriod / scale));
    float2 q = p / scale;
    float3 a = RegolithNoise(q, period, salt);
    float3 b = RegolithNoise(float2(-q.y, q.x) + 0.5, period, salt + 977u);
    float2 gradient = a.yz + float2(b.z, -b.y);
    detail.slope += fade * slope * gradient;
    detail.albedo *= 1.0 + fade * 0.16 * (a.x + b.x - 1.0);
}

// Clasts: a few bright (fresh glass, breccia chips) and dark grains per cell, each a small dome — what makes regolith read as
// soil rather than paint at arm's length.
void RegolithClasts(float2 p, float cell, float fade, uint salt, inout RegolithDetail detail)
{
    int period = max(1, (int)round(_DetailPeriod / cell));
    float2 q = p / cell;
    int2 c = (int2)floor(q);
    float4 h = RegolithHash4(c, period, salt);
    float2 v = (frac(q) - (0.2 + 0.6 * h.yz)) * cell;
    float r = cell * lerp(0.12, 0.35, h.w);
    float x = length(v) / r;
    // About one cell in four holds a clast: a bright chip (one in ten) or a darker one, a low dome half buried in the fines.
    if (x < 1.0 && (h.x > 0.9 || h.x < 0.15))
    {
        float tone = h.x > 0.9 ? 1.5 : 0.7;
        detail.albedo *= lerp(1.0, tone, fade * saturate(1.0 - x * x));
        detail.slope += fade * 0.3 * (v / max(length(v), 1e-5)) * x;
    }
}

void RegolithSurface(FragInputs input, float3 V, inout SurfaceData surfaceData)
{
    float3 N = normalize(input.tangentToWorld[2]);
    float3 T = normalize(input.tangentToWorld[0]);
    float3 B = normalize(input.tangentToWorld[1]);
    float2 p = input.texCoord0.xy;
    float dataSpacing = max(input.color.r, 1.0);

    // The relief the far sphere shades from (ReliefMap.hlsl, S6 T10): the same 16-bit heights, bicubic, at the pixel's footprint. A
    // patch's mesh is often far coarser than the heights (its normals are the data's gradient only at its vertices, smoothed between
    // them), and the near ground read smoother than the sphere beside it; where the height data here are no finer than the map, the map
    // shades it. Derivatives outside the branch.
    float2 reliefUv = input.texCoord1.xy;
    float2 reliefDx = ddx(reliefUv) * _SpatiumReliefSize.xy, reliefDy = ddy(reliefUv) * _SpatiumReliefSize.xy;
    float reliefLod = max(0.0, log2(max(max(length(reliefDx), length(reliefDy)), 1e-6)));
    [branch] if (_SpatiumHasRelief > 0.5)
    {
        float3 up = normalize(GetAbsolutePositionWS(input.positionRWS) - _SpatiumPlanetCentre.xyz);
        float3 bodyUp = mul((float3x3)_SpatiumBodyFromScene, up);
        float3 t = SpatiumReliefTangentNormal(TEXTURE2D_ARGS(_SpatiumReliefHeight, sampler_SpatiumReliefHeight), _SpatiumReliefSize.xy,
            _SpatiumReliefRange.xy, _SpatiumReliefRange.z, reliefUv, asin(clamp(bodyUp.y, -1.0, 1.0)), reliefLod);
        float3 reliefN = mul(SpatiumReliefToBody(bodyUp, t), (float3x3)_SpatiumBodyFromScene);
        float mapMetres = TWO_PI * _SpatiumReliefRange.z * _SpatiumReliefSize.z;
        // The map's relief everywhere, the landing region's fine tile included (S6 T10): measured there, the tile's 118 m heights
        // shade smoother than the map's own relief beside them, and the tile's border drew a straight edge across the ground. The fine
        // heights still place every vertex (the legs stand on them); only the shading normal is the map's, as the far sphere's is.
        N = reliefN;
        T = normalize(T - N * dot(T, N));
        B = normalize(cross(N, T) * sign(dot(cross(N, T), B)));
        // The drawn craters start below the far sphere's own resolution everywhere, also over finer height data (the landing region's
        // 118 m tile): there they used to switch off down to 118 m, and the tile drew a straight edge across the ground beyond which
        // the near patches looked smoother than the far sphere next to them. The near field now carries at least the far field's detail.
        dataSpacing = max(dataSpacing, mapMetres);
    }
    _DetailPeriod = max(input.color.g, 1.0);
    float footprint = max(length(ddx(p)), length(ddy(p)));

    float3 L = normalize(_SpatiumSunDirection.xyz);
    // Near the terminator a grazing light turns every slope into black or white: a slope octave a few pixels across then aliases into
    // a maze (S5 review). The octaves must be resolved by more pixels the lower the Sun stands over the flat ground (up to 4× at and
    // below the horizon, where only the earthshine and the lit peaks show).
    footprint *= 1.25 + 3.0 * (1.0 - saturate(dot(L, N) / 0.15));
    float2 sunPlane = float2(dot(L, T), dot(L, B));
    float horizontal = length(sunPlane);
    float tanElevation = dot(L, N) / max(horizontal, 1e-4);
    float2 sunAzimuth = horizontal > 1e-4 ? sunPlane / horizontal : float2(1.0, 0.0);

    RegolithDetail detail;
    detail.slope = float2(0.0, 0.0);
    detail.albedo = 1.0;
    detail.shade = 1.0;

    float cell = 8192.0;
    [loop]
    for (uint k = 0; k < 9; k++)
    {
        // An octave's craters are about half its cell across: fade by that size (the data resolve craters above their spacing).
        float fade = RegolithOctaveFade(0.5 * cell, footprint, dataSpacing);
        // Below a few metres the regolith's gardening wins: craters there are fewer than saturation and shallower — worn
        // dimples, not a sponge of fresh pits (Apollo surface photographs).
        float small = sqrt(saturate(cell / 32.0));
        [branch]
        if (fade > 0.001)
        {
            RegolithCraters(p, cell, fade, _CraterDensity * lerp(0.12, 1.0, small), lerp(0.45, 1.0, small), sunAzimuth, tanElevation,
                11u + k, detail);
        }

        cell *= 0.25;
    }

    float scale = 64.0;
    [loop]
    for (uint u = 0; u < 11; u++)
    {
        float fade = RegolithOctaveFade(scale, footprint, dataSpacing);
        float slope = scale >= 1.0 ? _UndulationSlope : _GrainSlope;
        [branch]
        if (fade > 0.001)
        {
            RegolithUndulation(p, scale, slope, fade, 101u + u, detail);
        }

        scale *= 0.5;
    }

    RegolithClasts(p, 0.07, RegolithOctaveFade(0.07, footprint, dataSpacing), 211u, detail);
    RegolithClasts(p, 0.023, RegolithOctaveFade(0.023, footprint, dataSpacing), 223u, detail);

    float3 n = normalize(N - detail.slope.x * T - detail.slope.y * B);
    // The unresolved relief's incidence (LunarPhotometry.hlsl): the normal turned about the Sun so n·L is the rough surface's.
    float roughMu0 = LunarRoughIncidence(dot(n, L));
    float3 across = n - L * dot(n, L);
    float acrossLength = length(across);
    n = acrossLength > 1e-4 ? normalize(across / acrossLength * sqrt(saturate(1.0 - roughMu0 * roughMu0)) + L * roughMu0) : n;
    // The terrain's own shadow (the height data's): the patch bakes, per vertex, the sine of the horizon's elevation toward the
    // Sun's azimuth (vertex colour a; −1 for none); the Sun's own elevation is followed here, so a shadow grows and shrinks
    // as the Sun moves. Soft over about a degree: the Sun's disc and the horizon's interpolation between vertices (a sharper step
    // draws the triangles' outlines — hexagonal shadows — at a low Sun; long shadows from kilometres away are that soft anyway).
    float horizon = input.color.a;
    float3 up = normalize(GetAbsolutePositionWS(input.positionRWS) - _SpatiumPlanetCentre.xyz);
    float terrainLit = horizon <= -0.999 ? 1.0 : smoothstep(horizon - max(_HorizonSoftness, 1e-5), horizon + max(_HorizonSoftness, 1e-5), dot(L, up));

    // Inside a shadow (a crater's own or the terrain's) the Sun does not reach; the sunlit ground round it does (a crater's lit
    // wall is about a third of the floor's view at ~0.4 incidence: 1/12 of flat lit ground). Turn the normal so the direct
    // light it takes is that fill: n·L = flat·fill.
    float hidden = max(1.0 - detail.shade, 1.0 - terrainLit);
    float wallFill = _ShadowFill * saturate(dot(N, L));
    float3 away = SafeNormalize(n - L * (dot(n, L) - wallFill));
    n = normalize(lerp(n, away, smoothstep(0.0, 1.0, hidden)));
    surfaceData.normalWS = n;

    float3 albedo = pow(max(SAMPLE_TEXTURE2D(_MoonAlbedo, sampler_MoonAlbedo, input.texCoord1.xy).rgb, 1e-4), _AlbedoContrast)
        * (_AlbedoScale * detail.albedo);
    float mu0 = saturate(dot(n, L));
    float mu = saturate(dot(n, V));
    float phase = acos(clamp(dot(L, V), -1.0, 1.0));
    albedo *= LunarReflectanceFactor(mu0, mu, phase, _LunarWeight, _OppositionAmplitude, _OppositionWidth);

    surfaceData.baseColor = saturate(albedo);
    surfaceData.metallic = 0.0;
    surfaceData.perceptualSmoothness = _RegolithSmoothness;
    surfaceData.ambientOcclusion = 1.0;
    surfaceData.specularOcclusion = 1.0;
}

#endif
