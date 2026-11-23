// Particle glow and lit sheets (Sprint 5 T7): unlit, pre-exposed, premultiplied (additive or over the scene by _DstBlend). A sheet adds _Radiance nits × its particle colour (0–1: tint and fade over
// its life) × the soft puff texture. Ablation sparks (_Radiance: a char fleck's incandescence, set by EntryEffectsView) and splash spray
// and foam (_Radiance: the sunlight it scatters, set by SplashView) use it.
Shader "Spatium/FX/Glow"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Puff", 2D) = "white" {}
        _Radiance("Radiance at full colour (nits)", Float) = 1000
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination blend (One: additive glow; OneMinusSrcAlpha: a lit sheet over the scene)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+40" }

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }

            Blend One [_DstBlend]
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

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
            float _Radiance;
            CBUFFER_END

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
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(TransformObjectToWorld(input.positionOS));
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // Premultiplied: additive (destination One) for light sources, over the scene (OneMinusSrcAlpha) for spray and foam that
                // scatter the light they are given.
                float coverage = input.color.a * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                float3 radiance = input.color.rgb * coverage * _Radiance;
                return float4(radiance * GetCurrentExposureMultiplier(), coverage);
            }
            ENDHLSL
        }
    }
}
