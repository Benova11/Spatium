// Spatium — the relief map's normals (S6 T10), one home for the two shaders that shade an airless body's ground from its 16-bit relief
// heights: the sky planet's far sphere (PlanetSky.shader) and the near terrain patches (RegolithSurface.hlsl). Both take the normal from
// the same heights, bicubic, at the mip the pixel's footprint asks for — so where the patches take over from the sphere the relief is the
// same, and a coarse patch (its mesh far coarser than the data) still shows every crater the sphere showed.
#ifndef SPATIUM_RELIEF_MAP
#define SPATIUM_RELIEF_MAP

// The relief's height (m) at uv, B-spline bicubic from four bilinear taps at mip `lod` (Sigg & Hadwiger): smooth slopes from 16-bit
// heights — a grazing Sun shows every step of a stored normal's quantisation, and every kink of a bilinear height (S6 T2).
//   size: the texture's texels (w, h); range: floor, span (m) of the stored heights.
float SpatiumReliefHeight(TEXTURE2D_PARAM(heights, heightSampler), float2 size0, float2 range, float2 uv, float lod)
{
    float2 size = size0 / exp2(lod);
    float2 st = uv * size - 0.5;
    float2 i = floor(st);
    float2 f = st - i;
    float2 f2 = f * f, f3 = f2 * f;
    float2 w0 = (-f3 + 3.0 * f2 - 3.0 * f + 1.0) / 6.0;
    float2 w1 = (3.0 * f3 - 6.0 * f2 + 4.0) / 6.0;
    float2 w2 = (-3.0 * f3 + 3.0 * f2 + 3.0 * f + 1.0) / 6.0;
    float2 w3 = f3 / 6.0;
    float2 s0 = w0 + w1, s1 = w2 + w3;
    float2 p0 = (i - 0.5 + w1 / s0) / size;
    float2 p1 = (i + 1.5 + w3 / s1) / size;
    float a = SAMPLE_TEXTURE2D_LOD(heights, heightSampler, float2(p0.x, p0.y), lod).r;
    float b = SAMPLE_TEXTURE2D_LOD(heights, heightSampler, float2(p1.x, p0.y), lod).r;
    float c = SAMPLE_TEXTURE2D_LOD(heights, heightSampler, float2(p0.x, p1.y), lod).r;
    float d = SAMPLE_TEXTURE2D_LOD(heights, heightSampler, float2(p1.x, p1.y), lod).r;
    float h = s0.y * (s0.x * a + s1.x * b) + s1.y * (s0.x * c + s1.x * d);
    return range.x + range.y * h;
}

// The relief's tangent-space normal (east, north, up) at uv from the heights' central differences one texel apart at `lod`.
//   radius: the body's radius (m); latitude (rad).
float3 SpatiumReliefTangentNormal(TEXTURE2D_PARAM(heights, heightSampler), float2 size0, float2 range, float radius, float2 uv, float latitude, float lod)
{
    float2 texel = exp2(lod) / size0;
    float east = SpatiumReliefHeight(TEXTURE2D_ARGS(heights, heightSampler), size0, range, uv + float2(texel.x, 0.0), lod)
               - SpatiumReliefHeight(TEXTURE2D_ARGS(heights, heightSampler), size0, range, uv - float2(texel.x, 0.0), lod);
    float north = SpatiumReliefHeight(TEXTURE2D_ARGS(heights, heightSampler), size0, range, uv + float2(0.0, texel.y), lod)
                - SpatiumReliefHeight(TEXTURE2D_ARGS(heights, heightSampler), size0, range, uv - float2(0.0, texel.y), lod);
    float metresEast = 2.0 * texel.x * TWO_PI * radius * max(cos(latitude), 1e-3);
    float metresNorth = 2.0 * texel.y * PI * radius;
    return normalize(float3(-east / metresEast, -north / metresNorth, 1.0));
}

// A tangent-space normal (east, north, up) at body-fixed direction d (Y = north) as a body-fixed vector.
float3 SpatiumReliefToBody(float3 d, float3 t)
{
    float h = max(length(d.xz), 1e-5);
    float3 east = float3(-d.z / h, 0.0, d.x / h);
    float3 north = float3(-d.y * d.x / h, h, -d.y * d.z / h);
    return normalize(t.x * east + t.y * north + t.z * d);
}

#endif
