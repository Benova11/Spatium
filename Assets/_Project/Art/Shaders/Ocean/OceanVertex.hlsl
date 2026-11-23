// Spatium — the ocean surface's vertex stage (replaces HDRP's LitDataMeshModification.hlsl in OceanData.hlsl, the generated fork).
// The mesh is a flat polar grid in its object space (x east, y up, z north), its origin on the sea-level sphere under the focus
// (OceanSurfaceView, posed through the floating origin). Here each vertex drops onto the sphere (the sagitta d²/2R, exactly enough
// at every range: the series to d⁴ stays within a millimetre to the horizon) and the Gerstner waves move it, each wave only where
// the grid's local spacing (≈ the ring's arc, _OceanMeshRadius-free: radius × 2π/segments, a material constant) can carry it.
// The mean of a Gerstner sea is its datum: the visual surface's mean height is Core's sea level.
#ifndef SPATIUM_OCEAN_VERTEX
#define SPATIUM_OCEAN_VERTEX

#include "Assets/_Project/Art/Shaders/Ocean/OceanWaves.hlsl"

// Note: positionRWS is camera-relative.
void ApplyVertexModification(AttributesMesh input, float3 normalWS, inout float3 positionRWS, float3 timeParameters)
{
    float3 os = input.positionOS;
    float d2 = dot(os.xz, os.xz);
    float r = sqrt(d2);
    float R = _OceanRadius;
    float drop = d2 / (2.0 * R) + d2 * d2 / (8.0 * R * R * R);
    float3 up = normalize(TransformObjectToWorldDir(float3(0.0, 1.0, 0.0), false));
    float3 east = _SpatiumOceanFrame0.xyz;
    float3 north = _SpatiumOceanFrame1.xyz;

    // The grid's spacing here: rings grow geometrically, segments are fixed (the arc per metre of radius is 2π/segments, written by
    // the content builder with the mesh); never finer than the innermost ring.
    float spacing = max(r * _OceanArcPerRadius, _OceanInnerSpacing);
    float2 p = OceanPattern(GetAbsolutePositionWS(positionRWS));
    float3 d = OceanDisplacement(p, (uint)_SpatiumOceanParams.y, spacing);
    // The waves die out toward the mesh's rim (beyond the horizon from any height it is drawn at).
    float rim = saturate((_OceanMeshRadius - r) / (0.2 * _OceanMeshRadius));
    positionRWS += (east * d.x + north * d.y + up * d.z) * rim - up * drop;
}

#endif
