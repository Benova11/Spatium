// Spatium — the canopy's surface (Sprint 5 T7). Called from CanopyData.hlsl (our fork of HDRP's LitData.hlsl): the ringsail's look —
// gores alternating orange and white, the sail rings with the slots between them darker (the sky shows through), radial tapes along
// the gore seams, a fine weave — and the suspension lines' cord. CanopyBuiltin adds the sunlight that comes through the cloth where
// the viewer looks at its shaded side (nylon passes about a fifth of it): the canopy glows against the Sun as real ones do.
#ifndef SPATIUM_CANOPY_SURFACE
#define SPATIUM_CANOPY_SURFACE

#include "Assets/_Project/Art/Shaders/Canopy/CanopyShape.hlsl"

// Global (set by the sky adapter every frame): the direction to the Sun in the scene.
float4 _SpatiumSunDirection;

void CanopySurface(FragInputs input, float3 V, inout SurfaceData surfaceData, inout float alpha)
{
    float3 p = TransformWorldToObject(input.positionRWS);
    float v = CanopyAlong(p);
    float turns = atan2(p.z, p.x) * (0.5 * INV_PI) + 0.5;
    float g = turns * _CanopyGores;
    float gore = floor(g);
    float inGore = frac(g);
    bool cord = p.y < _CanopySkirtY - 0.02;

    float3 colour = fmod(gore, 2.0) < 1.0 ? _CanopyColorA.rgb : _CanopyColorB.rgb;
    // Sail rings: ten from skirt to vent, a slot (gap) at the top of each.
    float ring = frac(v * 10.0);
    float slot = smoothstep(0.86, 0.9, ring) * (1.0 - smoothstep(0.96, 1.0, ring)) * step(v, 0.92);
    colour *= lerp(1.0, 0.25, slot);
    // Radial tapes along the seams; the vent band near the apex.
    float tape = 1.0 - smoothstep(0.0, 0.06, min(inGore, 1.0 - inGore));
    colour = lerp(colour, _CanopyColorB.rgb * 0.92, tape * 0.8);
    colour = lerp(colour, _CanopyColorB.rgb * 0.85, smoothstep(0.93, 0.95, v));
    // The weave: a fine slope noise across the cloth.
    float3 n = surfaceData.normalWS;
    float a = p.y * 180.0, b = atan2(p.z, p.x) * 900.0;
    // Faded out before it aliases (a cycle under a few pixels).
    float resolved = saturate(1.5 - 2.0 * max(fwidth(a), fwidth(b)));
    float w = sin(a) * sin(b) * resolved;
    n = normalize(n + _CanopyWeave * w * normalize(cross(n, float3(0.0, 1.0, 0.0)) + 1e-4));

    if (cord)
    {
        colour = float3(0.78, 0.76, 0.70);
    }

    surfaceData.baseColor = colour;
    surfaceData.normalWS = n;
    surfaceData.metallic = 0.0;
    surfaceData.perceptualSmoothness = 0.32;
    surfaceData.ambientOcclusion = 1.0;
}

void CanopyBuiltin(FragInputs input, float3 V, SurfaceData surfaceData, inout BuiltinData builtinData)
{
    float3 L = normalize(_SpatiumSunDirection.xyz);
    // The viewer's side of the cloth faces away from the Sun: the light that came through it shows.
    float behind = saturate(-dot(surfaceData.normalWS, L));
    float3 p = TransformWorldToObject(input.positionRWS);
    float cord = step(p.y, _CanopySkirtY - 0.02);
    builtinData.emissiveColor += (1.0 - cord) * surfaceData.baseColor * _CanopyTransmission * _CanopySunlight.rgb * behind * INV_PI;
}

#endif
