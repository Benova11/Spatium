// Exhaust smoke and the deluge's steam (Sprint 6 T2): particle sheets that scatter the light they are given, not glow. Each sheet is
// lit by the Sun through the air (_SpatiumAirSun, rgb lux on a surface square to it, and _SpatiumSunDirection; set by the sky adapter
// from the Sun's elevation at the focus — reddened and dimmed low, none at night), the sky's diffuse share (_SpatiumAirSky, rgb lux),
// the plume's own light (_SpatiumPlumeLight: absolute scene position and luminous intensity, cd; _SpatiumPlumeColor), and near the pad
// the floodlights (_SpatiumSiteLight: scene position and illuminance at the pad, lux, falling off over a few hundred metres). A cloud
// is lit from within by the plume beside it: the light's falloff is softened by the cloud's own size, and dense sheets take more of it
// on the side that faces it. Forward-scattering droplets (Henyey–Greenstein) blaze when the light is behind them.
// Premultiplied "over", pre-exposed; soft where it meets the ground. Particle colour: rgb = the sheet's albedo tint, a = its opacity.
Shader "Spatium/FX/Smoke"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Puff", 2D) = "white" {}
        [NoScaleOffset] _Noise("Billow noise (3-D, tileable)", 3D) = "white" {}
        _NoiseScale("Billow size (m per noise tile)", Float) = 40
        _Erosion("Edge erosion by the billows", Range(0, 1)) = 0.6
        _Albedo("Single-scattering albedo", Range(0, 1)) = 0.9
        _Forward("Forward-scatter asymmetry g", Range(0, 0.95)) = 0.45
        _Dense("Dense (0 thin haze, 1 thick billow)", Range(0, 1)) = 0.6
        _Soft("Soft-particle depth (m)", Float) = 4
        _PlumeSoftening("Plume light softening radius (m)", Float) = 12
        _Thick("Optical thickness of a sheet", Float) = 1.4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+40" }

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

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE3D(_Noise);
            SAMPLER(sampler_Noise);
            float4 _SpatiumSunDirection;
            float4 _SpatiumAirSun;
            float4 _SpatiumAirSky;
            float4 _SpatiumPlumeLight;
            float4 _SpatiumPlumeColor;
            float4 _SpatiumSiteLight;

            CBUFFER_START(UnityPerMaterial)
            float _Albedo;
            float _Forward;
            float _Dense;
            float _Soft;
            float _PlumeSoftening;
            float _Thick;
            float _NoiseScale;
            float _Erosion;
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
                float3 positionRWS : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionRWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(positionRWS);
                output.positionRWS = positionRWS;
                output.eyeDepth = -TransformWorldToView(positionRWS).z;
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            float Phase(float g, float cosine)
            {
                // Henyey–Greenstein relative to isotropic.
                return (1.0 - g * g) / pow(max(1e-3, 1.0 + g * g - 2.0 * g * cosine), 1.5);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float4 sheet = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                // Soft where the sheet meets opaque ground.
                float sceneDepth = LinearEyeDepth(LoadCameraDepth(uint2(input.positionCS.xy)), _ZBufferParams);
                float soft = saturate((sceneDepth - input.eyeDepth) / _Soft);
                // One billow field through the air, not one per sheet (S6 T9): every sheet is eroded by the same 3-D cauliflower noise
                // at its place in the world, so overlapping sheets read as one continuous, lumpy column instead of a string of round puffs.
                float3 world = GetAbsolutePositionWS(input.positionRWS);
                float big = SAMPLE_TEXTURE3D(_Noise, sampler_Noise, world / _NoiseScale + float3(0.0, _Time.y * 0.004, 0.0)).r;
                float fine = SAMPLE_TEXTURE3D(_Noise, sampler_Noise, world / (_NoiseScale * 0.31)).g;
                float billow = saturate(0.7 * big + 0.3 * fine);
                float erosion = _Erosion * (1.0 - billow);
                float body = saturate((sheet.a - erosion) / max(1.0 - erosion, 0.05));
                float coverage = input.color.a * soft * (1.0 - pow(saturate(1.0 - body), _Thick));
                if (coverage <= 1e-4)
                {
                    discard;
                }

                float3 toEye = normalize(-input.positionRWS);
                float3 positionScene = GetAbsolutePositionWS(input.positionRWS);
                // The puff's own shading (its texture is lit from above) stands in for the billow's sunlit side.
                float shade = lerp(1.0, 0.55 + 0.9 * sheet.r, _Dense) * lerp(0.62, 1.08, billow);

                // The Sun: forward scatter through thin edges, the sunlit face of a dense billow.
                float3 toSun = normalize(_SpatiumSunDirection.xyz);
                float frontLit = 0.35 + 0.65 * saturate(dot(toSun, toEye) * 0.5 + 0.5);
                float sunScatter = max(0.3 + 0.55 * min(Phase(_Forward, dot(-toSun, toEye)), 5.0) * (1.0 - _Dense), frontLit * shade);
                float3 light = _SpatiumAirSun.rgb * sunScatter + _SpatiumAirSky.rgb * lerp(0.9, 0.7 + 0.3 * sheet.r, _Dense);

                // The plume beside it, lit from within: inverse square softened by the cloud's size; the face toward it brighter.
                float3 toPlume = _SpatiumPlumeLight.xyz - positionScene;
                float r2 = dot(toPlume, toPlume);
                float plume = _SpatiumPlumeLight.w / (r2 + _PlumeSoftening * _PlumeSoftening);
                float plumeScatter = lerp(1.0, 0.45 + 0.8 * min(Phase(_Forward * 0.7, dot(-normalize(toPlume), toEye)), 3.0), 1.0 - _Dense);
                light += _SpatiumPlumeColor.rgb * plume * plumeScatter;

                // The floodlights round the pad: their light where the cloud is, falling off with distance from the pad.
                float3 toSite = _SpatiumSiteLight.xyz - positionScene;
                light += _SpatiumSiteLight.w * float3(1.0, 0.92, 0.82) * exp(-dot(toSite, toSite) / (420.0 * 420.0));

                float3 radiance = input.color.rgb * _Albedo * INV_PI * light;
                return float4(radiance * coverage * GetCurrentExposureMultiplier(), coverage);
            }
            ENDHLSL
        }
    }
}
