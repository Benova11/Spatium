// A floodlight's shaft in the air at night (Sprint 6 T2): the light the air between the lamp and the pad scatters toward the eye, and
// the lamp itself. Additive, unlit, pre-exposed; drawn on a bounding cone along +Z from the lamp (back faces only: one count a pixel).
// Per pixel, the view ray's closest approach to the beam's axis (a metres out, d from the axis) gives the in-scattered radiance
//     L = β · I(a)/a² · P(θ)/4π · (the ray's path through the beam: σ√π / sin φ) · exp(−d²/σ²),   σ = a·tan(half angle)/1.6,
// with the lamp's luminous intensity I (candela, FloodlightsView sets _Candela = intensity × level), the air's scattering coefficient β
// (humid coastal air) and the aerosols' Henyey–Greenstein phase P — faint side on, bright looking up the beam toward the lamp — and,
// looking into the beam, the lamp's own face (its intensity over its area). _MaxExposed caps the exposed value as the plume's does.
Shader "Spatium/FX/Beam"
{
    Properties
    {
        _Candela("Luminous intensity now (cd)", Float) = 0
        _Scattering("Air's scattering coefficient (1/m)", Float) = 0.00015
        _Forward("Aerosol forward-scatter asymmetry g", Range(0, 0.95)) = 0.72
        _HalfAngle("Beam half angle (degrees)", Float) = 17
        _Length("Beam length (m)", Float) = 900
        _LampRadius("Lamp face radius (m)", Float) = 0.7
        _Colour("Colour (linear)", Color) = (1.0, 0.95, 0.88, 1)
        _MaxExposed("Exposed value cap (pre-tonemap)", Float) = 12
    }

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Front

            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan metal
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Candela;
            float _Scattering;
            float _Forward;
            float _HalfAngle;
            float _Length;
            float _LampRadius;
            float4 _Colour;
            float _MaxExposed;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionRWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionRWS);
                output.positionOS = input.positionOS;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 camera = TransformWorldToObject(float3(0.0, 0.0, 0.0));
                float3 ray = normalize(input.positionOS - camera);
                float3 axis = float3(0.0, 0.0, 1.0);
                float b = dot(ray, axis);
                float d0 = dot(ray, camera);
                float e = dot(axis, camera);
                float denominator = max(1.0 - b * b, 1e-4);
                float s = max((b * e - d0) / denominator, 0.0);
                float a = e + s * b;
                float3 closest = camera + s * ray;
                float d = length(closest - a * axis);
                float sinPhi = sqrt(denominator);

                float tanHalf = tan(radians(_HalfAngle));
                float aa = max(a, 1.0);
                float sigma = aa * tanHalf / 1.6 + 0.3;
                float across = exp(-d * d / (sigma * sigma)) * step(0.0, a) * saturate((_Length - a) / (0.2 * _Length));
                // Light reaching the air there, scattered toward the eye: looking back up the beam (ray against the axis) it blazes.
                float g = _Forward;
                float cosine = dot(-ray, -axis);
                float phase = (1.0 - g * g) / pow(max(1e-3, 1.0 + g * g - 2.0 * g * cosine), 1.5) / (4.0 * PI);
                float path = min(sigma * 1.7725 / sinPhi, 6.0 * sigma);
                float shaft = _Scattering * _Candela / (aa * aa) * phase * path * across;

                // The lamp's face: seen from inside the beam, its intensity over its area.
                float3 toLamp = -camera;
                float along = dot(toLamp, ray);
                float miss = length(toLamp - along * ray);
                float facing = smoothstep(cos(radians(_HalfAngle * 1.2)), cos(radians(_HalfAngle * 0.5)), dot(normalize(camera), axis));
                float lamp = step(0.0, along) * exp(-miss * miss / (_LampRadius * _LampRadius)) * facing * _Candela / (PI * _LampRadius * _LampRadius);

                float3 exposed = _Colour.rgb * (shaft + lamp) * GetCurrentExposureMultiplier();
                float peak = max(exposed.r, max(exposed.g, exposed.b));
                exposed *= peak > _MaxExposed ? _MaxExposed / peak : 1.0;
                return float4(exposed, 1.0);
            }
            ENDHLSL
        }
    }
}
