// Blown regolith: additive, unlit, pre-exposed (like the plume). A sheet adds _Radiance nits in full sunlight, scaled by the
// particle colour (0-1: the sunlight on it from SurfaceDustView, the fade over its life), shaped by a soft puff texture. Exposure is
// applied here, so a sheet reads against the metered ground as the light it adds.
Shader "Spatium/FX/Dust"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Puff", 2D) = "white" {}
        _Radiance("Radiance of one sheet in full sunlight (nits)", Float) = 2500
        _ForwardScatter("Forward scattering: extra brightness looking toward the Sun", Float) = 1.5
        _ForwardScatterPower("Forward scattering: power of the cosine to the Sun", Float) = 4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }

            Blend One One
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

            CBUFFER_START(UnityPerMaterial)
            float _Radiance;
            float _ForwardScatter;
            float _ForwardScatterPower;
            CBUFFER_END

            // Global: the direction to the Sun in the scene (set by the sky adapter).
            float4 _SpatiumSunDirection;

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionRWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionRWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionRWS);
                output.positionRWS = positionRWS;
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float puff = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                // Fine grains scatter forward: a sheet seen toward the Sun (the view ray to it, camera-relative) glows.
                float toward = saturate(dot(normalize(input.positionRWS), normalize(_SpatiumSunDirection.xyz)));
                float phase = 1.0 + _ForwardScatter * pow(toward, _ForwardScatterPower);
                return float4(input.color.rgb * (_Radiance * phase * puff * input.color.a) * GetCurrentExposureMultiplier(), 1.0);
            }
            ENDHLSL
        }
    }
}
