// Water thrown into the air (Sprint 5 T10): splash crown, jets, the white water at its foot and the mist — particle sheets lit like the
// scene, not glowing. Each sheet scatters the light it is given: the Sun (from _SpatiumSunDirection, the sky adapter's global) through
// a water-droplet phase function (strongly forward: spray backlit by a low Sun blazes, side-lit it is white, with the Sun behind the
// viewer it is dimmer) plus the sky's diffuse share. _Radiance is a white sheet's radiance in full sunlight, nits (the splash view
// sets it from the sea's sunlight: dark at night); _Dense (0 thin mist … 1 a sheet of solid water) moves the look from the phase
// function to a diffuse, self-shadowed body. Pre-exposed, premultiplied "over".
Shader "Spatium/FX/Spray"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Sheet (droplet or puff)", 2D) = "white" {}
        _Radiance("White sheet in full sunlight (nits)", Float) = 10000
        _Dense("Dense (0 mist, 1 solid water)", Range(0, 1)) = 0.5
        _Ambient("Sky's share of the light", Range(0, 1)) = 0.28
        _Forward("Forward-scatter asymmetry g", Range(0, 0.95)) = 0.6
        _Thick("Optical thickness of a sheet (1 as drawn, more: opaque further out)", Float) = 1
        [NoScaleOffset] _Noise("Breakup noise (3-D, tileable)", 3D) = "white" {}
        _Tear("How far the noise tears a sheet into drops and lumps", Range(0, 1)) = 0.5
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
            // The sky's diffuse light at the focus, rgb lux (AirLightPresenter): spray in twilight is lit by the sky, not black.
            float4 _SpatiumAirSky;

            CBUFFER_START(UnityPerMaterial)
            float _Radiance;
            float _Dense;
            float _Ambient;
            float _Forward;
            float _Thick;
            float _Tear;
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
                float4 sheet = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                // Optically thick sheets (crown, white water) hide the sea behind them well inside their soft edge.
                float coverage = input.color.a * (1.0 - pow(saturate(1.0 - sheet.a), _Thick));
                // Water is not a smooth sheet (S6 T9: the crown drew as grey brush strokes): one field of breakup through the air —
                // fine and sharp for the thin sheets (they tear into drops and ligaments), coarser and lumpy for white water and mist.
                float3 world = GetAbsolutePositionWS(input.positionRWS);
                float tear = SAMPLE_TEXTURE3D(_Noise, sampler_Noise, world / lerp(0.9, 6.0, _Dense)).g;
                float tearFine = SAMPLE_TEXTURE3D(_Noise, sampler_Noise, world / lerp(0.31, 2.2, _Dense)).r;
                float breakup = saturate(0.6 * tear + 0.4 * tearFine);
                coverage *= saturate((breakup - _Tear * 0.6) / max(1.0 - _Tear * 0.6, 0.05) * 1.6);
                float3 toEye = normalize(-input.positionRWS);
                float3 toSun = normalize(_SpatiumSunDirection.xyz);
                // Henyey–Greenstein relative to isotropic, for light from the Sun scattered toward the eye.
                float g = _Forward;
                float cosine = dot(-toSun, toEye);
                float phase = (1.0 - g * g) / pow(max(1e-3, 1.0 + g * g - 2.0 * g * cosine), 1.5);
                // A dense sheet: its sunlit side faces the Sun (a billboard's "normal" is toward the eye; its texture's shading stands in).
                // Whichever carries more: the forward scatter of the drops (backlit: it blazes) or the sunlit face of the cloud (front-lit:
                // white); a dense sheet leans on the latter, a thin mist on the former.
                float frontLit = 0.35 + 0.65 * saturate(dot(toSun, toEye) * 0.5 + 0.5);
                // White water multiply-scatters: even its shaded side is bright (S6 T2: the crown read as grey).
                float lit = max(0.45 + 0.6 * min(phase, 6.0), frontLit * lerp(0.95, 1.2, _Dense));
                // The Sun reddens and dims toward the horizon (its elevation from the global's own frame is not known here: the view sets
                // the radiance from the sea's sunlight, which already follows it).
                // The sheet's red channel is its shading (grey puffs and droplets are equal in all three; the billow sheet carries its
                // top-lit shading there and its thickness in green).
                float3 colour = input.color.rgb * sheet.rrr * (_Ambient * float3(0.82, 0.9, 1.0) + (1.0 - _Ambient) * lit) * _Radiance;
                // Never darker than the sky makes white water (S6 T2: at dawn and dusk the sunlight term goes to nothing and the splash
                // and its foam drew as black blots over the bright, sky-mirroring sea): albedo ~0.75 lit by the sky's diffuse light.
                // (The diffuse model understates a low Sun's bright horizon sky the spray faces: a factor of three.)
                colour = max(colour, input.color.rgb * sheet.rrr * 0.85 * 3.5 * INV_PI * _SpatiumAirSky.rgb);
                float3 exposed = colour * GetCurrentExposureMultiplier();
                // Spray dimmer than about a twentieth of white scatters too little to hide the bright, sky-mirroring sea behind it: it
                // thins out rather than blotting it (fine drops forward-scatter the background's light through).
                coverage *= saturate(dot(exposed, float3(0.2126, 0.7152, 0.0722)) / 0.05 + 0.1);
                return float4(exposed * coverage, coverage);
            }
            ENDHLSL
        }
    }
}
