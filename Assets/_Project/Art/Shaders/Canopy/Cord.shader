// A parachute's suspension lines and riser (Sprint 5 T10): drawn apart from the cloth so they can be anti-aliased. Each cord is one quad
// on its centre line (uv.x the side, −1 … 1; uv.y its true width, m), moved exactly as the cloth's skirt moves (CanopyShape.hlsl: the
// same inflation, reef, breathing and tears, from the same properties the canopy view sets) and turned to face the camera. A cord
// thinner than the pixel floor (about a pixel) is drawn that wide with its true coverage as opacity: it fades with distance instead
// of breaking into a crawling dotted line. Lit like a cylinder by the Sun (_CanopySunlight, lux per channel, and its direction) and a
// little sky. Pre-exposed, premultiplied "over".
Shader "Spatium/FX/Cord"
{
    Properties
    {
        _CordColor("Cord albedo (linear)", Vector) = (0.62, 0.6, 0.55, 1)
        _CordConfluenceY("Confluence height above the riser's end (m)", Float) = 8
        _CordPixelFloor("Narrowest drawn width, pixels", Float) = 1.5
        _CanopyInflation("Inflation", Range(0, 1)) = 1
        _CanopyReef("Reef", Range(0, 1)) = 1
        _CanopyTorn("Torn", Range(0, 1)) = 0
        _CanopyBreath("Breathing amplitude", Float) = 0.035
        _CanopyBreathRate("Breathing rate (Hz)", Float) = 0.45
        _CanopyGores("Gores", Float) = 32
        _CanopyPhase("Phase", Float) = 0
        _CanopySkirtY("Skirt height above the confluence (m)", Float) = 30
        _CanopyApexY("Apex height above the confluence (m)", Float) = 40
        _CanopySunlight("Sunlight (rgb lux)", Vector) = (100000, 100000, 100000, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan metal
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            float4 _SpatiumSunDirection;

            CBUFFER_START(UnityPerMaterial)
            float4 _CordColor;
            float _CordConfluenceY;
            float _CordPixelFloor;
            float _CanopyInflation;
            float _CanopyReef;
            float _CanopyTorn;
            float _CanopyBreath;
            float _CanopyBreathRate;
            float _CanopyGores;
            float _CanopyPhase;
            float _CanopySkirtY;
            float _CanopyApexY;
            float4 _CanopySunlight;
            CBUFFER_END

            #include "Assets/_Project/Art/Shaders/Canopy/CanopyShape.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 axisWS : TEXCOORD0;
                float3 positionRWS : TEXCOORD1;
                float2 cover : TEXCOORD2;   // x: across (−1 … 1), y: coverage of the drawn width
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 p = input.positionOS;
                float3 q = CanopyDeform(p, _Time.y);
                // The cord's axis: from the confluence to this point (lines), or straight up the riser.
                float3 confluence = float3(0.0, _CordConfluenceY, 0.0);
                float3 axisOS = q.y > _CordConfluenceY + 0.005 ? normalize(q - confluence) : float3(0.0, 1.0, 0.0);
                float3 centre = TransformObjectToWorld(q);
                float3 axis = normalize(TransformObjectToWorldDir(axisOS));
                float3 toEye = -centre;
                float distance = length(toEye);
                float3 across = cross(axis, toEye / max(distance, 1e-4));
                across = dot(across, across) > 1e-8 ? normalize(across) : normalize(cross(axis, float3(0.0, 1.0, 0.0)) + 1e-4);
                // One pixel at this distance, m; the cord's true width in the world (the view scales the canopy uniformly).
                float pixel = 2.0 * max(TransformWorldToHClip(centre).w, 1e-3) / max(abs(UNITY_MATRIX_P[1][1]) * _ScreenSize.y, 1e-4);
                float width = input.uv.y * length(TransformObjectToWorldDir(float3(1.0, 0.0, 0.0), false));
                float drawn = max(width, _CordPixelFloor * pixel);
                float3 positionRWS = centre + across * (0.5 * drawn * input.uv.x);
                output.positionCS = TransformWorldToHClip(positionRWS);
                output.axisWS = axis;
                output.positionRWS = positionRWS;
                output.cover = float2(input.uv.x, width / drawn);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 axis = normalize(input.axisWS);
                float3 L = normalize(_SpatiumSunDirection.xyz);
                float3 V = normalize(-input.positionRWS);
                // A lit cylinder: the share of the Sun across its axis, brighter on the side toward the viewer when the Sun is behind them.
                float3 lp = L - axis * dot(L, axis);
                float3 vp = V - axis * dot(V, axis);
                float across = length(lp);
                float facing = dot(lp, vp) / max(across * length(vp), 1e-4);
                float sun = across * (0.42 + 0.38 * facing);
                float3 radiance = _CordColor.rgb * (_CanopySunlight.rgb * (sun + 0.12)) * INV_PI;
                // Soft edges across the drawn width, then the true coverage.
                float edge = saturate((1.0 - abs(input.cover.x)) * 2.5);
                float alpha = saturate(input.cover.y) * edge;
                return float4(radiance * alpha * GetCurrentExposureMultiplier(), alpha);
            }
            ENDHLSL
        }
    }
}
