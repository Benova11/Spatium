// A floodlight's shaft in the air at night (Sprint 6 T2): the light the air between the lamp and the pad scatters toward the eye, and
// the lamp itself. Additive, unlit, pre-exposed; drawn on a bounding cone along +Z from the lamp (back faces only: one count a pixel).
// Per pixel, the in-scattered radiance along the view ray (to the opaque scene) is L = ∫ β · I·exp(−d²/σ²)/r² · P(θ) ds — r from
// the lamp, d from the beam's axis a metres out, σ = a·tan(half angle)/1.6 — sampled equiangularly about the lamp (S6 T9), with the
// lamp's luminous intensity I (candela, FloodlightsView sets _Candela = intensity × level), the air's scattering coefficient β (humid
// coastal air) and the aerosols' Henyey–Greenstein phase P — faint side on, bright looking up the beam toward the lamp — and,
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
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan metal
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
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
                float3 positionRWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionRWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionRWS);
                output.positionOS = input.positionOS;
                output.positionRWS = positionRWS;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // The view ray from the camera to this back face (object space: the lamp at the origin, the beam along +Z, metres),
                // stopped by the opaque scene in front of it.
                float3 camera = TransformWorldToObject(float3(0.0, 0.0, 0.0));
                float3 toFace = input.positionOS - camera;
                float faceDistance = length(toFace);
                float3 ray = toFace / max(faceDistance, 1e-4);
                float sceneEye = LinearEyeDepth(LoadCameraDepth(uint2(input.positionCS.xy)), _ZBufferParams);
                float faceEye = LinearEyeDepth(input.positionRWS, UNITY_MATRIX_V);
                float tEnd = faceDistance * min(1.0, sceneEye / max(faceEye, 1e-4));

                // The air's in-scatter along the ray, ∫ β·I(x)·P/|x|² ds, sampled equiangularly about the lamp (the 1/|x|² of a point
                // source integrates exactly; what is left — the beam's profile and the phase — varies slowly). The earlier closest
                // approach to the beam's axis dropped every ray whose closest point fell behind the lamp: looking into a beam, a dark disc
                // round the lamp with a bright rim where that point crossed it (the night frames' ring halos).
                float sStar = dot(-camera, ray);
                float D = max(length(camera + sStar * ray), 0.5 * _LampRadius);
                float tanHalf = tan(radians(_HalfAngle));
                // Only where the ray crosses the beam (S6 T10): the samples are kept to ±3σ about the ray's closest approach to the beam's
                // axis. Spread over the whole ray, a ray crossing a narrow beam obliquely fell between fixed samples and the shafts broke
                // into bright dashes inside the launch cloud.
                float b = ray.z, e = camera.z;
                float denominator = max(1.0 - b * b, 1e-4);
                float sClosest = (b * e - dot(ray, camera)) / denominator;
                float sigmaClosest = max(e + sClosest * b, 0.0) * tanHalf / 1.6 + 0.3;
                float window = 3.0 * sigmaClosest / sqrt(denominator) + 2.0 * sigmaClosest;
                float sA = clamp(sClosest - window, 0.0, tEnd), sB = clamp(sClosest + window, 0.0, tEnd);
                float thetaA = atan2(sA - sStar, D), thetaB = atan2(max(sB, sA) - sStar, D);
                float g = _Forward;
                // Midpoint samples, not a per-pixel jitter (S6 T10): with no temporal accumulation a jitter is a fixed stipple in every
                // still frame; equiangular sampling leaves the integrand smooth enough for 16 fixed samples.
                const float jitter = 0.5;
                float sum = 0.0;
                const float N = 16.0;
                [unroll]
                for (float i = 0.0; i < N; i += 1.0)
                {
                    float theta = lerp(thetaA, thetaB, (i + jitter) / N);
                    float3 x = camera + (sStar + D * tan(theta)) * ray;
                    float a = x.z;
                    float sigma = max(a, 0.0) * tanHalf / 1.6 + 0.3;
                    float profile = step(0.0, a) * exp(-dot(x.xy, x.xy) / (sigma * sigma)) * saturate((_Length - a) / (0.2 * _Length));
                    float cosine = dot(normalize(x), -ray);
                    float phase = (1.0 - g * g) / pow(max(1e-3, 1.0 + g * g - 2.0 * g * cosine), 1.5) / (4.0 * PI);
                    sum += profile * phase;
                }

                float shaft = _Scattering * _Candela * (thetaB - thetaA) / D * (sum / N);

                // The lamp's face: seen from inside the beam, its intensity over its area (not behind the scene in front of it).
                float3 toLamp = -camera;
                float along = dot(toLamp, ray);
                float miss = length(toLamp - along * ray);
                float facing = smoothstep(cos(radians(_HalfAngle * 1.2)), cos(radians(_HalfAngle * 0.5)), dot(normalize(camera), float3(0.0, 0.0, 1.0)));
                float lamp = step(0.0, along) * step(along, tEnd + 1.0) * exp(-miss * miss / (_LampRadius * _LampRadius)) * facing
                    * _Candela / (PI * _LampRadius * _LampRadius);

                float3 exposed = _Colour.rgb * (shaft + lamp) * GetCurrentExposureMultiplier();
                float peak = max(exposed.r, max(exposed.g, exposed.b));
                exposed *= peak > 1e-6 ? (_MaxExposed * peak / (_MaxExposed + peak)) / peak : 1.0;
                return float4(exposed, 1.0);
            }
            ENDHLSL
        }
    }
}
