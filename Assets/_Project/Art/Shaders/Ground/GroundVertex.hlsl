// Spatium — the launch site ground's vertex stage (replaces HDRP's LitDataMeshModification.hlsl in GroundData.hlsl, the generated fork):
// the pad set's shape near the pad (GroundShape.hlsl), then the planet's curvature (the patch is a tangent plane at the site: a point
// r metres out drops r²/2R, so its rim meets the sky planet's sphere).
#ifndef SPATIUM_GROUND_VERTEX
#define SPATIUM_GROUND_VERTEX

#include "Assets/_Project/Art/Shaders/Ground/GroundShape.hlsl"

// Note: positionRWS is camera-relative.
void ApplyVertexModification(AttributesMesh input, float3 normalWS, inout float3 positionRWS, float3 timeParameters)
{
    float3 p = input.positionOS;
    p.y = GroundHeight(p.xz, p.y) - dot(p.xz, p.xz) / (2.0 * _GroundPlanetRadius);
    positionRWS = TransformObjectToWorld(p);
}

#endif
