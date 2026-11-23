// Spatium — the sea's waves (Sprint 5 T7), shared by the near ocean surface (Ocean.shader: OceanVertex.hlsl, OceanSurface.hlsl) and the
// sky planet's far ocean (PlanetSky.shader), so the two are one sea. A sum of Gerstner waves on a body-fixed pattern plane: east and
// north metres from an anchor on the sea, wrapped by the tile period on the CPU (every wave vector is a whole number of cycles per
// tile, so the wrap is seamless and the coordinates stay small enough for a float).
//
// Globals, written every frame by the ocean adapter (Gameplay/Sea/OceanPresenter through OceanSurfaceView):
//   _SpatiumOceanWaveA[i] = (direction east, direction north, wavenumber k (rad/m), amplitude A (m))
//   _SpatiumOceanWaveB[i] = (phase ω·t mod 2π (rad, kept in double on the CPU), steepness Q·k·A (0..1), wavelength (m), 0)
//   _SpatiumOceanFrame0 = (east scene unit vector, the scene origin's east pattern coordinate (m, wrapped))
//   _SpatiumOceanFrame1 = (north scene unit vector, the scene origin's north pattern coordinate (m, wrapped))
//   _SpatiumOceanParams = (wave count, waves the vertex stage moves, far-ocean strength in the sky (0..1), capillary slope)
// The CPU side (Gameplay/Sea/OceanWaves.cs) evaluates the same sum for the floating capsule.
#ifndef SPATIUM_OCEAN_WAVES
#define SPATIUM_OCEAN_WAVES

#define SPATIUM_OCEAN_MAX_WAVES 16

float4 _SpatiumOceanWaveA[SPATIUM_OCEAN_MAX_WAVES];
float4 _SpatiumOceanWaveB[SPATIUM_OCEAN_MAX_WAVES];
float4 _SpatiumOceanFrame0;
float4 _SpatiumOceanFrame1;
float4 _SpatiumOceanParams;

// The pattern coordinate (east, north metres) of a scene position (not camera-relative).
float2 OceanPattern(float3 positionScene)
{
    return float2(_SpatiumOceanFrame0.w + dot(positionScene, _SpatiumOceanFrame0.xyz),
                  _SpatiumOceanFrame1.w + dot(positionScene, _SpatiumOceanFrame1.xyz));
}

// How much of a wave of length `wavelength` a sample spacing of `footprint` m can carry (1 resolved, 0 filtered away).
float OceanResolved(float wavelength, float footprint)
{
    return 1.0 - smoothstep(0.18, 0.45, footprint / max(wavelength, 1e-3));
}

// Gerstner displacement (east, north, up) of the first `count` waves at pattern point p, each scaled by how well `spacing` resolves it.
float3 OceanDisplacement(float2 p, uint count, float spacing)
{
    float3 d = 0;
    [loop]
    for (uint i = 0; i < count; i++)
    {
        float4 a = _SpatiumOceanWaveA[i];
        float4 b = _SpatiumOceanWaveB[i];
        float fade = OceanResolved(b.z, spacing);
        float theta = a.z * dot(a.xy, p) - b.x;
        float s, c;
        sincos(theta, s, c);
        float amplitude = a.w * fade;
        // Q·A along the direction of travel (steepness b.y = Q·k·A, so Q·A = b.y / k).
        d.xy += a.xy * (b.y * fade / max(a.z, 1e-5)) * c;
        d.z += amplitude * s;
    }

    return d;
}

struct OceanSample
{
    float2 slope;       // d(height)/d(east, north) of the resolved waves
    float jacobian;     // the horizontal map's Jacobian (below ~0.5: the crest folds — whitecaps)
    float variance;     // slope variance of the waves the footprint filters away (to roughness)
    float crest;        // 0..1: near a crest (scatter brightens)
};

// The surface's slopes at p (sum of the waves' analytic derivatives), filtered by the pixel footprint (m).
OceanSample OceanEvaluate(float2 p, float footprint)
{
    OceanSample o;
    o.slope = 0;
    o.variance = 0;
    float jxx = 0, jyy = 0, jxy = 0, height = 0, range = 1e-4;
    uint count = (uint)_SpatiumOceanParams.x;
    [loop]
    for (uint i = 0; i < count; i++)
    {
        float4 a = _SpatiumOceanWaveA[i];
        float4 b = _SpatiumOceanWaveB[i];
        float fade = OceanResolved(b.z, footprint);
        float theta = a.z * dot(a.xy, p) - b.x;
        float s, c;
        sincos(theta, s, c);
        float ka = a.z * a.w;
        o.slope += a.xy * (ka * c * fade);
        float q = b.y * fade;
        jxx += q * a.x * a.x * s;
        jyy += q * a.y * a.y * s;
        jxy += q * a.x * a.y * s;
        height += a.w * s * fade;
        range += a.w;
        o.variance += (1.0 - fade) * 0.5 * ka * ka;
    }

    o.jacobian = (1.0 - jxx) * (1.0 - jyy) - jxy * jxy;
    o.crest = saturate(0.5 + 0.5 * height / range);
    return o;
}

// Cheap capillary ripples (value-noise gradients) on top: their slope, faded out below the pixel footprint.
float2 OceanCapillary(float2 p, float footprint, float slope)
{
    float2 g = 0;
    float scale = 2.2;
    [unroll]
    for (int i = 0; i < 3; i++)
    {
        float fade = OceanResolved(scale, footprint);
        float2 q = p / scale + float2(0.37 * i, 0.71 * i);
        float2 f = frac(q);
        float2 cell = floor(q);
        float2 u = f * f * (3.0 - 2.0 * f);
        float2 du = 6.0 * f * (1.0 - f);
        float h00 = frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
        float h10 = frac(sin(dot(cell + float2(1, 0), float2(127.1, 311.7))) * 43758.5453);
        float h01 = frac(sin(dot(cell + float2(0, 1), float2(127.1, 311.7))) * 43758.5453);
        float h11 = frac(sin(dot(cell + float2(1, 1), float2(127.1, 311.7))) * 43758.5453);
        float2 grad = du * float2(lerp(h10 - h00, h11 - h01, u.y), lerp(h01 - h00, h11 - h10, u.x));
        g += fade * slope * grad;
        scale *= 0.43;
    }

    return g;
}

#endif
