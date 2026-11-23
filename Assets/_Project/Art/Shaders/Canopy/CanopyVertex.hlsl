// Spatium — the canopy's vertex stage (replaces HDRP's LitDataMeshModification.hlsl in CanopyData.hlsl, the generated fork): the
// full-open mesh moved to the canopy's inflation, reef, breathing and tears (CanopyShape.hlsl) in object space, then to the world.
#ifndef SPATIUM_CANOPY_VERTEX
#define SPATIUM_CANOPY_VERTEX

#include "Assets/_Project/Art/Shaders/Canopy/CanopyShape.hlsl"

// Note: positionRWS is camera-relative.
void ApplyVertexModification(AttributesMesh input, float3 normalWS, inout float3 positionRWS, float3 timeParameters)
{
    float3 q = CanopyDeform(input.positionOS, timeParameters.x);
    positionRWS = TransformObjectToWorld(q);
}

#endif
