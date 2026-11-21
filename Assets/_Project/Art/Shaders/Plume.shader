// Engine exhaust plume: additive, unlit, pre-exposed. Drawn on a cone mesh (uv.y = 0 at the nozzle exit, 1 at
// the tip; uv.x around). Driven by EnginePlumeView through a property block: _Intensity (nits at the core) and
// _Level (0-1 throttle, which also shortens the plume). _Expansion widens it as ambient pressure falls and
// _LengthScale stretches it (EnginePlumeView sets both from how far the air has thinned). The mesh's bounds hold the
// largest shape Vert can make from the view's settings (ArtImportBuilder.PlumeBounds): keep the two in step.
// _Vacuum (0 at sea-level pressure, 1 in vacuum; set with the expansion) turns the colour toward the vacuum pair — a methalox
// flame without air to burn its excess fuel in is a faint blue-violet, not orange — and pulls the glow toward the nozzle
// exit: the gas expands and thins within a few exit diameters.
Shader "Spatium/FX/Plume"
{
    Properties
    {
        _CoreColor("Core colour", Color) = (1.0, 0.86, 0.62, 1)
        _EdgeColor("Edge colour", Color) = (1.0, 0.42, 0.12, 1)
        _VacuumCoreColor("Vacuum core colour", Color) = (0.78, 0.8, 1.0, 1)
        _VacuumEdgeColor("Vacuum edge colour", Color) = (0.5, 0.42, 1.0, 1)
        _Vacuum("Vacuum (0 sea level, 1 vacuum)", Range(0, 1)) = 0
        _VacuumFalloff("Falloff exponent in vacuum", Float) = 4.5
        _Intensity("Intensity (nits)", Float) = 60000
        _Level("Level", Range(0, 1)) = 1
        _Expansion("Expansion", Range(0, 4)) = 0.3
        _LengthScale("Length scale", Range(0.1, 2)) = 1
        _Diamonds("Shock diamonds", Range(0, 1)) = 0.5
        _DiamondCount("Diamond count", Float) = 6
        _Softness("Edge softness", Range(0.5, 6)) = 2.2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+50" }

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
            float4 _CoreColor;
            float4 _EdgeColor;
            float4 _VacuumCoreColor;
            float4 _VacuumEdgeColor;
            float _Vacuum;
            float _VacuumFalloff;
            float _Intensity;
            float _Level;
            float _Expansion;
            float _LengthScale;
            float _Diamonds;
            float _DiamondCount;
            float _Softness;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
            };

            float Hash(float n) { return frac(sin(n) * 43758.5453); }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // The mesh runs along -Y from the nozzle exit; throttle shortens it, low pressure widens it.
                float3 p = input.positionOS;
                float along = input.uv.y;
                float flicker = 1.0 + 0.04 * sin(_Time.y * 61.0 + along * 9.0) * along;
                p.y *= lerp(0.35, 1.0, _Level) * flicker * _LengthScale;
                p.xz *= 1.0 + _Expansion * along * (1.5 - 0.5 * _Level);

                float3 positionRWS = TransformObjectToWorld(p);
                output.positionCS = TransformWorldToHClip(positionRWS);
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceNormalizeViewDir(positionRWS);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float along = input.uv.y;
                // Seen edge-on the sheet is thin: fade by facing so the cone reads as a volume, not a shell.
                float facing = abs(dot(normalize(input.normalWS), input.viewWS));
                float body = pow(saturate(facing), _Softness);

                float falloff = pow(saturate(1.0 - along), lerp(1.6, _VacuumFalloff, _Vacuum));
                float diamonds = 1.0 + _Diamonds * (0.5 + 0.5 * cos(along * _DiamondCount * 6.2832 - _Time.y * 2.0)) * saturate(1.0 - along * 1.4) * 1.5;
                float flicker = 0.92 + 0.08 * Hash(floor(_Time.y * 48.0) + floor(along * 12.0));

                float3 core = lerp(_CoreColor.rgb, _VacuumCoreColor.rgb, _Vacuum);
                float3 edge = lerp(_EdgeColor.rgb, _VacuumEdgeColor.rgb, _Vacuum);
                float3 colour = lerp(edge, core, saturate(body * falloff * 1.4));
                float3 radiance = colour * (_Intensity * body * falloff * diamonds * flicker * _Level);
                return float4(radiance * GetCurrentExposureMultiplier(), 1.0);
            }
            ENDHLSL
        }
    }
}
